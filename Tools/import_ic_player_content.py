"""Provide complete native charts to the unmodified IC chart reader.

The original binary chart remains the source of truth. This exports notes as
well as tempo, rather than giving IC a tempo-only chart beside a second judge.
"""
import json
import os
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CONTENT = ROOT / 'Assets/StreamingAssets/Vivid'


def export(destination=None):
    destination = Path(destination or CONTENT / 'IcPlayer')
    charts_root = destination / 'Charts'
    catalog = json.loads((CONTENT / 'catalog.json').read_text(encoding='utf-8-sig'))
    count = 0
    for song in catalog['songs']:
        for index, info in enumerate(song['charts']):
            source = json.loads((CONTENT / info['file']).read_text(encoding='utf-8-sig'))
            # A native variant can use a different song's audio, title and jacket.
            # Each entry therefore represents one exact chart, never a folder merge.
            folder = charts_root / f"{song['id']:04d}_{index}"
            folder.mkdir(parents=True, exist_ok=True)
            diff = info['sourceDifficulty']
            number = lambda n: format(n, '.17g')
            rows = [number(t['time'] * 1000) + ',3,0,b:' + number(t['bpm'])
                    for t in source['tempos']]
            for note in source['notes']:
                row = [number(note['time'] * 1000), str(note['kind']), str(note['lane'])]
                if note['kind'] == 2:
                    row.append(number(note['end'] * 1000))
                rows.append(','.join(row))
            (folder / (diff + '.vsc')).write_text('\n'.join(rows) + '\n', encoding='utf-8')
            shutil.copyfile(CONTENT / info['icTimelineFile'], folder / (diff + '.vsm'))
            # Preserve independent stage tempo without changing hold density.
            shutil.copyfile(CONTENT / info['icTempoFile'], folder / 'stage-tempo.vsc')
            jacket = CONTENT / 'Art' / ('song_' + info.get('jacketKey', song['key']) + '_0.png')
            if not jacket.exists():
                jacket = CONTENT / 'Art/song_generic_0.png'
            meta = dict(name=info.get('title', song['title']), artist=info.get('artist', song['artist']),
                        bpm_display=info.get('bpm', song['bpm']),
                        audio_id=os.path.relpath(CONTENT / 'Audio' / (info.get('audioKey', song['key']) + '.ogg'), folder).replace('\\','/'),
                        chart_id=song['key'])
            slot = {'OPENING': 1, 'MIDDLE': 2, 'FINALE': 3, 'ENCORE': 4}.get(diff, 0)
            if slot:
                meta['difficulty_display_' + str(slot)] = info['level']
            (folder / 'info.json').write_text(json.dumps(meta, ensure_ascii=False), encoding='utf-8')
            # Config, VSP, CMPF and relative image references keep their source
            # directory; the host supplies this as a sidecar lookup directory.
            native = dict(source=os.path.relpath(CONTENT / info['originalChartFile'],folder).replace('\\','/'),
                          jacket=os.path.relpath(jacket,folder).replace('\\','/'), scoringNotes=info['scoringNotes'],
                          notes=source['notes'], song=song['key'], chart=index)
            (folder / 'native.json').write_text(json.dumps(native, ensure_ascii=False), encoding='utf-8')
            info['icPlayerChart'] = f"IcPlayer/Charts/{folder.name}/{diff}.vsc"
            count += 1
    (CONTENT / 'catalog.json').write_text(json.dumps(catalog, ensure_ascii=False, indent=2), encoding='utf-8')
    # Keep the IC SkinProvider's Content/Play and Content/Fonts convention intact.
    for source_name, target_name in [('Art', 'Play'), ('Fonts', 'Fonts')]:
        target = destination / target_name
        target.mkdir(parents=True, exist_ok=True)
        for path in (CONTENT / source_name).iterdir():
            if path.is_file() and path.suffix.lower() in ('.png', '.txt'):
                to = target / path.name
                if not to.exists() or to.stat().st_size != path.stat().st_size:
                    shutil.copyfile(path, to)
    aliases={'sp_hud_overlay':'sp_gameplayoverlay2024_0', 'sp_hud_level':'sp_newdifficultylevel_0'}
    aliases.update({'sp_combofont_'+str(c):'sp_combofont_newer_'+str(c-32) for c in range(32,127)})
    aliases.update({'judge2_'+str(i):'sp_judgements_2_'+str(i) for i in range(6)})
    for target_prefix,source_prefix,frames in [('sp_hud_score','sp_2024cc_score',3),('sp_hud_diff','sp_newdifficultyindicator',6),('sp_hud_num','sp_newdifficultynumbers',28),('sp_hud_fc','sp_fc_indicator',3)]:
        aliases.update({target_prefix+'_'+str(i):source_prefix+'_'+str(i) for i in range(frames)})
    for name,original in aliases.items():
        source=CONTENT/'Art'/(original+'.png')
        if source.exists():shutil.copyfile(source,destination/'Play'/(name+'.png'))
    shutil.copyfile(CONTENT/'Art/sprites.json',destination/'Play/sprites.json')
    from import_marenol_texture import export as export_marenol_texture
    export_marenol_texture(destination/'Play')
    # Native font metrics are already exported losslessly as JSON.
    for path in (CONTENT/'Fonts').glob('*.json'):
        data=json.loads(path.read_text(encoding='utf-8-sig'))
        if 'glyphs' not in data:continue
        (destination/'Fonts'/(path.stem+'.txt')).write_text('code;x;y;width;height;advance;offset\n'+'\n'.join(';'.join(str(g[k]) for k in ['code','x','y','width','height','advance','offset']) for g in data['glyphs'])+'\n',encoding='utf-8')
    for subdir in ('NoteSkins','JacketMasks','particles'):
        target=destination/'Play'/subdir;target.mkdir(exist_ok=True)
        for path in (destination/'Play').glob('*.png'):
            if subdir=='NoteSkins' and path.stem.startswith(('sp_note_', 'sp_laneOverlay_')) or subdir=='JacketMasks' and 'mask' in path.stem.lower() or subdir=='particles' and path.stem.startswith('pt_'):
                shutil.copyfile(path,target/path.name)
    print(f'Exported {count} complete IC player charts to {destination}')
    return destination


if __name__ == '__main__':
    export()
