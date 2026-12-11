"""Native menu chrome, collaboration links and precomputed chart stats."""
import argparse
import configparser
import json
import math
import re
from pathlib import Path
from import_original import PROJECT, ORIGINAL, DEST

SHATTER_IDS = [1001,1002,1000,1003,1006,1007,1016,1005,1008,1009,1013,1014,1018,1020,1011,1012,1015,1021,1022,1017,1019]
INVALID_STATS = []

def chart_stats(source, key, length):
    stats = configparser.ConfigParser()
    stats.read(source.with_suffix('.stats'), encoding='utf-8-sig')
    def number(name):
        value = stats.get('stats', name, fallback='0').strip('"')
        try:
            result = float(value)
            if math.isfinite(result):
                return result
        except ValueError:
            pass
        INVALID_STATS.append(dict(file=str(source.relative_to(ORIGINAL)),field=name,value=value))
        return 0
    mods = configparser.ConfigParser()
    mods.read(source.with_suffix('.vmv'), encoding='utf-8-sig')
    weight = float(mods.get('mods', 'weight', fallback='0').strip('"'))
    if not stats.has_section('stats') or length <= 0:
        return [0.0]*6
    average = number('averageDensity')
    if key in ('plaudite','n7'):
        length /= 2
        average *= 2
    multi = number('multiNoteCount')
    base = (number('noteCount')-number('holdPieces')+average+multi*.75)/(length/3)*4/1.25
    chip = (number('normalNotes')/1.5-multi/2.5)/(length/20)+base-20
    stream = average*5+base/2-min(300,max(0,multi))/10-40
    t1 = (number('bumpers')/2+number('holdNotes')/2)/(length/20)
    t2 = ((number('jackStat')+number('chainStat'))/2300-max(0,(length-180)/2.5))/1.5
    return [max(0,chip)**1.025,max(0,t1+base+t2-20)**1.025,max(0,stream)**1.025,
            max(0,multi/1.5/(length/20)+base)**1.025,number('peakDensity')*4-30,max(0,weight)**.77]

def main(skip_art=False):
    source = (PROJECT/'Docs/Research/Phase02J/gml_GlobalScript_create_collab_origins.gml').read_text(encoding='utf-8-sig')
    origins = {}
    for name,url,ids in re.findall(r'name:\s*"([^"]+)",\s*url:\s*"([^"]+)",\s*songs:\s*\[([^\]]*)\]',source):
        for ident in map(int,re.findall(r'\d+',ids)):
            origins[ident] = dict(name=name,url=url)
    catalog = json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))
    media = {p['key']:p for p in json.loads((DEST/'menu.json').read_text(encoding='utf-8'))['previews']}
    for song in catalog['songs']:
        song['origin'] = origins.get(song['id'])
        for chart in song['charts']:
            # Original paths are rooted under Charts, not the exported cache.
            source = ORIGINAL / 'Charts' / chart['originalChartFile'].removeprefix('SourceCharts/')
            audio = chart.get('audioKey') or song['key']
            chart['menuStats'] = chart_stats(source,Path(chart['originalChartFile']).parts[-2],media[audio]['songLength'])
    (DEST/'catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
    pack_path = DEST/'packs.json'
    packs = json.loads(pack_path.read_text(encoding='utf-8'))
    if not any(p['key']=='boundary-shatter' for p in packs['packs']):
        packs['packs'].append(dict(key='boundary-shatter',name='Boundary Shatter',songs=SHATTER_IDS))
    pack_path.write_text(json.dumps(packs,ensure_ascii=False,indent=2),encoding='utf-8')
    from import_pack_select import update_packs
    if (DEST/'shop.json').exists(): update_packs()
    (PROJECT/'Docs/Research/Phase02J/menu-stats-invalid.json').write_text(json.dumps(INVALID_STATS,indent=2),encoding='utf-8')
    if not skip_art:
        from import_gameplay_ui import main as import_ui
        import_ui(sprites=['sp_ratingBoxClasses','sp_songselect_tooltips','sp_points','sp_battery','sp_techstats2025','sp_font_techstat'],font_names=())
        from PIL import Image
        from import_original import Archive
        archive=Archive(ORIGINAL/'data.win');p=archive.named('SPRT')['sp_font_techstat']
        width,height,count=archive.u32(p+4),archive.u32(p+8),archive.u32(p+84)
        atlas=Image.new('RGBA',(width*count,height));glyphs=[]
        for frame in range(count):
            image=Image.open(DEST/'Art'/f'sp_font_techstat_{frame}.png').convert('RGBA');atlas.paste(image,(width*frame,0))
            left,top,right,bottom=image.getbbox() or (0,0,0,0)
            # Proportional glyphs trim the leading transparent columns, while
            # retaining the sprite's origin. Native x=120 therefore ends at107.
            glyphs.append(dict(code=48+frame,x=width*frame+left,y=top,width=right-left,height=bottom-top,
                               advance=right-left+1,offset=-archive.u32(p+48),offsetY=top-archive.u32(p+52),kerning=[]))
        glyphs.append(dict(code=63,x=0,y=0,width=0,height=0,advance=3,offset=0,offsetY=0,kerning=[]))
        atlas.save(DEST/'Fonts/techstats.png')
        (DEST/'Fonts/techstats.json').write_text(json.dumps(dict(name='techstats',atlas='techstats.png',lineHeight=height,
            ascenderOffset=0,scaleX=1,scaleY=1,glyphs=glyphs),indent=2),encoding='utf-8')
    print('Imported menu chrome, native collaboration links, six chart stats and the independent Boundary Shatter pack.')

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--skip-art',action='store_true')
    main(parser.parse_args().skip_art)
