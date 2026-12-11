"""Package and verify already-built Windows/Linux players; never overwrite releases."""
import argparse,gzip,hashlib,io,json,re,tarfile,zipfile,struct,subprocess
from pathlib import Path

ROOT=Path(__file__).resolve().parents[1]
VERSION='0.1.0-alpha.3'
OUT=ROOT/'Deliveries'/VERSION

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for b in iter(lambda:f.read(1024*1024),b''):h.update(b)
    return h.hexdigest()

def main():
    global VERSION,OUT
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--version',default=VERSION)
    parser.add_argument('--build-prefix')
    parser.add_argument('--platform',choices=['both','Windows','Linux'],default='both')
    args=parser.parse_args();VERSION=args.version
    if not re.fullmatch(r'[0-9]+\.[0-9]+\.[0-9]+(?:-[A-Za-z0-9.]+)?',VERSION):raise ValueError('Invalid release version')
    prefix=args.build_prefix or 'Release-'+VERSION
    if not re.fullmatch(r'[A-Za-z0-9.-]+',prefix):raise ValueError('Invalid build prefix')
    OUT=ROOT/'Deliveries'/VERSION
    commit=subprocess.check_output(['git','rev-parse','HEAD'],cwd=ROOT,text=True).strip()
    OUT.mkdir(parents=True,exist_ok=True)
    expected={p.relative_to(ROOT/'Assets/StreamingAssets').as_posix():sha(p)
              for p in (ROOT/'Assets/StreamingAssets').rglob('*') if p.is_file() and p.suffix!='.meta'}
    sums=[]
    for platform in (('Windows','Linux') if args.platform=='both' else (args.platform,)):
        build=ROOT/'Builds'/(prefix+'-'+platform)
        exe=build/('void-eternity.exe' if platform=='Windows' else 'void-eternity.x86_64')
        head=exe.open('rb').read(64)
        if platform=='Windows':assert head[:2]==b'MZ','Invalid Windows executable'
        else:assert head[:6]==b'\x7fELF\x02\x01' and struct.unpack_from('<H',head,18)[0]==62,'Invalid Linux executable'
        assert (build/('UnityPlayer.dll' if platform=='Windows' else 'UnityPlayer.so')).is_file()
        assert VERSION in (build/'README.txt').read_text()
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
            'Startup: one Enter skips to Title after real resource loading; pack page fades with its background.\n'+
            'Shop purchases, native pack cards and original animated selection jackets are included.\n'+
            'Soundscan maps, routes, gates, tickets, medals and Arcade persist their independent unlocks.\n'+
            'Soundscan: Up/Down difficulty, Left/Right route, Enter confirm, Shift reroll/bypass; Arcade H heals.\n'+
            'Long selected Shatter titles scroll; Soundscan has both original moving background layers.\n'+
            'Alpha limitations: partial gimmicks; full story/progression, network and character equip remain incomplete.\n'+
            'IC adaptations: Bingshuang412, MIT. Upstream: https://github.com/Frollsy/infinity-creating\n'+
            'Original copyright text is retained verbatim in StreamingAssets/Notices/InfinityCreating-LICENSE.txt.\n'+
            'Original game content is not covered by the VE MIT license. See THIRD_PARTY_NOTICES.md.\n'+
            'Linux was cross-built on Windows; a Linux desktop runtime test is still required.\n').encode()}
        notes=ROOT/'Docs'/('RELEASE_'+VERSION+'.md')
        extras['RELEASE_NOTES.md']=notes.read_bytes()
        if platform=='Linux':extras['run.sh']=b'#!/usr/bin/env bash\nset -euo pipefail\ncd -- "$(dirname -- "${BASH_SOURCE[0]}")"\nexec ./void-eternity.x86_64 "$@"\n'
        records={}
        def manifest():
            return (json.dumps({'version':VERSION,'platform':platform,'sourceCommit':commit,'nativePlayerRun':False,
                'importedFilesVerified':len(expected),'files':records},indent=2)+'\n').encode()
        def transfer(source,destination):
            # Derive the manifest from the exact buffers sent to the archiver,
            # rather than from a separate earlier filesystem read.
            h=hashlib.sha256()
            while block:=source.read(1024*1024):
                destination.write(block);h.update(block)
            return h.hexdigest()
        class DigestReader:
            def __init__(self,source):self.source=source;self.h=hashlib.sha256()
            def read(self,size=-1):
                block=self.source.read(size);self.h.update(block);return block
        output=OUT/('void-eternity-'+VERSION+'-'+platform.lower()+'-x86_64'+('.zip' if platform=='Windows' else '.tar.gz'))
        if output.exists():raise FileExistsError(output)
        final_output=output;output=output.with_name(output.name+'.partial')
        if output.exists():raise FileExistsError(output)
        print('Packaging '+platform+'; content verified: '+str(len(expected)),flush=True)
        if platform=='Windows':
            with zipfile.ZipFile(output,'w',zipfile.ZIP_DEFLATED,compresslevel=1) as z:
                for name,path in sorted(files.items()):
                    with path.open('rb') as source,z.open('void-eternity/'+name,'w',force_zip64=True) as destination:
                        records[name]=transfer(source,destination)
                    assert records[name]==sha(path),'File changed during packaging: '+name
                for name,data in extras.items():
                    z.writestr('void-eternity/'+name,data);records[name]=hashlib.sha256(data).hexdigest()
                z.writestr('void-eternity/manifest.json',manifest())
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
                        data=extras[name];info.size=len(data);t.addfile(info,io.BytesIO(data));records[name]=hashlib.sha256(data).hexdigest()
                    else:
                        info.size=files[name].stat().st_size
                        with files[name].open('rb') as f:
                            reader=DigestReader(f);t.addfile(info,reader);records[name]=reader.h.hexdigest()
                        assert records[name]==sha(files[name]),'File changed during packaging: '+name
                data=manifest();info=tarfile.TarInfo('void-eternity/manifest.json');info.size=len(data);info.mode=0o644;t.addfile(info,io.BytesIO(data))
            with tarfile.open(output,'r|gz') as t:
                for member in t:
                    name=member.name.removeprefix('void-eternity/')
                    if name in records:assert hashlib.file_digest(t.extractfile(member),'sha256').hexdigest()==records[name],name
                    if name=='run.sh' or name.endswith('.x86_64'):assert member.mode==0o755
        output.rename(final_output);output=final_output
        sums.append(sha(output)+'  '+output.name)
        print('VERIFIED '+output.name+' '+str(output.stat().st_size)+' bytes',flush=True)
    archives=sorted(OUT.glob('void-eternity-'+VERSION+'-*.zip'))+sorted(OUT.glob('void-eternity-'+VERSION+'-*.tar.gz'))
    (OUT/'SHA256SUMS.txt').write_text('\n'.join(sha(p)+'  '+p.name for p in archives)+'\n')
    (OUT/'RELEASE_NOTES.md').write_bytes((ROOT/'Docs'/('RELEASE_'+VERSION+'.md')).read_bytes())
    print('Both release archives and SHA256SUMS.txt ready.',flush=True)

if __name__=='__main__':main()
