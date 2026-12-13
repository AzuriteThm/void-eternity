"""Import literal settings metadata and original 2025 option artwork, read-only."""
import hashlib
import json
import re
import shutil
from import_original import Archive, ORIGINAL, DEST, PROJECT
from import_gameplay_ui import main as import_ui


def balanced(text, start, opening, closing):
    depth = 0
    quoted = escaped = False
    for i in range(start, len(text)):
        c = text[i]
        if quoted:
            if escaped:
                escaped = False
            elif c == '\\':
                escaped = True
            elif c == '"':
                quoted = False
            continue
        if c == '"':
            quoted = True
        elif c == opening:
            depth += 1
        elif c == closing:
            depth -= 1
            if depth == 0:
                return text[start:i + 1], i + 1
    raise ValueError('Unbalanced original settings source')


def records(text):
    i = 1
    while i < len(text) - 1:
        if text[i] == '{':
            block, i = balanced(text, i, '{', '}')
            yield block
        else:
            i += 1


def metadata():
    source = PROJECT / 'Docs/Research/Phase02I/gml_GlobalScript_define_options.gml'
    text = source.read_text(encoding='utf-8-sig')
    groups, _ = balanced(text, text.index('[', text.index('global.options_categories =')), '[', ']')
    categories = []
    for group in records(groups):
        categories.append(dict(title=json.loads(re.search(r'title:\s*(".*?")', group)[1]),
                               options=[int(x) for x in re.findall(r'UnknownEnum.Value_(\d+)', group)]))
    # The original always appends Manage Achievements. Title Screen is conditional.
    categories[4]['options'].append(42)
    categories[3]['options'].append(58)
    data, _ = balanced(text, text.index('[', text.index('global.system_options =')), '[', ']')
    options = []
    for i, block in enumerate(records(data)):
        row = dict(id=i, name=json.loads(re.search(r'name:\s*(".*?")', block)[1]))
        for key in ('description', 'key'):
            match = re.search(r'\b' + key + r':\s*("(?:\\.|[^"\\])*")', block)
            if match:
                row[key] = json.loads(match[1])
        row['type'] = int(re.search(r'\btype:\s*(\d+)', block)[1])
        for key in ('values', 'increments', 'slider_range'):
            match = re.search(r'\b' + key + r':\s*(\[[^\]]*\])', block)
            if match:
                row[{'slider_range': 'range'}.get(key, key)] = json.loads(match[1].replace('infinity', '10000'))
        match = re.search(r'default_value:\s*(\d+)', block)
        row['defaultValue'] = int(match[1]) if match else 0
        row['decimals'] = int(re.search(r'decimals:\s*(\d+)', block)[1]) if 'decimals:' in block else 0
        row['enforceRange'] = 'enforce_range: true' in block
        if i == 14:
            row['description'] = 'When enabled, pressing {0} restarts the song immediately.'
        options.append(row)
    assert len(options) == 58
    options.append(dict(id=58, name='Developer Mode', type=0, values=['Disabled', 'Enabled'],
                        defaultValue=0, key='developerOptions', description='Enables development shortcuts, including the three-Tab theory clear.'))
    return dict(categories=categories, options=options), source


def main(skip_art=False):
    data, source = metadata()
    sprites = ['sp_options2025', 'sp_options2025_bg1', 'sp_options2025_bg2', 'sp_newopt_cursors', 'bg_eventline', '_filter_underwater_noise_sprite', 'sp_hit_display', 'sp_hitdisplay_note']
    if not skip_art:
        import_ui(sprites=sprites, font_names=('fnt_phosphor_2a',))
    (DEST / 'options.json').write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
    archive = Archive(ORIGINAL / 'data.win')
    audio = {}
    for name in ['sysmusic_green_menu', 'sfx_songsel_cursorOLD', 'sfx_songsel_selectOLD', 'sound0']:
        audio[name] = archive.sound(name, DEST / 'Audio' / (name + '.ogg'))
    achievements_source=(PROJECT/'Docs/Research/Options/gml_GlobalScript_create_achievements.gml').read_text(encoding='utf-8-sig')
    array,_=balanced(achievements_source,achievements_source.index('[',achievements_source.index('global.achievements =')),'[',']')
    achievements=[]
    for block in records(array):
        row={}
        for key in ('name','description','internal'):
            match=re.search(r'\b'+key+r':\s*("(?:\\.|[^"\\])*")',block)
            row['internalName' if key=='internal' else key]=json.loads(match[1]) if match else ''
        row['hidden']='hidden: true' in block
        achievements.append(row)
    (DEST/'achievements.json').write_text(json.dumps(dict(achievements=achievements),ensure_ascii=False,indent=2),encoding='utf-8')
    manual = DEST / 'Manual/vivid_stasis User Manual.pdf'
    manual.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(ORIGINAL / manual.name, manual)
    evidence = PROJECT / 'Docs/Research/Options'
    evidence.mkdir(exist_ok=True)
    (evidence / 'import-manifest.json').write_text(json.dumps(dict(
        definitionSha256=hashlib.sha256(source.read_bytes()).hexdigest(), audio=audio,
        manualSha256=hashlib.sha256(manual.read_bytes()).hexdigest(),
        originalOptions=58, hostOptions=1), indent=2), encoding='utf-8')
    print('Imported five original categories, 58 source definitions + Developer Mode, artwork, font, music and manual.')


if __name__ == '__main__':
    main()
