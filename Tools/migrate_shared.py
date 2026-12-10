#!/usr/bin/env python3
"""Copy this workspace to a Windows/Linux shared disk, verify it, retain source.

Run in a normal Linux desktop terminal. No root privileges or fstab edits needed.
The default UUID is the observed Projects NTFS volume on this computer.
"""
import argparse,ctypes,hashlib,json,os,shutil,subprocess,sys,tempfile,time
from pathlib import Path

DEFAULT_UUID='6C3A5B063A5ACD28'
SOURCE=Path(__file__).resolve().parents[2]
PROJECT_CACHE={'Library','Temp','Logs','obj','UserSettings','.vs'}
RESERVED={'CON','PRN','AUX','NUL','CONIN$','CONOUT$'}|{f'{p}{i}' for p in ('COM','LPT') for i in range(1,10)}

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        while chunk:=f.read(1024*1024):h.update(chunk)
    return h.hexdigest()

def inventory(source):
    if not (source/'visionstarchasers/ProjectSettings/ProjectVersion.txt').is_file():
        raise RuntimeError('Source is not the vivid/stasis workspace.')
    result=[];names={}
    for top in ('origin','visionstarchasers','validation'):
        if not (source/top).exists():continue
        for folder,dirs,files in os.walk(source/top):
            base=Path(folder);rel=base.relative_to(source)
            if rel.parts==('visionstarchasers',):dirs[:]=[d for d in dirs if d not in PROJECT_CACHE]
            if rel.parts==('visionstarchasers','Tools'):dirs[:]=[d for d in dirs if d!='__pycache__']
            dirs.sort();files.sort()
            for name in dirs+files:
                p=base/name;r=p.relative_to(source)
                if rel.parts==('visionstarchasers',) and p.suffix in ('.csproj','.sln','.slnx'):continue
                if p.is_symlink():raise RuntimeError(f'Source symlink requires review: {r}')
                if any(c in name for c in '<>:"|?*') or name.endswith((' ','.')) or name.split('.')[0].upper() in RESERVED:
                    raise RuntimeError(f'Name is incompatible with Windows: {r}')
                key=r.as_posix().casefold()
                if key in names:raise RuntimeError(f'Windows case collision: {names[key]} and {r}')
                names[key]=r
                if p.is_file():
                    s=p.stat();result.append({'path':r.as_posix(),'bytes':s.st_size,'mtimeNs':s.st_mtime_ns})
    for name in ('AGENTS.md','README.md'):
        p=source/name
        if p.is_file():
            s=p.stat();result.append({'path':name,'bytes':s.st_size,'mtimeNs':s.st_mtime_ns})
    return sorted(result,key=lambda i:i['path'])

def mounted_volume(uuid):
    r=subprocess.run(['findmnt','--json','--source','UUID='+uuid,'--output','TARGET,FSTYPE,OPTIONS'],capture_output=True,text=True)
    if r.returncode:return None
    rows=json.loads(r.stdout).get('filesystems',[])
    return Path(rows[0]['target']) if rows else None

def destination_path(uuid,explicit):
    if explicit:return Path(explicit).expanduser().resolve()
    mount=mounted_volume(uuid)
    if mount is None:
        print('Mounting the Projects/shared volume through the desktop disk service...',flush=True)
        subprocess.run(['udisksctl','mount','-b','/dev/disk/by-uuid/'+uuid],check=True)
        mount=mounted_volume(uuid)
    if mount is None:raise RuntimeError('The shared disk is still not mounted. Open it in Files and retry.')
    return mount/'vividstasis'

def require_shared_disk(destination):
    parent=destination.parent
    while not parent.exists():parent=parent.parent
    r=subprocess.run(['findmnt','--json','--target',str(parent),'--output','TARGET,FSTYPE,OPTIONS'],capture_output=True,text=True,check=True)
    fs=json.loads(r.stdout)['filesystems'][0]
    if fs['fstype'] not in ('ntfs','ntfs3','fuseblk','exfat'):
        raise RuntimeError(f"Destination is on {fs['fstype']}, rather than a Windows/Linux shared NTFS or exFAT disk.")
    if 'ro' in fs['options'].split(','):raise RuntimeError('The shared disk is mounted read-only. Open it read-write in the desktop first.')

def check_editor_closed(source):
    project=(source/'visionstarchasers').resolve()
    for p in Path('/proc').glob('[0-9]*/cmdline'):
        try:args=[b.decode(errors='replace') for b in p.read_bytes().split(b'\0') if b]
        except (OSError,PermissionError):continue
        if not args or Path(args[0]).name not in ('Unity','Unity.exe'):continue
        for i,arg in enumerate(args[:-1]):
            if arg.lower()=='-projectpath' and Path(args[i+1]).resolve()==project:
                raise RuntimeError('Close the Unity Editor using this project before migration.')

def write_json(path,data):
    temporary=path.with_name(path.name+'.tmp')
    temporary.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
    os.replace(temporary,path)

def copy_verified(source,destination,progress=lambda n:None):
    before=source.stat();h=hashlib.sha256();destination.parent.mkdir(parents=True,exist_ok=True)
    fd,temporary=tempfile.mkstemp(prefix='migration-',suffix='.tmp',dir=destination.parent)
    temporary=Path(temporary)
    try:
        with os.fdopen(fd,'wb') as dst,source.open('rb') as src:
            while chunk:=src.read(1024*1024):dst.write(chunk);h.update(chunk);progress(len(chunk))
        after=source.stat()
        if (before.st_size,before.st_mtime_ns)!=(after.st_size,after.st_mtime_ns):
            raise RuntimeError(f'Source changed during copying: {source}')
        digest=h.hexdigest()
        if sha(temporary)!=digest:raise RuntimeError(f'Transfer hash mismatch: {source}')
        try:os.utime(temporary,ns=(after.st_atime_ns,after.st_mtime_ns))
        except OSError:pass
        os.replace(temporary,destination);return digest
    finally:
        if temporary.exists():temporary.unlink()

def rename_no_replace(source,destination):
    # Linux renameat2 makes publication atomic and refuses even an empty target
    # directory created by another process after the initial existence check.
    libc=ctypes.CDLL(None,use_errno=True)
    rename=getattr(libc,'renameat2',None)
    if rename is None:raise RuntimeError('Atomic no-overwrite directory rename is unavailable; verified staging copy retained.')
    rename.argtypes=[ctypes.c_int,ctypes.c_char_p,ctypes.c_int,ctypes.c_char_p,ctypes.c_uint]
    rename.restype=ctypes.c_int
    if rename(-100,os.fsencode(source),-100,os.fsencode(destination),1):
        error=ctypes.get_errno();raise OSError(error,os.strerror(error),str(destination))

def copy_workspace(source,destination,files=None):
    source=source.resolve();destination=destination.resolve()
    if destination==source or source in destination.parents or destination in source.parents:
        raise RuntimeError('Source and destination must be separate workspace directories.')
    if destination.exists():raise RuntimeError(f'Destination already exists; no files were overwritten: {destination}')
    files=inventory(source) if files is None else files
    stage=destination.with_name(destination.name+'.migrating');marker=stage/'MIGRATION-IN-PROGRESS.json'
    if stage.exists():
        if not marker.is_file():raise RuntimeError(f'Unrecognized staging directory; left unchanged: {stage}')
        state=json.loads(marker.read_text(encoding='utf-8'))
        if state.get('source')!=str(source) or state.get('format')!=1:raise RuntimeError('Staging directory belongs to another migration.')
    else:
        stage.mkdir(parents=True);state={'format':1,'source':str(source),'files':{}};write_json(marker,state)
    expected={f['path'] for f in files}|{'MIGRATION-IN-PROGRESS.json','MIGRATION-IN-PROGRESS.json.tmp','MIGRATION-RECEIPT.json','OPEN-PROJECT.txt'}
    for p in stage.rglob('*'):
        if p.is_symlink():raise RuntimeError('Unexpected symlink in the staging copy; left unchanged.')
        if p.is_file() and p.relative_to(stage).as_posix() not in expected:
            if p.name.startswith('migration-') and p.suffix=='.tmp':
                p.unlink();continue  # Unfinished temporary file from this verified staging copy.
            raise RuntimeError(f'Unexpected or obsolete staging file: {p}. Choose another destination to retain both copies.')
    total=sum(f['bytes'] for f in files);completed=0;last_report=0;last_checkpoint=time.monotonic()
    def progress(n):
        nonlocal completed,last_report
        completed+=n
        if time.monotonic()-last_report>=3:
            print(f'Copied/verified {completed/1024**3:.2f} / {total/1024**3:.2f} GiB',flush=True);last_report=time.monotonic()
    for item in files:
        rel=item['path'];src=source/rel;dst=stage/rel;old=state['files'].get(rel)
        if old and dst.is_file() and sha(src)==old['sha256']==sha(dst):
            state['files'][rel]={'sha256':old['sha256'],'bytes':item['bytes']};progress(item['bytes']);continue
        digest=copy_verified(src,dst,progress)
        state['files'][rel]={'sha256':digest,'bytes':item['bytes']}
        if time.monotonic()-last_checkpoint>=2:
            write_json(marker,state);last_checkpoint=time.monotonic()
    if files!=inventory(source):raise RuntimeError('Workspace changed during migration; keep the editor closed and rerun to verify/resume.')
    state['files']={f['path']:state['files'][f['path']] for f in files}
    state.update(destination=str(destination),status='copied and SHA-256 verified; source retained',
        unityCache='excluded; rebuilt by Unity on each operating system',bytes=total,fileCount=len(files))
    write_json(stage/'MIGRATION-RECEIPT.json',state)
    (stage/'OPEN-PROJECT.txt').write_text('Open visionstarchasers in Unity Hub on either operating system.\n'
        'Unity version: 6000.6.9f1. Generated Library/Temp caches were excluded.\n'
        'Original reference: origin/vividstasis. Previous workspace remains as a backup.\n'
        'Linux build: bash visionstarchasers/Tools/build_linux.sh\n'
        'Windows build: powershell -ExecutionPolicy Bypass -File visionstarchasers\\Tools\\build_windows.ps1\n')
    write_json(marker,state);rename_no_replace(stage,destination)
    (destination/marker.name).unlink()
    return state

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--disk-uuid',default=DEFAULT_UUID)
    parser.add_argument('--destination',type=Path,help='Optional target workspace on an already mounted shared disk')
    parser.add_argument('--plan',action='store_true',help='Check the source and show size without mounting or copying')
    args=parser.parse_args();check_editor_closed(SOURCE);files=inventory(SOURCE)
    print(f'Source: {SOURCE}\nFiles: {len(files)}; size: {sum(f["bytes"] for f in files)/1024**3:.2f} GiB; old directory will be retained.',flush=True)
    if args.plan:
        print('Destination:',args.destination or f'Projects/shared volume UUID={args.disk_uuid} / vividstasis');return
    destination=destination_path(args.disk_uuid,args.destination);require_shared_disk(destination)
    parent=destination.parent
    while not parent.exists():parent=parent.parent
    reserve=max(256*1024**2,max(f['bytes'] for f in files))
    stage=destination.with_name(destination.name+'.migrating')
    remaining=sum(f['bytes'] for f in files if not (stage/f['path']).is_file())
    if shutil.disk_usage(parent).free<remaining+reserve:raise RuntimeError('Not enough free space on the shared disk.')
    receipt=copy_workspace(SOURCE,destination,files)
    print(f'Completed: {receipt["fileCount"]} files verified.\nNew workspace: {destination}\nUnity project: {destination/"visionstarchasers"}\n'
        'Open this new workspace in ChatGPT/Codex to continue there. The old workspace is retained.',flush=True)

if __name__=='__main__':
    try:main()
    except (OSError,ValueError,RuntimeError,subprocess.CalledProcessError) as e:
        print(f'Migration stopped: {e}\nSource workspace was retained. Run from the normal desktop terminal; an interrupted copy can be resumed with the same command.',file=sys.stderr)
        raise SystemExit(1)
