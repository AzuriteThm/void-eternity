#!/usr/bin/env python3
"""Source-defined pack/artist/version data, play-only caches and native UI assets."""
import argparse,json,re,struct
from pathlib import Path
from import_original import PROJECT,DEST,ORIGINAL,Archive,read_catalog,extract_art

def main(skip_art=False):
    source=(PROJECT/'Docs/Research/Phase02I/gml_GlobalScript_create_song_packs.gml').read_text(encoding='utf-8-sig')
    packs={key:{'key':key,'name':name,'songs':[int(n) for n in re.findall(r'\d+',ids)]}
        for key,name,ids in re.findall(r'(\w+):\s*\{\s*name: "([^"]+)",\s*songs: \[([^\]]*)\]',source)}
    packs['mainstory']['songs']=list(dict.fromkeys(i for n in range(1,8) for i in packs['ch'+str(n)]['songs']))
    ordered=[packs[k] for k in ['mainstory','ch1','ch2','ch3','ch4','ch5','ch6','ch7','cha','single','collaboration','srshowdown']]
    ordered.extend([{'key':'all','name':'All Songs','songs':list(dict.fromkeys(i for p in ordered for i in p['songs']))},{'key':'favourites','name':'Favorites','songs':[]}])
    (DEST/'packs.json').write_text(json.dumps({'packs':ordered},ensure_ascii=False,indent=2),encoding='utf-8')
    artist_map={}
    for line in (ORIGINAL/'artists.vsd').read_text(encoding='utf-8-sig').splitlines():
        if ':' in line:
            key,value=line.split(':',1);artist_map[key]=value.split(';')
    backstage=(PROJECT/'Docs/Research/Phase02I/gml_GlobalScript_create_song_backstages.gml').read_text(encoding='utf-8-sig')
    explicit_artists={}
    for block in re.split(r'\bsong_id:\s*',backstage)[1:]:
        artists=re.search(r'sort_artists:\s*(\[[^\]]+\])',block)
        if artists:explicit_artists[int(re.match(r'\d+',block)[0])]=json.loads(artists[1])
    original={s['key']:s for s in read_catalog(ORIGINAL/'song_information.bin')}
    catalog=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))
    for song in catalog['songs']:
        song['category']=song.get('category','MAIN');song['version']=original.get(song['key'],{}).get('version','0')
        song['sortTitle']=song['title'].replace('あ','A').lower()
        song['sortArtists']=artist_map.get(str(song['id']),[song['artist']])
        for info in song['charts']:
            slot=info['menuSlot'];info['constant']=song['levels'][slot]['constant'] if song['levels'] else -9999
            info['sortArtists']=artist_map.get(str(song['id'])+'B',explicit_artists.get(song['id'],song['sortArtists'])) if slot==3 else song['sortArtists']
            data=json.loads((DEST/info['file']).read_text(encoding='utf-8'));buf=bytearray(b'VNP1'+struct.pack('<ii',len(data['notes']),data['scoringNotes']))
            for n in data['notes']:buf.extend(struct.pack('<iiffdiB',n['kind'],n['lane'],n['time'],n['end'],n.get('tickInterval',0),n.get('ticks',0),n.get('sourceReverseHold',False)))
            cache=Path(info['file']).with_suffix('.vnp');(DEST/cache).write_bytes(buf);info['playCacheFile']=cache.as_posix()
    (DEST/'catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
    from import_menu_cards import main as cards
    cards()
    if not skip_art:
        from import_gameplay_ui import main as ui
        a=Archive(ORIGINAL/'data.win');names=[n for n in a.named('SPRT') if n.startswith('sp_2023res_') or n in ['bg_eventline','sp_favourite','sp_challengegauge_inner','sp_challengegauge_outer','sp_challengegauge_types','sp_resultJudgementsNew','sp_songselect_shatter_track','sp_lifedepleted','sp_lifedepleted_tint']]
        ui(sprites=names,font_names=('fnt_resultsscore','fnt_2026results'))
        for name in ['notesnd_1','notesnd_2','notesnd_3','sfx_note_hit','_2024resultsleadin','_2024results','sfx_failsong']:
            a.sound(name,DEST/'Audio'/f'{name}.ogg')
        from import_results_ui import main as results_ui
        results_ui()
    from import_menu_chrome import main as chrome
    chrome(skip_art=skip_art)
    print('Source packs/artist aliases and compact play caches:',len(catalog['songs']),'entries.')
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--skip-art',action='store_true');args=parser.parse_args();main(args.skip_art)
