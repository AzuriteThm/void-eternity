"""Import the supplied original's 2024 startup and main-menu presentation.

Reads data.win and local media only; never launches the original executable.
The reference portrait is Storyteller, rather than the source's first portrait.
"""
import hashlib
import json
import shutil
import subprocess
from import_original import Archive, ORIGINAL, DEST, PROJECT, extract_art

SPRITES = ['sp_2024intro_logos', 'sp_bootnew_logo', 'sp_43button_sel',
    'sp_43button_unsel', 'sp_newmainBanner', 'sp_invertBanner',
    'sp_cs_storytellerport', 'sp_mapicons', 'sp_menutrans_bg',
    'sp_menutrans_corners', 'sp_menutrans_diamonds', 'sp_v4bg_rect']
ICONS = ['rhythm_play', 'multiplayer', 'course_mode', 'song_shop',
    'ch0story', 'soundscan', 'profile', 'rating_list', 'character',
    'credits', 'system_options']
SOUNDS = ['_2024intro_intro', '_2024intro_loop', '_2024mainmenu',
    'cursor', 'select', 'buzzer', 'sfx_songsel_keys', 'sfx_songsel_beginsong']

def main():
    archive = Archive(ORIGINAL/'data.win')
    extract_art(archive, SPRITES + ['sp_icon_'+name for name in ICONS])
    tips = (ORIGINAL/'loadingtips.txt').read_text(encoding='utf-8-sig').splitlines()
    (DEST/'startup.json').write_text(json.dumps(dict(tips=[t for t in tips if t.strip()]),ensure_ascii=False,indent=2),encoding='utf-8')
    records = []
    for name, p in archive.named('SPRT').items():
        if not (DEST/'Art'/f'{name}_0.png').is_file():
            continue
        records.append(dict(name=name, width=archive.u32(p+4), height=archive.u32(p+8),
            originX=archive.u32(p+48), originY=archive.u32(p+52), frames=archive.u32(p+84)))
    (DEST/'Art/sprites.json').write_text(json.dumps(dict(sprites=records), indent=2), encoding='utf-8')
    evidence = PROJECT/'Docs/Research/StartMenu'
    evidence.mkdir(parents=True, exist_ok=True)
    manifest_path = evidence/'import-manifest.json'
    previous = json.loads(manifest_path.read_text(encoding='utf-8')) if manifest_path.exists() else {}
    manifest = {'audio': {}, 'video': {}}
    for name in SOUNDS:
        manifest['audio'][name] = archive.sound(name, DEST/'Audio'/f'{name}.ogg')
    folder = DEST/'Video'
    folder.mkdir(exist_ok=True)
    source = ORIGINAL/'MOVIE/200_TITLEBGLOOP.mp4'
    digest = hashlib.sha256(source.read_bytes()).hexdigest()
    target = folder/source.name
    # Do not rewrite an identical clip that the running Editor has open.
    if not target.exists() or hashlib.sha256(target.read_bytes()).hexdigest() != digest:
        shutil.copyfile(source, target)
    manifest['video'][source.name] = digest
    # Unity's Linux video backend expects VP8/WebM. Retain the original MP4 for
    # Windows and generate this local derivative without changing frame geometry.
    portable = folder/source.with_suffix('.webm').name
    old_video = previous.get('video', {})
    valid_portable = portable.exists() and old_video.get(portable.name) == hashlib.sha256(portable.read_bytes()).hexdigest()
    if not valid_portable or old_video.get(source.name) != digest:
        print('Encoding the Linux VP8/WebM title loop...', flush=True)
        temporary = portable.with_suffix('.encoding.webm')
        try:
            subprocess.run(['ffmpeg', '-hide_banner', '-loglevel', 'error', '-y', '-i', str(source),
                '-an', '-c:v', 'libvpx', '-crf', '6', '-b:v', '8M', '-deadline', 'good',
                '-cpu-used', '4', '-threads', '4', '-pix_fmt', 'yuv420p', str(temporary)], check=True)
            temporary.replace(portable)
        finally:
            temporary.unlink(missing_ok=True)
    manifest['video'][portable.name] = hashlib.sha256(portable.read_bytes()).hexdigest()
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    print(f'Imported {len(SPRITES)+len(ICONS)} sprite sets, {len(SOUNDS)} sounds and Windows/Linux title loops.')

if __name__ == '__main__':
    main()
