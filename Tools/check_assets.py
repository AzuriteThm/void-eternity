#!/usr/bin/env python3
"""Check shipped content against the read-only original, including audio payload hashes."""
import hashlib
import json
import struct
import tempfile
from pathlib import Path
from PIL import Image
from import_original import Archive, ORIGINAL, DEST, PROJECT, read_chart, read_catalog,backstage_overrides,source_structs

catalog=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))
archive=Archive(ORIGINAL/'data.win');audio_table=archive.pointers('AUDO');sounds=archive.named('SOND')
charts=0;checked_audio=set()
def check_audio(key,expected_hash):
    payload=archive.sound_payload('music_chart_'+key)
    expected=hashlib.sha256(payload).hexdigest()
    actual=hashlib.sha256((DEST/'Audio'/f'{key}.ogg').read_bytes()).hexdigest()
    assert actual==expected==expected_hash,key
    checked_audio.add(key)

original_catalog={s['key']:s for s in read_catalog(ORIGINAL/'song_information.bin')}
assert len(catalog['songs'])==224
assert {s['key'] for s in catalog['songs'] if s.get('category')!='SHATTER'}==set(original_catalog)
for song in catalog['songs']:
    if song['key'] in original_catalog:assert song['isOriginal']==original_catalog[song['key']]['isOriginal']
    base_key=song['charts'][0].get('audioKey',song['key']) if song.get('category')=='SHATTER' else song['key']
    check_audio(base_key,song['musicSha256'])
    for info in song['charts']:
        source=ORIGINAL/'Charts'/info['sourceSongKey']/f"{info['sourceDifficulty']}.vsb"
        imported=json.loads((DEST/info['file']).read_text(encoding='utf-8'))
        preview=info.get('noteMechanicsOnly',False)
        assert imported==read_chart(source,info['initialBpm'],allow_stage_preview=preview),str(source)
        assert len(imported['notes'])==info['notes']
        assert (DEST/info['originalChartFile']).read_bytes()==source.read_bytes()
        if info.get('modifierStatsFile'):
            assert (DEST/info['modifierStatsFile']).read_bytes()==source.with_suffix('.vmv').read_bytes()
            assert hashlib.sha256((DEST/info['modifierStatsFile']).read_bytes()).hexdigest()==info['modifierStatsSha256']
        key=info.get('audioKey',song['key'])
        if key!=base_key:check_audio(key,info['musicSha256'])
        Image.open(DEST/'Art'/f"song_{info.get('jacketKey',song['key'])}_0.png").verify()
        if 'stageModifiers' in imported:
            assert preview and not imported['stageModifiers']['applied'],'Unmarked stage preview'
            try:read_chart(source,info['initialBpm'])
            except ValueError as e:assert 'explicit note-mechanics preview' in str(e)
            else:raise AssertionError('Stage chart accepted without explicit preview opt-in')
        charts+=1
assert charts==724
assert sum(len(s['charts']) for s in catalog['songs'] if s['key'] in original_catalog)==703
for source_id,override in backstage_overrides().items():
    song=next(s for s in catalog['songs'] if s['id']==source_id)
    chart=next(c for c in song['charts'] if c['sourceDifficulty']=='ENCORE')
    assert chart['difficulty']==('ENCORE' if override.get('hide_backstage')=='true' else 'BACKSTAGE')
    for source_key,dest_key in [('name','title'),('artist','artist'),('bpm_display','bpm'),('jacket_artist','jacketCredit')]:
        if source_key in override:assert chart[dest_key]==override[source_key],(source_id,source_key)
    assert chart['audioKey']==override.get('audio_id','music_chart_'+song['key']).removeprefix('music_chart_')
    assert chart['jacketKey']==override.get('jacket','song_'+song['key']).removeprefix('song_')
for special in source_structs('create_shatter_list','global.shatter_order'):
    if 'goto_room' in special:continue
    song=next(s for s in catalog['songs'] if s['key']=='shatter_'+str(special['song_id']))
    chart=song['charts'][0]
    assert song['title']==special['name'] and song['artist']==special['artist']
    assert chart['sourceSongKey']==special['chart_id'] and chart['sourceDifficulty']==special['difficulty_name']
    assert chart['level']==special['difficulty_number'] and chart['designer']==special['note_designer']
    assert chart['audioKey']==special['audio_id'].removeprefix('music_chart_')
    assert chart['jacketKey']==special['jacket'].removeprefix('song_') and chart['noteMechanicsOnly']
report=json.loads((PROJECT/'Docs/import-report.json').read_text(encoding='utf-8'))
assert len(report['sourceCharts'])==805 and not report['excluded']
for item in report['sourceCharts']:
    source=ORIGINAL/'Charts'/item['file'];copy=DEST/'SourceCharts'/item['file']
    assert copy.read_bytes()==source.read_bytes()
    assert hashlib.sha256(copy.read_bytes()).hexdigest()==item['sha256']
for image in (DEST/'Art').glob('*.png'):Image.open(image).verify()
for image in (DEST/'Fonts').glob('*.png'):Image.open(image).verify()
geometry=json.loads((DEST/'Art/sprites.json').read_text(encoding='utf-8'))
for sprite in geometry['sprites']:
    p=archive.named('SPRT')[sprite['name']]
    assert (sprite['width'],sprite['height'],sprite['originX'],sprite['originY'],sprite['frames'])==tuple(archive.u32(p+o) for o in (4,8,48,52,84))
    for frame in range(sprite['frames']):assert (DEST/'Art'/f'{sprite["name"]}_{frame}.png').is_file()
for name in ['fnt_monacovs','fnt_credits','fnt_phosphor','fnt_difficulty']:
    font=json.loads((DEST/'Fonts'/f'{name}.json').read_text(encoding='utf-8'));p=archive.named('FONT')[name]
    pointers=struct.unpack_from('<'+'I'*archive.u32(p+56),archive.data,p+60)
    assert len(font['glyphs'])==len(pointers)
    for glyph,gp in zip(font['glyphs'],pointers):
        assert tuple(glyph[k] for k in ['code','x','y','width','height','advance','offset'])==struct.unpack_from('<5H2h',archive.data,gp)
    assert font['lineHeight']==archive.u32(p+52)
    if name=='fnt_phosphor':
        atlas=Image.open(DEST/'Fonts'/font['atlas'])
        glyph=next(g for g in font['glyphs'] if g['code']==ord('A'))
        box=atlas.crop((glyph['x'],glyph['y'],glyph['x']+glyph['width'],glyph['y']+glyph['height'])).getbbox()
        assert box==(0,7,5,14) and font['ascenderOffset']==6
for sprite,frames in [('sp_note_bumper_timing_normal',3),('sp_note_chip_mine_normal',2),('sp_note_bumper_mine_normal',3),
                      ('sp_noteparticle',5),('pt_diamonddust',4),('sp_pixel',1)]:
    for frame in range(frames):assert (DEST/'Art'/f'{sprite}_{frame}.png').is_file()
assert next(s for s in geometry['sprites'] if s['name']=='sp_pressindicator_iidxstyle')['frames']==2
assert next(s for s in geometry['sprites'] if s['name']=='sp_holdnote_overlay')['frames']==5
for name in ['sfx_startsong_2024','sfx_songsel_beginsong']:
    p=sounds[name];assert archive.u32(p+28)==0
    p=audio_table[archive.u32(p+32)]
    assert (DEST/'Audio'/f'{name}.ogg').read_bytes()==archive.data[p+4:p+4+archive.u32(p)]
assert next(s for s in geometry['sprites'] if s['name']=='sp_newtransitiondrapes')['frames']==8
for name,size in [('sp_fullcombo',(40,22,20,11,1)),('sp_allcrit',(52,22,26,11,1))]:
    sprite=next(s for s in geometry['sprites'] if s['name']==name)
    assert tuple(sprite[k] for k in ['width','height','originX','originY','frames'])==size
from import_background import evidence
background,_=evidence()
assert json.loads((PROJECT/'Docs/Research/native_background.json').read_text(encoding='utf-8'))==background
from import_song_transitions import evidence as transition_evidence
assert json.loads((PROJECT/'Docs/Research/song_transitions.json').read_text(encoding='utf-8'))==transition_evidence()
from import_clear_effect import evidence as clear_evidence
assert json.loads((PROJECT/'Docs/Research/clear_effect.json').read_text(encoding='utf-8'))==clear_evidence()
from import_song_menu import evidence as menu_evidence,duration,SPRITES,SOUNDS
assert json.loads((PROJECT/'Docs/Research/song_menu.json').read_text(encoding='utf-8'))==menu_evidence()
from import_song_menu_chrome import evidence as chrome_evidence,SPRITES as CHROME_SPRITES
chrome,_=chrome_evidence()
assert json.loads((PROJECT/'Docs/Research/song_menu_chrome.json').read_text(encoding='utf-8'))==chrome
for name in CHROME_SPRITES:assert any(s['name']==name for s in geometry['sprites'])
gradient=Image.open(DEST/'Art/sp_v3bg_mainmenu_0.png').convert('RGBA')
assert gradient.size==(320,992) and gradient.getextrema()[3]==(255,255)
for y in range(992):
    assert gradient.crop((0,y,320,y+1)).getextrema()==tuple((v,v) for v in gradient.getpixel((0,y)))
pattern=Image.open(DEST/'Art/sp_v4bg_pattern_0.png').convert('RGBA')
assert pattern.size==(320,180) and pattern.getextrema()==((0,0),(0,0),(0,0),(0,74))
effect_layer=next(layer for layer in chrome['layers'] if layer.get('effect')=='_filter_heathaze')
assert effect_layer['sprite']=='sp_v4bg_pattern' and effect_layer['backgroundVisible']
media=json.loads((DEST/'menu.json').read_text(encoding='utf-8'))['previews']
assert len(media)==225 and len({e['key'] for e in media})==225
for entry in media:
    payload=archive.sound_payload(entry['sourceSound'])
    assert (DEST/entry['file']).read_bytes()==payload
    assert hashlib.sha256(payload).hexdigest()==entry['sha256']
    assert entry['previewLength']==duration(payload) and entry['previewLength']>0
    assert entry['songLength']==duration((DEST/'Audio'/f'{entry["key"]}.ogg').read_bytes())
for name in SOUNDS:
    p=sounds[name];assert archive.u32(p+28)==0
    p=audio_table[archive.u32(p+32)]
    assert (DEST/'Audio'/f'{name}.ogg').read_bytes()==archive.data[p+4:p+4+archive.u32(p)]
for name in SPRITES:assert any(s['name']==name for s in geometry['sprites'])
assert (PROJECT/'Assets/Resources/Vision/NativeBackgroundGlow.shader').is_file()
assert (PROJECT/'Assets/Resources/Vision/NativeGlowKernel.cginc').is_file()
scarlet=next(c for s in catalog['songs'] if s['key']=='crimson' for c in s['charts'] if c['difficulty']=='BACKSTAGE')
crosshatch=next(c for s in catalog['songs'] if s['key']=='crosshatch' for c in s['charts'] if c['difficulty']=='OPENING')
there=next(c for s in catalog['songs'] if s['key']=='there' for c in s['charts'] if c['sourceDifficulty']=='ENCORE')
assert there['level']=='12+' and there['notes']==1147 and there['scoringNotes']==1492 and there['noteMechanicsOnly']
assert len(json.loads((DEST/there['file']).read_text(encoding='utf-8'))['stageModifiers']['events'])==175
crosshatch_data=json.loads((DEST/crosshatch['file']).read_text(encoding='utf-8'))
assert crosshatch['level']=='4' and crosshatch['notes']==324 and crosshatch['scoringNotes']==477
assert len(crosshatch_data['timingMarkers'])==51 and len(crosshatch_data['tempos'])==1
timing_proof=json.loads((PROJECT/'Docs/Research/crosshatch_opening.json').read_text(encoding='utf-8'))
assert timing_proof['sourceSha256']==crosshatch_data['sourceSha256']
data=json.loads((DEST/scarlet['file']).read_text(encoding='utf-8'))
assert scarlet['title']=='Scarlet Death' and scarlet['artist']=='lexycat' and scarlet['audioKey']=='scarlet'
assert len(data['stageModifiers']['events'])==1354 and data['stageModifiers']['object']=='obj_scarletdeath_gimmick'
assert data['scoringNotes']==scarlet['originalScoringNotes']==3091
# Real-chart corruption cases: unsupported objects must not turn into ordinary
# notes, and preview mode must not swallow unknown stage records.
original=(DEST/scarlet['originalChartFile']).read_bytes()
timing=original.index(b'\xa0\xa2\x08')
first_event=original.index(b'\xe0\xe4\x01\xe5obj_scarletdeath_gimmick\x00\xe2')+len(b'\xe0\xe4\x01\xe5obj_scarletdeath_gimmick\x00\xe2')
bad_kind=bytearray(original);bad_kind[timing+2]=9
bad_lane=bytearray(original);bad_lane[timing+4]=3
bad_time=bytearray(original);struct.pack_into('<f',bad_time,timing+6,float('nan'))
bad_event=bytearray(original);bad_event[first_event]=0xec
with tempfile.TemporaryDirectory(prefix='vision-chart-validation-') as folder:
    for label,payload in [('unknown note',bad_kind),('invalid bumper lane',bad_lane),('NaN time',bad_time),('unknown stage record',bad_event)]:
        path=Path(folder)/'invalid.vsb';path.write_bytes(payload)
        try:read_chart(path,420,allow_stage_preview=True)
        except ValueError:pass
        else:raise AssertionError(f'Importer accepted {label}')
message=f'PASS: {len(checked_audio)} original music payloads, 225 menu previews and 3 menu sounds match source; {charts} converted charts match source; stage events preserved with preview opt-in; corrupt/unknown events rejected; all 805 raw charts preserved; all PNG files decode.'
print(message)
with (PROJECT/'Validation/checks.log').open('a') as f:f.write(message+'\n')
