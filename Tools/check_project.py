#!/usr/bin/env python3
"""Compile against installed Unity assemblies and run real-chart core regressions.
This does not replace a licensed Unity Editor import, Play test, or player build.
"""
import argparse
from pathlib import Path
import subprocess
import os

project=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('--editor',type=Path,default=Path('D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor' if os.name=='nt' else '/home/azurite-theorem/Unity/Hub/Editor/6000.6.9f1/Editor'))
parser.add_argument('--skip-core',action='store_true',help='Continue after a recorded successful all-chart core run')
parser.add_argument('--skip-gameplay',action='store_true',help='Resume after successful unchanged gameplay/transition/clear regressions recorded in checks.log')
args=parser.parse_args()
data=args.editor/'Data';mono=data/('MonoBleedingEdge/bin/mono.exe' if os.name=='nt' else 'MonoBleedingEdge/bin/mono')
csc=data/'MonoBleedingEdge/lib/mono/4.5/csc.exe'
api=data/'MonoBleedingEdge/lib/mono/4.8-api'
out=project/'Validation';out.mkdir(exist_ok=True)

def run(command,env=None):
    result=subprocess.run([str(c) for c in command],text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,env=env)
    print(result.stdout,end='')
    with (out/'checks.log').open('a') as f:f.write(result.stdout)
    if result.returncode: raise SystemExit('Validation failed; see Validation/checks.log')

(out/'checks.log').open('a' if args.skip_core else 'w').write('Source compilation against Unity 6000.6.9f1 assemblies; no Editor/Player execution.\n')
run([__import__('sys').executable,project/'Tools/ImporterTests.py'])
base=[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+',
      '/r:'+str(api/'mscorlib.dll'),'/r:'+str(api/'System.dll'),'/r:'+str(api/'System.Core.dll'),
      '/r:'+str(api/'Facades/netstandard.dll')]
core=project/'Assets/Vision/Runtime/RhythmCore.cs'
if not args.skip_core:
    run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'CoreTests.exe'),core,project/'Tools/CoreTests.cs'])
    run([mono,out/'CoreTests.exe',project/'Assets/StreamingAssets/Vivid/Charts'])
if not args.skip_gameplay:
    run(base+['/out:'+str(out/'FeedbackTests.exe'),core,
        project/'Assets/Vision/Runtime/DefaultBindings.cs',project/'Assets/Vision/Runtime/OriginalHitEffects.cs',
        project/'Tools/FeedbackTests.cs'])
    run([mono,out/'FeedbackTests.exe'])
    run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'GameplayUiTests.exe'),core,
        project/'Assets/Vision/Runtime/GameplayLayout.cs',project/'Assets/Vision/Runtime/IcNoteMotion.cs',project/'Assets/Vision/Runtime/OriginalHitEffects.cs',
        project/'Tools/GameplayUiTests.cs'])
    run([mono,out/'GameplayUiTests.exe',project/'Assets/StreamingAssets/Vivid'])
    run(base+['/out:'+str(out/'HudAnimationTests.exe'),core,
        project/'Assets/Vision/Runtime/HudAnimationState.cs',project/'Tools/HudAnimationTests.cs'])
    run([mono,out/'HudAnimationTests.exe'])
    run(base+['/out:'+str(out/'HoldAndLaneFeedbackTests.exe'),core,
        project/'Assets/Vision/Runtime/GameplayLayout.cs',project/'Assets/Vision/Runtime/IcNoteMotion.cs',project/'Assets/Vision/Runtime/OriginalLaneFeedback.cs',
        project/'Tools/HoldAndLaneFeedbackTests.cs'])
    run([mono,out/'HoldAndLaneFeedbackTests.exe'])
    run(base+['/out:'+str(out/'LoadingTests.exe'),project/'Assets/Vision/Runtime/GuardedEnumerator.cs',project/'Tools/LoadingTests.cs'])
    run([mono,out/'LoadingTests.exe'])
    run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'SongTransitionTests.exe'),core,
        project/'Assets/Vision/Runtime/SongTransition.cs',project/'Tools/SongTransitionTests.cs'])
    run([mono,out/'SongTransitionTests.exe',project/'Assets/StreamingAssets/Vivid/Charts'])
    run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'ClearEffectTests.exe'),core,
        project/'Assets/Vision/Runtime/SongTransition.cs',project/'Assets/Vision/Runtime/OriginalClearEffect.cs',project/'Tools/ClearEffectTests.cs'])
    run([mono,out/'ClearEffectTests.exe',project/'Assets/StreamingAssets/Vivid/Charts'])
run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'SongMenuTests.exe'),
    project/'Assets/Vision/Runtime/SongTransition.cs',project/'Assets/Vision/Runtime/SongMenuLogic.cs',
    project/'Assets/Vision/Runtime/ScoreGrade.cs',project/'Assets/Vision/Runtime/SongMenuSelection.cs',project/'Assets/Vision/Runtime/SongMenuChrome.cs',project/'Tools/SongMenuTests.cs'])
run([mono,out/'SongMenuTests.exe',project/'Assets/StreamingAssets/Vivid'])
run([__import__('sys').executable,project/'Tools/check_menu_chrome.py','--editor',args.editor])
run([__import__('sys').executable,project/'Tools/check_menu_selector.py'])
run(base+['/r:'+str(api/'System.Web.Extensions.dll'),'/out:'+str(out/'BackgroundTests.exe'),
    project/'Assets/Vision/Runtime/OriginalBackground.cs',project/'Tools/BackgroundTests.cs'])
run([mono,out/'BackgroundTests.exe',project/'Docs/Research/native_background.json'])
run(base+['/r:'+str(data/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),
    '/out:'+str(out/'ViewportTests.exe'),project/'Assets/Vision/Runtime/GuiViewport.cs',project/'Tools/ViewportTests.cs'])
viewport_env=os.environ.copy();viewport_env['MONO_PATH']=str(data/'Managed/UnityEngine')
run([mono,out/'ViewportTests.exe'],env=viewport_env)
run(base+['/r:'+str(api/'System.Web.Extensions.dll'),
    '/r:'+str(data/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),
    '/r:'+str(data/'Managed/UnityEngine/UnityEngine.JSONSerializeModule.dll'),
    '/out:'+str(out/'DisplaySettingsTests.exe'),core,
    project/'Assets/Vision/Runtime/GameplayLayout.cs',project/'Assets/Vision/Runtime/IcNoteMotion.cs',project/'Assets/Vision/Runtime/GameplayDisplaySettings.cs',
    project/'Assets/Vision/Runtime/OriginalLaneFeedback.cs',project/'Assets/Vision/Runtime/DefaultBindings.cs',
    project/'Assets/Vision/Runtime/ContentData.cs',project/'Tools/DisplaySettingsTests.cs'])
run([mono,out/'DisplaySettingsTests.exe',project/'Assets/StreamingAssets/Vivid'],env=viewport_env)
references=['/r:'+str(p) for p in (data/'Managed/UnityEngine').glob('UnityEngine*.dll')]
references+=['/r:'+str(project/'Library/ScriptAssemblies/Unity.InputSystem.dll')]
base=[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+']+['/r:'+str(p) for p in (data/'NetStandard/ref/2.1.0').glob('*.dll')]
sources=list((project/'Assets/Vision/Runtime').rglob('*.cs'))
run(base+references+['/target:library','/out:'+str(out/'Vision.Runtime.dll')]+sources)
print('PASS: runtime C# compiled against installed Unity and Input System assemblies.')
editor_refs=['/r:'+str(data/'Managed/UnityEditor.dll')]
run(base+references+editor_refs+['/r:'+str(out/'Vision.Runtime.dll'),'/target:library','/out:'+str(out/'Vision.Editor.dll')]+list((project/'Assets/Vision/Editor').glob('*.cs')))
print('PASS: Linux build menu C# compiled against installed Unity Editor assemblies.')
flow_refs=['/r:'+str(api/p) for p in ['mscorlib.dll','System.dll','System.Core.dll','System.Web.Extensions.dll','Facades/netstandard.dll']]
run([mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+']+flow_refs+['/r:'+str(out/'Vision.Runtime.dll'),
    '/r:'+str(data/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),'/out:'+str(out/'MenuFlowTests.exe'),project/'Tools/MenuFlowTests.cs'])
flow_env=os.environ.copy();flow_env['MONO_PATH']=os.pathsep.join(map(str,[out,data/'Managed/UnityEngine',data/'Managed']))
run([mono,out/'MenuFlowTests.exe',project/'Assets/StreamingAssets/Vivid'],env=flow_env)
run([mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+']+flow_refs+['/r:'+str(out/'Vision.Runtime.dll'),
    '/r:'+str(data/'Managed/UnityEngine/UnityEngine.CoreModule.dll'),'/out:'+str(out/'MenuChromeTests.exe'),project/'Tools/MenuChromeTests.cs'])
run([mono,out/'MenuChromeTests.exe',project/'Assets/StreamingAssets/Vivid'],env=flow_env)
if os.name=='nt':
    run([__import__('sys').executable,project/'Tools/check_pixel_canvas.py'])
    run([__import__('sys').executable,project/'Tools/check_results_backdrop.py'])
with (out/'checks.log').open('a') as f:f.write('PASS: runtime and editor source compilation. Unity Play and player build NOT run.\n')

if os.name!='nt':run([__import__('sys').executable,project/'Tools/check_background_hlsl.py','--compiler',data/'Tools/libdxcompiler.so'])
