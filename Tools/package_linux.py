"""Package a completed Linux Player, verify its imported data and Unix modes."""
import argparse
import gzip
import hashlib
import io
import json
from pathlib import Path
import struct
import tarfile

PROJECT = Path(__file__).resolve().parents[1]


def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def elf64(path):
    header = path.read_bytes()[:64]
    if header[:6] != b'\x7fELF\x02\x01' or struct.unpack_from('<H', header, 18)[0] != 62:
        raise ValueError(f'Expected Linux x86_64 ELF: {path}')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--name', default='void-eternity-linux-02J-renderfix')
    args = parser.parse_args()
    if not args.name or any(c not in 'abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_' for c in args.name):
        raise ValueError('Package name must be a plain filename stem')
    build = PROJECT / 'Builds/Phase02J-Linux'
    data = build / 'void-eternity_Data'
    for name in ('void-eternity.x86_64', 'UnityPlayer.so'):
        elf64(build / name)
    for name in ('globalgamemanagers', 'Managed/Assembly-CSharp.dll'):
        if not (data / name).is_file():
            raise ValueError(f'Missing Player data: {name}')
    if not any(build.rglob('libmonobdwgc-2.0.so')):
        raise ValueError('Missing Mono runtime')

    expected = PROJECT / 'Assets/StreamingAssets'
    actual = data / 'StreamingAssets'
    imported = {}
    for source in sorted(expected.rglob('*')):
        if not source.is_file() or source.suffix == '.meta':
            continue
        name = source.relative_to(expected).as_posix()
        target = actual / name
        value = digest(source)
        if not target.is_file() or target.stat().st_size != source.stat().st_size or digest(target) != value:
            raise ValueError(f'Imported data missing or altered in Player: {name}')
        imported[name] = value
    notice = actual / 'Notices/InfinityCreating-LICENSE.txt'
    if 'Copyright (c) 2026 Frollsy' not in notice.read_text(encoding='utf-8-sig'):
        raise ValueError('IC attribution missing')

    launcher = b'''#!/usr/bin/env bash
set -euo pipefail
player_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd -- "$player_dir"
exec ./void-eternity.x86_64 "$@"
'''
    readme = '''void/eternity — Phase 02J / Linux x86_64

解压后进入 void-eternity 目录，运行 ./run.sh。
保留整个目录；运行不需要 Unity Editor、Steam 或原版安装目录。
tar.gz 已保存启动脚本、Player 和运行库的 Unix 执行权限。

Enter 确认/进歌；E/F/J/I 轨道；Esc 暂停；F11 全屏。
选曲：W 目录、E 收藏、S 排序（长按筛选）、D 反序；快速连按五次 Tab 切换 SHATTER。
进歌选项：左右流速 ±1，Shift ±0.1，长按连续调整；F8 审查自动演奏。

像素 UI 共用 320×180 逻辑网格，右侧大曲绘保留高清细节。
包含全部 724 张导入谱面；普通目录隐藏教学谱。
特殊演出试玩仍缺少完整代理合成、脚本回调、Boss、视频等；试玩成绩单独保存。
Infinity Creating 游玩核心、时间轴和粒子：Copyright (c) 2026 Frollsy，MIT。
完整许可：void-eternity_Data/StreamingAssets/Notices/InfinityCreating-LICENSE.txt。

验证：Unity 6000.6.9f1 成功交叉构建；ELF 架构、导入资源哈希和压缩包权限逐项检查。
实际 Windows Unity/D3D12 画面通过卡片裁切、文字、高清曲绘与最终 Game 视图检查。
本次宿主是 Windows，未在 Linux 桌面实际启动此包；Linux 图形、音频和输入仍待实机验收。
'''.encode('utf-8')
    files = {}
    for path in sorted(build.rglob('*')):
        if not path.is_file() or any('DoNotShip' in p or 'ButDontShip' in p for p in path.parts):
            continue
        name = path.relative_to(build).as_posix()
        files[name] = path
    extra = {'run.sh': launcher, 'README-Linux.txt': readme}
    records = {}
    for name, path in files.items():
        mode = 0o755 if path.suffix in ('.x86_64', '.so') or name == 'UnityCrashHandler64' else 0o644
        records[name] = {'sha256': digest(path), 'size': path.stat().st_size, 'mode': mode}
    for name, value in extra.items():
        records[name] = {'sha256': hashlib.sha256(value).hexdigest(), 'size': len(value), 'mode': 0o755 if name == 'run.sh' else 0o644}
    sources = {}
    for folder in ('Assets/Vision', 'Assets/Resources', 'ProjectSettings', 'Packages'):
        for path in sorted((PROJECT / folder).rglob('*')):
            if path.is_file() and path.suffix != '.meta':
                sources[path.relative_to(PROJECT).as_posix()] = digest(path)
    manifest = {'product': 'void/eternity', 'platform': 'Linux x86_64 Mono', 'unity': '6000.6.9f1',
                'linuxRuntimeExecuted': False, 'importedFilesVerified': len(imported),
                'files': records, 'sourceSha256': sources}
    extra['manifest.json'] = (json.dumps(manifest, ensure_ascii=False, indent=2) + '\n').encode('utf-8')
    delivery = PROJECT / 'Deliveries'
    delivery.mkdir(exist_ok=True)
    output = delivery / (args.name + '.tar.gz')
    if output.exists():
        raise ValueError(f'Refusing to overwrite an existing delivery: {output}')
    root = 'void-eternity'
    with output.open('wb') as raw, gzip.GzipFile(filename='', mode='wb', fileobj=raw, compresslevel=1, mtime=0) as compressed, tarfile.open(fileobj=compressed, mode='w|') as tar:
        directories = {root}
        for name in [*files, *extra]:
            directories.update(str(p).replace('\\', '/') for p in (Path(root) / name).parents if str(p) != '.')
        for directory in sorted(directories):
            info = tarfile.TarInfo(directory)
            info.type = tarfile.DIRTYPE
            info.mode = 0o755
            tar.addfile(info)
        for name in sorted(set(files) | set(extra)):
            info = tarfile.TarInfo(root + '/' + name)
            info.mode = records[name]['mode'] if name in records else 0o644
            if name in extra:
                value = extra[name]
                info.size = len(value)
                tar.addfile(info, io.BytesIO(value))
            else:
                info.size = files[name].stat().st_size
                with files[name].open('rb') as stream:
                    tar.addfile(info, stream)
    checked = set()
    with tarfile.open(output, 'r|gz') as tar:
        for info in tar:
            if not info.isfile():
                continue
            name = info.name.removeprefix(root + '/')
            stream = tar.extractfile(info)
            h = hashlib.sha256()
            for block in iter(lambda: stream.read(1024 * 1024), b''):
                h.update(block)
            if name in records:
                expected_record = records[name]
                if h.hexdigest() != expected_record['sha256'] or info.mode != expected_record['mode'] or info.size != expected_record['size']:
                    raise ValueError(f'Archive verification failed: {name}')
            elif name != 'manifest.json' or h.hexdigest() != hashlib.sha256(extra[name]).hexdigest():
                raise ValueError(f'Unexpected archive member: {name}')
            checked.add(name)
    if checked != set(files) | set(extra):
        raise ValueError('Archive file inventory differs from build')
    archive_hash = digest(output)
    output.with_suffix(output.suffix + '.sha256').write_text(f'{archive_hash}  {output.name}\n', encoding='ascii')
    proof = {'status': 'PASS', 'archive': str(output), 'sha256': archive_hash, 'bytes': output.stat().st_size,
             'archiveFilesVerified': len(checked), 'importedFilesVerified': len(imported), 'linuxRuntimeExecuted': False}
    (PROJECT / 'Validation/UnityRender/linux-package-result.json').write_text(json.dumps(proof, indent=2) + '\n', encoding='utf-8')
    print(json.dumps(proof, indent=2), flush=True)


if __name__ == '__main__':
    main()
