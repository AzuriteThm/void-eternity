"""Make an isolated, untouched upstream Unity project for comparison captures."""
import hashlib
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'ThirdParty/infinity-creating'
TARGET = ROOT / 'Validation/ICBaseline'


def main():
    TARGET.mkdir(parents=True, exist_ok=True)
    manifest = {}
    for name in ('Assets', 'Packages', 'ProjectSettings'):
        for path in (SOURCE / name).rglob('*'):
            if not path.is_file():
                continue
            relative = path.relative_to(SOURCE)
            dest = TARGET / relative
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(path, dest)
            if path.suffix in ('.cs', '.shader'):
                manifest[relative.as_posix()] = hashlib.sha256(path.read_bytes()).hexdigest()
    # The installed Unity 6 editor upgrades the isolated project, not the input.
    (TARGET / 'upstream-source-sha256.json').write_text(json.dumps(manifest, indent=2))
    content = ROOT / 'Assets/StreamingAssets/Vivid/IcPlayer'
    for name in ('Play', 'Fonts', 'Charts'):
        shutil.copytree(content / name, TARGET / 'Content' / name, dirs_exist_ok=True)
    # The isolated chart directory has a different parent layout. Resolve media
    # against the imported chart location without copying or changing originals.
    for info in (content / 'Charts').rglob('info.json'):
        data = json.loads(info.read_text(encoding='utf-8'))
        for key in ('audio_id', 'preview_id', 'jacket_id'):
            if data.get(key):
                data[key] = (info.parent / data[key]).resolve().as_posix()
        dest = TARGET / 'Content/Charts' / info.relative_to(content / 'Charts')
        dest.write_text(json.dumps(data, ensure_ascii=False), encoding='utf-8')
    dest = TARGET / 'Assets/Editor/PlayerBaseline.cs'
    dest.parent.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(ROOT / 'Tools/IcPlayerBaseline.cs', dest)
    print(TARGET)


if __name__ == '__main__':
    main()
