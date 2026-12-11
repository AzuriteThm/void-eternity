"""Compile production runtime and test Soundscan using the real imported catalog."""
import os
from pathlib import Path
import subprocess
root=Path(__file__).resolve().parents[1]
editor=Path(os.environ.get('UNITY_EDITOR_DATA','D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data'))
mono=editor/'MonoBleedingEdge/bin/mono.exe';csc=editor/'MonoBleedingEdge/lib/mono/4.5/csc.exe';api=editor/'MonoBleedingEdge/lib/mono/4.8-api'
out=root/'Validation/Soundscan';out.mkdir(parents=True,exist_ok=True);managed=editor/'Managed/UnityEngine'
base=[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+'];log=[]
def run(command,env=None):
    r=subprocess.run(list(map(str,command)),text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,env=env)
    print(r.stdout,end='');log.append(r.stdout);(out/'managed-result.txt').write_text(''.join(log),encoding='utf-8')
    if r.returncode:raise SystemExit(r.returncode)
refs=['/r:'+str(p) for p in (editor/'NetStandard/ref/2.1.0').glob('*.dll')]+['/r:'+str(p) for p in managed.glob('UnityEngine*.dll')]+['/r:'+str(root/'Library/ScriptAssemblies/Unity.InputSystem.dll')]
runtime=out/'Vision.SoundscanCheck.dll'
run(base+refs+['/target:library','/out:'+str(runtime)]+list((root/'Assets/Vision/Runtime').rglob('*.cs')))
refs=['/r:'+str(api/p) for p in ['mscorlib.dll','System.dll','System.Core.dll','System.Web.Extensions.dll','Facades/netstandard.dll']]
run(base+refs+['/r:'+str(runtime),'/r:'+str(managed/'UnityEngine.CoreModule.dll'),'/out:'+str(out/'SoundscanTests.exe'),root/'Tools/SoundscanTests.cs'])
env=os.environ.copy();env['MONO_PATH']=os.pathsep.join(map(str,[out,managed,editor/'Managed']))
run([mono,out/'SoundscanTests.exe',root/'Assets/StreamingAssets/Vivid'],env=env)
