"""Import native room artwork and mod-to-layer bindings from read-only GML exports."""
import json
import re
import shutil
import sys
from pathlib import Path

from import_original import Archive, ORIGINAL, extract_art

ROOT = Path(__file__).resolve().parents[1]
ROOMS = {
    'astellion': 'fl_astellion', 'extendnova': 'extendnova', 'lastwish': 'lastwish',
    'multigrode': 'firstbreath', 'pictured': 'scarletdeath', 'plaudite': 'plaudite',
    'scarletdeath': 'scarletdeath', 'sekaisen': 'sekaisen', 'self': 'self',
    'starcrashers': 'starcrashers', 'stopmotion': 'stopmotion',
}


def split_args(text):
    result, start, depth = [], 0, 0
    for i, c in enumerate(text):
        if c in '([': depth += 1
        elif c in ')]': depth -= 1
        elif c == ',' and depth == 0:
            result.append(text[start:i].strip()); start = i + 1
    return result + [text[start:].strip()]


def main():
    sources = {p.stem: p for p in (ROOT / 'Docs/Research').rglob('*.gml')}
    output, wanted = [], set()
    for short, room_short in ROOMS.items():
        obj = 'obj_' + short + '_gimmick'
        name = 'scene_gameplay_' + room_short
        room = json.loads((ROOT / 'Docs/Research/NativeVsm' / (name + '.json')).read_text(encoding='utf-8-sig'))
        source = '\n'.join(p.read_text(encoding='utf-8-sig') for key, p in sources.items() if key.startswith('gml_Object_' + obj + '_'))
        handles = dict(re.findall(r'(\w+)\s*=\s*layer_(?:background_get_id\(layer_)?get_id\("([^"\n]+)"', source))
        rules = {}
        for kind, args in re.findall(r'layer_(background_alpha|set_visible)\(([^;]+)\);', source):
            parts = split_args(args)
            if len(parts) != 2: continue
            target = handles.get(parts[0])
            quoted = re.findall(r'"([^"\n]+)"', parts[0])
            if quoted: target = quoted[0]
            mod = re.fullmatch(r'cc\.mod_(\w+)', parts[1])
            if target and mod:
                rules.setdefault(target, {})['alphaMod' if kind == 'background_alpha' else 'visibleMod'] = mod[1]
        for layer, mod in re.findall(r'\["([^"\n]+)", "(\w+)"\]', source):
            rules.setdefault(layer, {})['alphaMod'] = mod
        layers = []
        for layer in room['Layers']:
            if layer['LayerType'] != 'Background': continue
            data = layer['Data']; sprite = data.get('Sprite') or ''
            if sprite: wanted.add(sprite)
            layer_name = layer['LayerName'].strip('"')
            layers.append(dict(name=layer_name, sprite=sprite, depth=int(layer['LayerDepth']),
                               color=int(data['Color']), visible=data['Visible'] == 'True' and layer['IsVisible'] == 'True',
                               stretch=data['Stretch'] == 'True', tileX=data['TiledHorizontally'] == 'True',
                               tileY=data['TiledVertically'] == 'True',
                               x=float(layer['XOffset']), y=float(layer['YOffset']),
                               vx=float(layer['HSpeed']), vy=float(layer['VSpeed']),
                               frame=float(data['FirstFrame']), fps=float(data['AnimationSpeed']),
                               **rules.get(layer_name, {})))
            if layer.get('EffectType') and layer.get('EffectEnabled')=='True':
                effect=layer['EffectType'].strip('"')+'_shader'
                layers[-1]['effect']=dict(name=layer_name,shader=effect,depth=int(layer['LayerDepth']),visible=True,
                    properties=[dict(name=p['Name'].strip('"'),kind=p['Kind'],value=p['Value'].strip('"')) for p in layer['EffectProperties']])
        output.append(dict(stage=obj, room=name, layers=layers))
    # Event actors use their original sprite names, sizes, origins and frames.
    wanted |= {'sp_sc_firework_star', 'sp_sc_firework_particle', 'sp_sc_centerrect_red', 'sp_sc_centerrect_black',
               'sp_scmask_town', 'sp_scmask_buildup', 'sp_scmask_alli', 'sp_scmask_sat',
               'sp_self_stargazing', 'sp_self_stargazing_tsuki'}
    wanted |= {'sp_lastwish_text', 'sp_sekaisen_track', 'sp_sekaisen_point', 'sp_cg_train', 'sp_stopmotion_opbar'}
    wanted |= {'sp_extnova_hpbar', 'sp_extnova_hpbar_fill'}
    ar = Archive(ORIGINAL / 'data.win')
    sprite_names = ar.named('SPRT')
    native_sources = [p for p in sources.values() if 'NativeVsm' in p.parts or 'FilterAudit' in p.parts]
    for p in native_sources:
        wanted.update(s for s in re.findall(r'\b(?:sp_|bg_)\w+', p.read_text(encoding='utf-8-sig')) if s in sprite_names)
    # Include sprites supplied as object defaults, not mentioned by draw_self().
    actors=[]
    object_names = {re.match(r'gml_Object_(.+)_(?:PreCreate|Create|Step|Draw|Other|Alarm)_\d+$', p.stem)[1]
                    for p in native_sources if re.match(r'gml_Object_(.+)_(?:PreCreate|Create|Step|Draw|Other|Alarm)_\d+$', p.stem)}
    objects=ar.named('OBJT'); sprite_pointers=ar.pointers('SPRT')
    for name in sorted(object_names & objects.keys()):
        index=ar.u32(objects[name]+4)
        if index>=len(sprite_pointers): continue
        sprite=ar.string(ar.u32(sprite_pointers[index]));wanted.add(sprite)
        actors.append(dict(name=name,sprite=sprite))
    # Absolute song-clock dialogue cues. Interactive post-song scripts remain
    # separate from timed cues; never execute GML or infer a branch from text.
    scripts=[]
    for p in native_sources:
        if not p.stem.startswith('gml_GlobalScript_ss_'): continue
        source=p.read_text(encoding='utf-8-sig');cues=[];speaker=''
        pattern=r'__CoroutineAwait\(function\(\)\s*\{\s*return c_play(m?)\(([^)]+)\);\s*\}\);\s*__CoroutineThen\(function\(\)\s*\{(.*?)\n        \}\);'
        for match in re.finditer(pattern,source,re.S):
            numbers=[float(x.strip()) for x in match[2].split(',')]
            seconds=numbers[0]*60+numbers[1]+numbers[2]/1000 if match[1] else numbers[0]
            body=match[3]
            speakers=re.findall(r'name_set\("((?:[^"\\]|\\.)*)"\)',body)
            if speakers:speaker=json.loads('"'+speakers[-1]+'"')
            texts=re.findall(r'\btext\((?:@@string@@\()?"((?:[^"\\]|\\.)*)"',body)
            clear='text_clear()' in body
            mods=[dict(name=n,value=float(v)) for n,v in re.findall(r'cc\.mod_(\w+)\s*=\s*([-\d.]+);',body)]
            if texts or clear or mods:
                text=json.loads('"'+texts[0]+'"') if texts else ''
                raw_text=text;text=re.sub(r'`\w\{[^}]*\}','',text)
                cues.append(dict(time=seconds,speaker=speaker,text=text,rawText=raw_text,clear=clear,mods=mods,modOnly=not texts and not clear))
        if cues:scripts.append(dict(name=p.stem[len('gml_GlobalScript_'):],cues=cues))
    stop_source=sources['gml_Object_obj_stopmotion_gimmick_Create_0'].read_text(encoding='utf-8-sig')
    stop_backgrounds=re.search(r'areabgs = \[([^]]+)\]',stop_source)[1].split(', ')
    multi_source=sources['gml_Object_obj_multigrode_gimmick_Create_0'].read_text(encoding='utf-8-sig')
    dialogue=[dict(speaker=json.loads('"'+sender+'"'),text=json.loads('"'+text+'"'))
              for sender,text in re.findall(r'sender: "((?:[^"\\]|\\.)*)",\s*txt: "((?:[^"\\]|\\.)*)"',multi_source)]
    pic_source=sources['gml_Object_o_pictured_2_dialbox_Create_0'].read_text(encoding='utf-8-sig')
    pic_speech=json.loads(re.search(r'speech = (\[[^;]+\]);',pic_source)[1])
    art = ROOT / 'Assets/StreamingAssets/Vivid/Art'
    missing = [s for s in sorted(wanted) if not (art / (s + '_0.png')).exists()]
    if missing: extract_art(ar, missing)
    video=ROOT/'Assets/StreamingAssets/Vivid/Video'
    video.mkdir(exist_ok=True)
    shutil.copyfile(ORIGINAL/'MOVIE/C2B_US_MIDSONG.mp4',video/'C2B_US_MIDSONG.mp4')
    from import_native_video import main as import_video
    import_video()
    play = ROOT / 'Assets/StreamingAssets/Vivid/IcPlayer/Play'
    table_path = play / 'sprites.json'
    table = json.loads(table_path.read_text(encoding='utf-8-sig'))
    table['sprites'] = [s for s in table['sprites'] if s['name'] not in wanted]
    sprites = ar.named('SPRT')
    for name in sorted(wanted):
        p = sprites[name]
        table['sprites'].append(dict(name=name, width=ar.u32(p+4), height=ar.u32(p+8),
                                     originX=ar.u32(p+48), originY=ar.u32(p+52), frames=ar.u32(p+84)))
        for frame in range(ar.u32(p+84)):
            f = art / f'{name}_{frame}.png'
            if f.exists(): shutil.copyfile(f, play / f.name)
    table_path.write_text(json.dumps(table, indent=2) + '\n', encoding='utf-8')
    font_root=ROOT/'Assets/StreamingAssets/Vivid/Fonts'
    if not (font_root/'fnt_stopmotion.json').exists() or not (font_root/'fnt_story.json').exists():
        from import_gameplay_ui import main as import_fonts
        import_fonts([],('fnt_stopmotion','fnt_story'))
    for name in ('fnt_stopmotion','fnt_story'):
        font=json.loads((font_root/(name+'.json')).read_text())
        folder=play.parent/'Fonts'
        shutil.copyfile(font_root/(name+'.png'),folder/(name+'.png'))
        (folder/(name+'.txt')).write_text('code;x;y;width;height;advance;offset\n'+'\n'.join(';'.join(str(g[k]) for k in ('code','x','y','width','height','advance','offset')) for g in font['glyphs'])+'\n',encoding='utf-8')
    target = ROOT / 'Assets/StreamingAssets/Vivid/native-stage-scenes.json'
    target.write_text(json.dumps(dict(scenes=output,actors=actors,scripts=scripts,stopmotionBackgrounds=stop_backgrounds,
                                      commands=(ROOT/'Assets/StreamingAssets/Vivid/SourceCharts/stopmotion/COMMANDS.txt').read_text(encoding='utf-8-sig').splitlines(),
                                      dialogues=dialogue,picturedSpeech=pic_speech), indent=2) + '\n', encoding='utf-8')
    print('Imported', len(output), 'scenes,', sum(len(s['layers']) for s in output), 'background layers,', len(wanted), 'native sprites')


if __name__ == '__main__': main()
