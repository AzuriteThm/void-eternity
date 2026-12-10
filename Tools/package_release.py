"""Package and verify already-built Windows/Linux players; never overwrite releases."""
import gzip,hashlib,io,json,tarfile,zipfile,struct
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
VERSION='0.1.0-alpha.1'
OUT=ROOT/'Deliveries'/VERSION

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''):h.update(b)
    return h.hexdigest()

def main():
    OUT.mkdir(parents=True,exist_ok=True)
    expected={p.relative_to(ROOT/'Assets/StreamingAssets').as_posix():sha(p)
              for p in (ROOT/'Assets/StreamingAssets').rglob('*') if p.is_file() and p.suffix!='.meta'}
    sums=[]
    for platform in ('Windows','Linux'):
        build=ROOT/'Builds'/('Phase02J-'+platform)
        exe=build/('void-eternity.exe' if platform=='Windows' else 'void-eternity.x86_64')
        head=exe.open('rb').read(64)
        if platform=='Windows':assert head[:2]==b'MZ','Invalid Windows executable'
        else:assert head[:6]==b'\x7fELF\x02\x01' and struct.unpack_from('<H',head,18)[0]==62,'Invalid Linux executable'
        assert (build/('UnityPlayer.dll' if platform=='Windows' else 'UnityPlayer.so')).is_file()
        assert '0.1.0-alpha.1' in (build/'README.txt').read_text()
        for name,value in expected.items():
            target=build/'void-eternity_Data/StreamingAssets'/name
            assert target.is_file() and sha(target)==value,'Stale/missing content: '+platform+'/'+name
        files={p.relative_to(build).as_posix():p for p in build.rglob('*') if p.is_file() and
               not any('DoNotShip' in x or 'ButDontShip' in x for x in p.parts)}
        for name in ('LICENSE','THIRD_PARTY_NOTICES.md'):files[name]=ROOT/name
        extras={'README-RELEASE.txt':('void/eternity '+VERSION+' / '+platform+' x86_64\n\n'+
            ('Unzip the whole folder and run void-eternity.exe.\n' if platform=='Windows' else 'Extract the entire tar.gz, then run ./run.sh.\n')+
            'Keep _Data and all runtime libraries beside the executable. No Unity Editor is required.\n'+
            'W: packs (Boundary Shatter is separate); E: favorite; S: sort/hold filter; D: reverse.\n'+
            'Tab/Shift+Tab: song info pages; Shift alone: collaboration website.\n'+
            'Enter: confirm/play; E/F/J/I: lanes; Escape: pause; F11: fullscreen.\n'+
            'Results: Shift judgement details; Tab statistics; Enter/Escape back; R retry.\n'+
            'Alpha limitations: partial gimmicks; no full story/progression/network or spending.\n'+
            'IC adaptations: Copyright (c) 2026 Frollsy, MIT. https://github.com/Frollsy/infinity-creating\n'+
            'Original game content is not covered by the VE MIT license. See THIRD_PARTY_NOTICES.md.\n'+
            'Linux was cross-built on Windows; a Linux desktop runtime test is still required.\n').encode()}
        if platform=='Linux':extras['run.sh']=b'#!/usr/bin/env bash\nset -euo pipefail\ncd -- "$(dirname -- "${BASH_SOURCE[0]}")"\nexec ./void-eternity.x86_64 "$@"\n'
        records={name:sha(path) for name,path in files.items()}
        records.update({name:hashlib.sha256(data).hexdigest() for name,data in extras.items()})
        extras['manifest.json']=(json.dumps({'version':VERSION,'platform':platform,'importedFilesVerified':len(expected),'files':records},indent=2)+'\n').encode()
        output=OUT/('void-eternity-'+VERSION+'-'+platform.lower()+'-x86_64'+('.zip' if platform=='Windows' else '.tar.gz'))
        if output.exists():raise FileExistsError(output)
        print('Packaging '+platform+'; content verified: '+str(len(expected)),flush=True)
        if platform=='Windows':
            with zipfile.ZipFile(output,'w',zipfile.ZIP_DEFLATED,compresslevel=1) as z:
                for name,path in sorted(files.items()):z.write(path,'void-eternity/'+name)
                for name,data in extras.items():z.writestr('void-eternity/'+name,data)
            with zipfile.ZipFile(output) as z:
                assert z.testzip() is None
                for name,value in records.items():
                    with z.open('void-eternity/'+name) as f:assert hashlib.file_digest(f,'sha256').hexdigest()==value,name
        else:
            with output.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',compresslevel=1,mtime=0) as gz,tarfile.open(fileobj=gz,mode='w|') as t:
                for name in sorted(set(files)|set(extras)):
                    info=tarfile.TarInfo('void-eternity/'+name)
                    info.mode=0o755 if name=='run.sh' or name.endswith(('.so','.x86_64')) or name=='UnityCrashHandler64' else 0o644
                    if name in extras:
                        data=extras[name];info.size=len(data);t.addfile(info,io.BytesIO(data))
                    else:
                        info.size=files[name].stat().st_size
                        with files[name].open('rb') as f:t.addfile(info,f)
            with tarfile.open(output,'r|gz') as t:
                for member in t:
                    name=member.name.removeprefix('void-eternity/')
                    if name in records:assert hashlib.file_digest(t.extractfile(member),'sha256').hexdigest()==records[name],name
                    if name=='run.sh' or name.endswith('.x86_64'):assert member.mode==0o755
        sums.append(sha(output)+'  '+output.name)
        print('VERIFIED '+output.name+' '+str(output.stat().st_size)+' bytes',flush=True)
    (OUT/'SHA256SUMS.txt').write_text('\n'.join(sums)+'\n')
    print('Both release archives and SHA256SUMS.txt ready.',flush=True)

if __name__=='__main__':main()
