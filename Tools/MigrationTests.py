#!/usr/bin/env python3
"""Transfer regression: bytes, partial recovery, no overwrite and source retention."""
import contextlib,io,json,tempfile
from pathlib import Path
import migrate_shared as m

checks=0
def check(value,message):
    global checks
    checks+=1
    if not value:raise AssertionError(message)
def rejects(action,message):
    try:action()
    except (RuntimeError,OSError):check(True,message)
    else:raise AssertionError(message)
def fixture(root):
    source=root/'source'
    for rel,data in {
        'visionstarchasers/ProjectSettings/ProjectVersion.txt':b'm_EditorVersion: 6000.6.9f1\n',
        'visionstarchasers/Assets/Scene.unity':b'original scene bytes\x00',
        'visionstarchasers/Assets/Scene.unity.meta':b'fileFormatVersion: 2\nguid: unchanged\n',
        'visionstarchasers/Library/discard':b'host cache',
        'visionstarchasers/Temp/UnityLockfile':b'lock',
        'visionstarchasers/UserSettings/discard':b'user layout',
        'visionstarchasers/Builds/Phase02H2-Linux/player':b'keep existing player',
        'origin/vividstasis/data.win':b'original archive\x00\xff',
        'origin/vividstasis/Library/retain':b'not a Unity project cache',
        'validation/old.log':b'prior evidence',
    }.items():
        p=source/rel;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(data)
    return source

with tempfile.TemporaryDirectory(prefix='vision-transfer-tests-') as folder,contextlib.redirect_stdout(io.StringIO()):
    root=Path(folder);src=fixture(root);dst=root/'shared project'
    files=m.inventory(src);names=[f['path'] for f in files]
    check(not any('/Library/' in n for n in names if n.startswith('visionstarchasers/')),'Unity cache excluded')
    check('origin/vividstasis/Library/retain' in names,'Original reference directories are not pruned as Unity caches')
    receipt=m.copy_workspace(src,dst,files)
    for item in files:
        rel=item['path'];check((src/rel).read_bytes()==(dst/rel).read_bytes(),'Every included source byte is retained')
        check(m.sha(dst/rel)==receipt['files'][rel]['sha256'],'Each transferred file has a matching manifest hash')
    check((src/'visionstarchasers/Library/discard').is_file(),'Source and cache remain intact')
    check(not (dst/'visionstarchasers/Library').exists(),'Destination starts without a Linux-only cache')
    check((dst/'MIGRATION-RECEIPT.json').is_file(),'Verified completion receipt is available')
    rejects(lambda:m.copy_workspace(src,dst),'An existing destination cannot be overwritten')
    rejects(lambda:m.copy_workspace(src,src/'nested'),'Destination cannot recursively include source')
    stage=root/'resumed.migrating';stage.mkdir();m.write_json(stage/'MIGRATION-IN-PROGRESS.json',{'format':1,'source':str(src),'files':{}})
    (stage/'migration-killed.tmp').write_bytes(b'incomplete write')
    m.copy_workspace(src,root/'resumed')
    check((root/'resumed/origin/vividstasis/data.win').read_bytes()==b'original archive\x00\xff','Interrupted copy resumes into a verified result')
    check(not (root/'resumed/migration-killed.tmp').exists(),'Incomplete transfer temporary file is cleared only in owned staging')
    empty=root/'existing-empty';empty.mkdir();moving=root/'moving';moving.mkdir()
    rejects(lambda:m.rename_no_replace(moving,empty),'Atomic commit cannot overwrite a concurrently created empty directory')
    check(moving.exists() and empty.exists(),'Failed no-overwrite rename retains both directories')
    conflict=src/'visionstarchasers/Assets/SCENE.unity';conflict.write_bytes(b'conflict')
    rejects(lambda:m.inventory(src),'Case collision rejected before transfer');conflict.unlink()
    bad=src/'visionstarchasers/Assets/CON.txt';bad.write_bytes(b'bad')
    rejects(lambda:m.inventory(src),'Windows reserved filename rejected');bad.unlink()
    stale=m.inventory(src);(src/'visionstarchasers/Assets/Scene.unity').write_bytes(b'edited')
    rejects(lambda:m.copy_workspace(src,root/'changed',stale),'Workspace changes prevent a misleading successful commit')
    check(not (root/'changed').exists(),'Unstable source never becomes the final shared workspace')
    m.copy_workspace(src,root/'changed')
    check((root/'changed/visionstarchasers/Assets/Scene.unity').read_bytes()==b'edited','Resuming rechecks the current source after a previous source-change interruption')
print(f'PASS: {checks} migration integrity, resume, source retention and no-overwrite checks.')
