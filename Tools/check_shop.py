"""Compile the current runtime and run Shop business-rule tests on real products."""
import os
from pathlib import Path
import subprocess

root=Path(__file__).resolve().parents[1]
editor=Path(os.environ.get('UNITY_EDITOR_DATA','D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data'))
mono=editor/'MonoBleedingEdge/bin/mono.exe';csc=editor/'MonoBleedingEdge/lib/mono/4.5/csc.exe'
api=editor/'MonoBleedingEdge/lib/mono/4.8-api'
out=root/'Validation/Shop';out.mkdir(parents=True,exist_ok=True)
managed=editor/'Managed/UnityEngine'
base=[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+']
refs=['/r:'+str(p) for p in (editor/'NetStandard/ref/2.1.0').glob('*.dll')]
refs+=['/r:'+str(p) for p in managed.glob('UnityEngine*.dll')]
refs+=['/r:'+str(root/'Library/ScriptAssemblies/Unity.InputSystem.dll')]
log=[]
def run(command,env=None):
    result=subprocess.run([str(p) for p in command],text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,env=env)
    print(result.stdout,end='');log.append(result.stdout)
    (out/'managed-result.txt').write_text(''.join(log),encoding='utf-8')
    if result.returncode:raise SystemExit(result.returncode)
runtime=out/'Vision.ShopCheck.dll'
run(base+refs+['/target:library','/out:'+str(runtime)]+list((root/'Assets/Vision/Runtime').rglob('*.cs')))
refs=['/r:'+str(api/p) for p in ['mscorlib.dll','System.dll','System.Core.dll','System.Web.Extensions.dll','Facades/netstandard.dll']]
run(base+refs+['/r:'+str(runtime),'/r:'+str(managed/'UnityEngine.CoreModule.dll'),'/out:'+str(out/'ShopTests.exe'),root/'Tools/ShopTests.cs'])
env=os.environ.copy();env['MONO_PATH']=os.pathsep.join(map(str,[out,managed,editor/'Managed']))
run([mono,out/'ShopTests.exe',root/'Assets/StreamingAssets/Vivid'],env=env)
