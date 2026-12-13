#!/usr/bin/env python3
"""Read-only extraction of the local original; fail closed on unknown chart fields.

Run from any directory: python3 Tools/import_original.py
Pillow and a C compiler are needed only for artwork extraction, never for playing.
"""
import argparse
import bz2
import configparser
import ctypes
import hashlib
import json
import mmap
import math
import re
import shutil
from pathlib import Path
import struct
import subprocess
import tempfile

PROJECT = Path(__file__).resolve().parents[1]
ORIGINAL = PROJECT.parent / 'origin' / 'vividstasis'
DEST = PROJECT / 'Assets' / 'StreamingAssets' / 'Vivid'
DIFFICULTIES = ['OPENING', 'MIDDLE', 'FINALE', 'ENCORE']

def source_structs(script, end):
    """Literal metadata in the locally decompiled, hash-recorded original script.

    Start each record at song_id; nested unlock functions have no song_id.
    Only read scalar fields, never execute original scripts.
    """
    source=(PROJECT/'Docs/Research/Phase02I'/('gml_GlobalScript_'+script+'.gml')).read_text(encoding='utf-8')
    source=source.split(end,1)[0]
    result=[]
    for block in re.split(r'\bsong_id:\s*',source)[1:]:
        record={'song_id':int(re.match(r'\d+',block)[0])}
        for key,value in re.findall(r'^\s*(\w+):\s*("(?:\\.|[^"\\])*"|[\w.+-]+)',block,re.M):
            record[key]=json.loads(value) if value.startswith('"') else value
        result.append(record)
    return result

def backstage_overrides():
    return {s['song_id']:s for s in source_structs('create_song_backstages','global.song_list[193]')}

def read_chart(path, initial_bpm=120, allow_stage_preview=False):
    b = path.read_bytes()
    if b[:6] != b'VSC\x01\x00\xc0':
        raise ValueError(f'{path}: unsupported chart header')
    i, notes, tempos, ignored, timing_markers = 6, [], [], [], []
    bpm=initial_bpm
    def expect(value):
        nonlocal i
        if i >= len(b) or b[i] != value:
            raise ValueError(f'{path}:{i}: expected {value:#x}')
        i += 1
    while i < len(b) and b[i] == 0xa0:
        expect(0xa0); expect(0xa2); kind = b[i]; i += 1
        expect(0xa3); lane = b[i]; i += 1
        expect(0xa4); ms, = struct.unpack_from('<f', b, i); i += 4
        attrs = {}
        if b[i] == 0xa6:
            i += 1
            while b[i] != 0xa7:
                fmt, field = b[i:i+2]; i += 2
                formats = {0xb2: '<i', 0xb3: '<i', 0xb6: '<f', 0xb7: '<B'}
                if fmt not in formats:
                    raise ValueError(f'{path}:{i}: unsupported attribute {fmt:#x}')
                spec = formats[fmt]; attrs[field], = struct.unpack_from(spec, b, i)
                i += struct.calcsize(spec)
            i += 1
        expect(0xa1)
        if kind == 3:
            if not math.isfinite(ms):raise ValueError(f'{path}: invalid timing timestamp')
            # LoadSong 0x0614..0x07c8 only changes tempo when extra[1] is
            # defined. V1ChartReader initializes extra to an empty struct.
            # Crosshatch OPENING contains 51 legitimate empty timing records.
            if not attrs:
                timing_markers.append({'kind':3,'lane':lane,'time':ms/1000})
                continue
            if set(attrs) != {1} or not math.isfinite(attrs[1]) or attrs[1] <= 0:
                raise ValueError(f'{path}: unsupported timing event')
            tempos.append({'time': ms / 1000, 'bpm': attrs[1]})
            bpm=attrs[1]
        elif kind in (0, 1, 2, 6, 7, 8):
            if lane > (2 if kind in (1,7,8) else 3) or not math.isfinite(ms) or ms < 0:
                raise ValueError(f'{path}: invalid lane or timestamp')
            if set(attrs) != ({1} if kind == 2 else set()):
                raise ValueError(f'{path}: unsupported note attributes {attrs}')
            end = attrs[1] if kind == 2 else ms
            if not math.isfinite(end):
                raise ValueError(f'{path}: non-finite hold end')
            note={'kind': kind, 'lane': lane, 'time': ms/1000, 'end': end/1000}
            if kind==2:
                # Shipped charts contain both integer-rounded and deliberately
                # reversed tails. LoadSong retains them; do not rewrite notes.
                if end<ms:note['sourceReverseHold']=True
                # LoadSong 0x04fc-0x05c8: beat spacing is captured at the head.
                note['tickInterval']=60/bpm
                note['ticks']=math.floor(max(0,end-ms-150)/(60000/bpm))
            notes.append(note)
        elif kind==4 and not attrs and lane<=3:
            # LoadSong's switch explicitly has cases 0,1,2,3,6,7,8, and a
            # default branch that skips kind 4. Preserve these records as evidence.
            ignored.append({'kind':kind,'lane':lane,'time':ms/1000})
        else:
            raise ValueError(f'{path}: unsupported note kind {kind}')
    expect(0xc1)
    stage=None
    if b[i:i+1]==b'\xe0':
        if not allow_stage_preview:
            raise ValueError(f'{path}: stage modifiers require explicit note-mechanics preview mode')
        # V1ChartReader 0x06e4..0x0cc0. Preserve every tween without applying
        # it to gameplay; unknown stage records still fail closed.
        expect(0xe0);expect(0xe4);proxies=b[i];i+=1;expect(0xe5)
        end=b.index(0,i);obj=b[i:end].decode('utf8');i=end+1;expect(0xe2)
        events=[]
        per_frame=[]
        while b[i] in (0xe9,0xec):
            tag=b[i];i+=1
            if tag==0xe9:
                beat,duration,ease,v1,v2,modifier,priority=struct.unpack_from('<ffBffBb',b,i);i+=19
                # Non-finite stage operands in the shipped NULCTRL EX are
                # preserved symbolically; these events are never executed.
                events.append({'beat':beat if math.isfinite(beat) else str(beat),'duration':duration if math.isfinite(duration) else str(duration),'ease':ease,'from':v1 if math.isfinite(v1) else str(v1),'to':v2 if math.isfinite(v2) else str(v2),
                               'modifierId':modifier,'priority':priority})
            else:
                start,stop=struct.unpack_from('<ff',b,i);i+=8
                end=b.index(0,i);function=b[i:end].decode('utf8');i=end+1
                if not all(math.isfinite(v) for v in (start,stop)) or not re.fullmatch(r'[\w.]+',function):
                    raise ValueError(f'{path}: invalid per-frame stage function')
                per_frame.append({'start':start,'end':stop,'function':function})
        expect(0xe3);expect(0xe1)
        stage={'object':obj,'proxies':proxies,'events':events,'perFrame':per_frame,'applied':False}
    # V1ChartReader stops at FF. Most shipped files reserve another 384
    # bytes, while the older NULCTRL EX SHATTER ends at the marker itself.
    if b[i:i+1] != b'\xff' or len(b)-i not in (1,385):
        raise ValueError(f'{path}:{i}: unknown chart trailer')
    result={'notes': sorted(notes, key=lambda n: n['time']), 'tempos': tempos,
            'scoringNotes':sum(2+n.get('ticks',0) if n['kind']==2 else 1 for n in notes),
            'ignoredRecordCount':len(ignored),'ignoredRecords':ignored,
            'sourceSha256': hashlib.sha256(b).hexdigest(), 'sourceBytes': len(b)}
    if stage: result['stageModifiers']=stage
    if timing_markers:result['timingMarkers']=timing_markers
    return result

def read_catalog(path):
    b = path.read_bytes(); i = 5; result = []
    def string():
        nonlocal i
        end = b.index(0, i); value = b[i:end].decode('utf8'); i = end+1
        return value
    while i < len(b) and b[i] == 0xa0:
        i += 1; values = {}; levels = []
        while b[i] == 0xa2:
            i += 1; fmt, key = b[i:i+2]; i += 2
            if fmt == 0xb8: value = string()
            elif fmt == 0xb2: value, = struct.unpack_from('<i', b, i); i += 4
            elif fmt == 0xb7: value = b[i]; i += 1
            else: raise ValueError(f'unknown catalog type {fmt:#x}')
            values[key] = value
        while b[i] == 0xc0:
            i += 1; label = string(); constant, = struct.unpack_from('<f', b, i); i += 4
            levels.append({'label': label, 'constant': constant, 'designer': string()})
        if b[i] != 0xa1: raise ValueError('catalog record terminator')
        i += 1
        result.append({'id':values[0], 'title':values[1], 'artist':values[3],
                       'key':values[4], 'bpm':values[5], 'version':values.get(6,'0'), 'jacketCredit':values.get(9,''),
                       'isOriginal':bool(values.get(8,0)), 'levels':levels})
    return result

class Archive:
    def __init__(self, path):
        self.file = path.open('rb'); self.data = mmap.mmap(self.file.fileno(), 0, access=mmap.ACCESS_READ)
        self.chunks = {}; p = 8
        if self.data[:4] != b'FORM': raise ValueError('not a GameMaker archive')
        while p+8 <= len(self.data):
            size = self.u32(p+4); self.chunks[self.data[p:p+4].decode('ascii')] = (p, size); p += size+8
        self.audio_groups={}
    def u32(self, p): return struct.unpack_from('<I', self.data, p)[0]
    def string(self, p): return self.data[p:self.data.find(b'\0',p)].decode('utf8')
    def pointers(self, tag):
        p, _ = self.chunks[tag]; count = self.u32(p+8)
        return struct.unpack_from('<'+'I'*count, self.data, p+12)
    def named(self, tag): return {self.string(self.u32(p)): p for p in self.pointers(tag) if p and self.u32(p)}
    def sound_payload(self, name):
        p = self.named('SOND')[name]; group = self.u32(p+28); index = self.u32(p+32)
        source=self
        if group != 0:
            if group not in self.audio_groups:
                entry=self.pointers('AGRP')[group];group_name=self.string(self.u32(entry))
                self.audio_groups[group]=Archive(Path(self.file.name).parent/(group_name+'.dat'))
            source=self.audio_groups[group]
        p = source.pointers('AUDO')[index]; payload = source.data[p+4:p+4+source.u32(p)]
        if payload[:4] != b'OggS': raise ValueError(f'{name}: not Ogg audio')
        return payload
    def sound(self, name, output):
        payload=self.sound_payload(name)
        output.parent.mkdir(parents=True,exist_ok=True); output.write_bytes(payload)
        return hashlib.sha256(payload).hexdigest()

def extract_art(archive, wanted):
    from PIL import Image
    with tempfile.TemporaryDirectory(prefix='vision-qoi-') as temp:
        libpath = Path(temp)/'qoi.so'
        subprocess.run(['gcc','-O2','-shared','-fPIC',str(PROJECT/'Tools/gm_qoi.c'),'-o',str(libpath)],check=True)
        lib = ctypes.CDLL(str(libpath)); lib.decode_fioq.argtypes = [ctypes.c_void_p,ctypes.c_size_t,ctypes.c_void_p,ctypes.c_size_t]
        sprites = archive.named('SPRT'); pages = archive.pointers('TXTR'); cache = {}
        # Decode one texture page at a time; hundreds of jackets share atlases.
        jobs=[]
        for name in dict.fromkeys(wanted):
            p=sprites[name]
            for frame in range(archive.u32(p+84)):
                tp=archive.u32(p+88+4*frame)
                if tp:jobs.append((struct.unpack_from('<h',archive.data,tp+20)[0],name,frame))
        for _,name,only_frame in sorted(jobs):
            p = sprites[name]; frames = archive.u32(p+84)
            for frame in [only_frame]:
                tp = archive.u32(p+88+4*frame)
                if not tp: continue
                x,y,w,h,dx,dy,dw,dh,ow,oh,page = struct.unpack_from('<10Hh',archive.data,tp)
                if page not in cache:
                    tex = pages[page]; start = archive.u32(tex+24); size = archive.u32(tex+8)
                    data = archive.data[start:start+size]
                    if data[:4] == b'2zoq': data = bz2.decompress(data[12:])
                    if data[:4] != b'fioq': raise ValueError(f'unsupported texture page {page}')
                    width,height = struct.unpack_from('<HH',data,4)
                    pixels = ctypes.create_string_buffer(width*height*4)
                    consumed = lib.decode_fioq(data,len(data),pixels,width*height)
                    if consumed < 0: raise ValueError(f'QOI decode failed {page}: {consumed}')
                    cache={page:Image.frombytes('RGBA',(width,height),pixels.raw)}
                    print(f'decoded atlas {page} ({width}x{height})',flush=True)
                image = Image.new('RGBA',(ow,oh)); patch=cache[page].crop((x,y,x+w,y+h))
                if (w,h)!=(dw,dh): patch=patch.resize((dw,dh))
                image.paste(patch,(dx,dy))
                folder=DEST/'Art';folder.mkdir(parents=True,exist_ok=True)
                image.save(folder/f'{name}_{frame}.png')
        if __import__('os').name=='nt':
            import _ctypes
            _ctypes.FreeLibrary(lib._handle)
            lib._handle=0

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--skip-art',action='store_true');args=parser.parse_args()
    DEST.mkdir(parents=True,exist_ok=True);(DEST/'Charts').mkdir(exist_ok=True)
    catalog=read_catalog(ORIGINAL/'song_information.bin')
    archive=Archive(ORIGINAL/'data.win');imported=[];report=[];excluded=[];raw=[];art=set();media={}
    overrides=backstage_overrides();sounds=archive.named('SOND');sprites=archive.named('SPRT')
    def register_media(key,audio,preview,jacket):
        art.add(jacket)
        if key in media:
            assert media[key]['sourceSound']==audio and media[key]['sourcePreview']==preview
            return
        digest=archive.sound(audio,DEST/'Audio'/f'{key}.ogg')
        media[key]={'key':key,'sourceSound':audio,'sourcePreview':preview,'musicSha256':digest}
    def chart_import(song,src,level,slot,special=None,force_preview=False):
        special=special or {};difficulty=src.stem
        bpm=float(special.get('bpm',song['bpm']))
        # LoadSong initializes tempo to display BPM * 2; non-positive display
        # labels are overridden by the chart's actual tempo events.
        initial=bpm*2
        try:chart=read_chart(src,initial,True)
        except (ValueError,IndexError,struct.error,UnicodeError) as exc:
            excluded.append({'song':song['key'],'difficulty':difficulty,'reason':str(exc)});return
        file=f"Charts/{song['key']}_{difficulty}.json"
        (DEST/file).write_text(json.dumps(chart,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
        stats=configparser.ConfigParser();stats.read(src.with_suffix('.stats'))
        counts=[sum(n['kind'] in kinds for n in chart['notes']) for kinds in [(0,6),(1,7,8),(2,)]]
        stat=stats['stats'] if stats.has_section('stats') else {}
        expected=[int(float(stat[k].strip('"'))) for k in ['normalNotes','bumpers','holdNotes']] if stat else []
        info={'difficulty':difficulty,'sourceDifficulty':difficulty,'sourceSongKey':src.parent.name,
              'menuSlot':slot,'level':level['label'],'designer':level['designer'],'file':file,
              'notes':len(chart['notes']),'scoringNotes':chart['scoringNotes'],'ignoredRecords':chart['ignoredRecordCount'],
              'originalScoringNotes':int(float(stat.get('noteCount','0').strip('"'))),
              'initialBpm':initial}
        info.update(special)
        info['noteMechanicsOnly']=force_preview or bool(chart.get('stageModifiers'))
        info['originalChartFile']=f"SourceCharts/{src.parent.name}/{src.name}"
        modifier=src.with_suffix('.vmv')
        if modifier.is_file():
            info['modifierStatsFile']=f"SourceCharts/{src.parent.name}/{modifier.name}"
            info['modifierStatsSha256']=hashlib.sha256(modifier.read_bytes()).hexdigest()
        song['charts'].append(info)
        stage=chart.get('stageModifiers',{})
        report.append({'song':song['key'],'difficulty':difficulty,'noteObjects':len(chart['notes']),
            'counts':counts,'scoringNotes':chart['scoringNotes'],'ignoredRecords':chart['ignoredRecordCount'],
            'kindCounts':{str(k):sum(n['kind']==k for n in chart['notes']) for k in (0,1,2,6,7,8)},
            'noteMechanicsOnly':info['noteMechanicsOnly'],'stageEventCount':len(stage.get('events',[])),
            'perFrameCount':len(stage.get('perFrame',[])),
            'cachedCounts':expected,'matchesOriginalStats':counts==expected,'sourceSha256':chart['sourceSha256']})
    # Preserve every shipped chart and companion, including unused/legacy files.
    for src in sorted((ORIGINAL/'Charts').rglob('*')):
        if not src.is_file():continue
        relative=src.relative_to(ORIGINAL/'Charts');target=DEST/'SourceCharts'/relative
        target.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(src,target)
        if src.suffix.lower()=='.vsb':
            raw.append({'file':relative.as_posix(),'sha256':hashlib.sha256(src.read_bytes()).hexdigest(),'bytes':src.stat().st_size})
    for song in catalog:
        song['charts']=[];key=song['key']
        jacket='song_'+key if 'song_'+key in sprites else 'song_generic'
        preview='preview_'+key if 'preview_'+key in sounds else 'preview_generic'
        register_media(key,'music_chart_'+key,preview,jacket)
        song['musicSha256']=media[key]['musicSha256']
        for slot,(difficulty,level) in enumerate(zip(DIFFICULTIES,song['levels'])):
            src=ORIGINAL/'Charts'/key/f'{difficulty}.vsb'
            if not src.exists():continue
            special={'jacketKey':jacket.removeprefix('song_')}
            bs=overrides.get(song['id']) if slot==3 else None
            if bs:
                mapping={'name':'title','artist':'artist','bpm_display':'bpm','jacket_artist':'jacketCredit'}
                special.update({dest:bs[source] for source,dest in mapping.items() if source in bs})
                audio=bs.get('audio_id','music_chart_'+key);audio_key=audio.removeprefix('music_chart_')
                jacket_override=bs.get('jacket',jacket)
                # Preview/jacket inherit from the base song unless explicitly overridden.
                register_media(audio_key,audio,bs.get('preview_id',preview),jacket_override)
                special.update({'audioKey':audio_key,'jacketKey':jacket_override.removeprefix('song_'),
                                'musicSha256':media[audio_key]['musicSha256']})
                if bs.get('hide_backstage')!='true':special['difficulty']='BACKSTAGE'
            chart_import(song,src,level,slot,special)
        if not song['charts']:raise ValueError('Catalog song without playable charts: '+key)
        imported.append(song)
    # Original shatter metadata contains two room destinations (fishing/TVO),
    # which are not note charts. Preserve their definitions without pretending
    # those game modes are implemented by this note-mechanics player.
    shatters=source_structs('create_shatter_list','global.shatter_order')
    room_entries=[]
    for item in shatters:
        if 'goto_room' in item:room_entries.append(item);continue
        chart_key=item['chart_id'];diff=item['difficulty_name'];src=ORIGINAL/'Charts'/chart_key/(diff+'.vsb')
        if not src.is_file():raise ValueError('Missing source-defined shatter chart: '+str(src))
        key='shatter_'+str(item['song_id']);audio_key=item['audio_id'].removeprefix('music_chart_')
        jacket=item['jacket'];register_media(audio_key,item['audio_id'],item['preview_id'],jacket)
        song={'id':1000+item['song_id'],'key':key,'title':item['name'],'artist':item['artist'],
              'bpm':str(item['bpm_display']),'jacketCredit':item['jacket_artist'],
              'isOriginal':item['is_original']=='true','levels':[],'charts':[],
              'musicSha256':media[audio_key]['musicSha256'],'sourceSongKey':chart_key,'category':'SHATTER'}
        chart_import(song,src,{'label':item['difficulty_number'],'designer':item['note_designer']},3,
                     {'audioKey':audio_key,'jacketKey':jacket.removeprefix('song_')},True)
        if song['charts']:imported.append(song)
    for name in ['critical','_2024mainmenu']:
        if name in sounds:archive.sound(name,DEST/'Audio'/f'{name}.ogg')
    (DEST/'catalog.json').write_text(json.dumps({'songs':imported},ensure_ascii=False,indent=2),encoding='utf-8')
    (DEST/'media-sources.json').write_text(json.dumps({'media':list(media.values())},indent=2),encoding='utf-8')
    raw_selected={c['originalChartFile'].removeprefix('SourceCharts/') for s in imported for c in s['charts']}
    for item in raw:
        item['selectable']=item['file'] in raw_selected
        if not item['selectable']:item['status']='Retained source; not referenced by the main catalog or source-defined shatter list'
    data={'originalCatalogCount':len(catalog),'importedSongCount':len(imported),'importedChartCount':len(report),
          'charts':report,'excluded':excluded,'sourceCharts':raw,'roomDestinations':room_entries,
          'backstageOverrides':list(overrides.values()),
          'scope':'All 203 main catalog songs and source-defined note-chart shatters. All shipped VSB and companions preserved; unused/legacy charts are listed, not assigned invented song metadata.'}
    (PROJECT/'Docs/import-report.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
    if not args.skip_art:
        extract_art(archive,sorted(art)+[
            'sp_note_chip_normal','sp_note_bumper_normal','sp_note_hold_normal',
            'sp_note_bumper_timing_normal','sp_note_chip_mine_normal','sp_note_bumper_mine_normal',
            'sp_noteparticle','pt_diamonddust','sp_pixel','sp_judgements','sp_judgeLine','sp_title','sp_titlebg'])
    print(f'Imported {len(imported)} song entries, {len(report)} charts, {len(media)} recordings; preserved {len(raw)} source charts; excluded {len(excluded)}.')
    from import_menu_details import main as menu_details
    from import_ic_bridge import main as ic_bridge
    menu_details(skip_art=args.skip_art)
    ic_bridge()
    from import_ic_gimmicks import main as ic_gimmicks
    ic_gimmicks(skip_art=args.skip_art)
    from import_options import main as options
    options(skip_art=args.skip_art)
    from import_ic_player_content import export as ic_player_content
    ic_player_content()

if __name__=='__main__':main()
