"""Compile production runtime/editor and check native option metadata/migration."""
import os
from pathlib import Path
import subprocess

root=Path(__file__).resolve().parents[1]
data=Path(os.environ.get('UNITY_EDITOR_DATA','D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data'))
mono=data/'MonoBleedingEdge/bin/mono.exe'
csc=data/'MonoBleedingEdge/lib/mono/4.5/csc.exe'
managed=data/'Managed/UnityEngine'
out=root/'Validation/Options'
out.mkdir(parents=True,exist_ok=True)
log=[]


def run(command,env=None):
    result=subprocess.run(list(map(str,command)),text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,env=env)
    print(result.stdout,end='')
    log.append(result.stdout)
    (out/'managed-result.txt').write_text(''.join(log),encoding='utf-8')
    if result.returncode:
        raise SystemExit(result.returncode)


base=[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+']
refs=['/r:'+str(p) for p in (data/'NetStandard/ref/2.1.0').glob('*.dll')]
refs+=['/r:'+str(p) for p in managed.glob('UnityEngine*.dll')]
refs+=['/r:'+str(root/'Library/ScriptAssemblies/Unity.InputSystem.dll')]
runtime=out/'Options.Runtime.dll'
run(base+refs+['/target:library','/out:'+str(runtime)]+list((root/'Assets/Vision/Runtime').rglob('*.cs')))
run(base+refs+['/r:'+str(data/'Managed/UnityEditor.dll'),'/r:'+str(runtime),'/target:library','/out:'+str(out/'Options.Editor.dll')]+list((root/'Assets/Vision/Editor').glob('*.cs')))
api=data/'MonoBleedingEdge/lib/mono/4.8-api'
refs=['/r:'+str(api/p) for p in ['mscorlib.dll','System.dll','System.Core.dll','System.Web.Extensions.dll','Facades/netstandard.dll']]
run(base+refs+['/r:'+str(runtime),'/r:'+str(managed/'UnityEngine.CoreModule.dll'),'/out:'+str(out/'OptionsTests.exe'),root/'Tools/OptionsTests.cs'])
env=os.environ.copy()
env['MONO_PATH']=os.pathsep.join(map(str,[out,managed,data/'Managed']))
run([mono,out/'OptionsTests.exe',root/'Assets/StreamingAssets/Vivid'],env)
