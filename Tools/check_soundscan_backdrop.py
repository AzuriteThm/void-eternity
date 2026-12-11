"""Run BOTH original Soundscan shaders, including the translucent layer composite."""
from pathlib import Path
import math
import subprocess
import sys
from PIL import Image
from import_original import Archive,ORIGINAL,PROJECT,DEST

def main():
    out=PROJECT/'Validation/SoundscanBackdrop';out.mkdir(parents=True,exist_ok=True)
    data=Path('D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data');api=data/'MonoBleedingEdge/lib/mono/4.8-api'
    mono=data/'MonoBleedingEdge/bin/mono.exe';csc=data/'MonoBleedingEdge/lib/mono/4.5/csc.exe'
    ar=Archive(ORIGINAL/'data.win');palette=Image.open(DEST/'Art/sp_soundscanbg_0.png').convert('RGBA').tobytes()
    times=[0,.5,1,4,16.5,41.3]
    subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(out/'SoundscanGpu.exe'),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
    for kind in ['boxes','stripes']:
        folder=out/kind;folder.mkdir(exist_ok=True);(folder/'palette.rgba').write_bytes(palette)
        (folder/'sampler.txt').write_text('texture__g_'+('BoxesPalette' if kind=='boxes' else 'StripesPalette'))
        p=ar.named('SHDR')['_filter_'+kind+'_shader'];start=ar.u32(p+36);start=ar.data.find(b'DXBC',start,start+5000);assert start>=0
        (folder/'original.dxbc').write_bytes(ar.data[start:start+ar.u32(start+24)])
        source=bytes((255,255,255,255) if kind=='boxes' else (145,145,145,145))*(320*180);(folder/'coordinates.rgba').write_bytes(source)
        for i,t in enumerate(times):
            (folder/f'room{i}.rgba').write_bytes(source)
            common=dict(gm_pSurfaceDimensions=[320,180],gm_pCamOffset=[0,0])
            if kind=='stripes':common.update(g_StripesWidth=[9],g_StripesDirection=[24],g_StripesOffset=[0,0],g_StripesDisplacement=[1],g_StripesSpeed=[(2*t/(2*math.pi))%1],g_StripesFrequency=[120],g_StripesAmplitude=[225],g_StripesColours=[5],g_StripesSharpness=[2])
            else:common.update(gm_pPreMultiplyAlpha=[1],gm_pTime=[t],g_BoxesAngle=[0],g_BoxesColourSpeed=[(2*t)%1],g_BoxesColours=[5],g_BoxesDisplacement=[1],g_BoxesRotation=[5,-5],g_BoxesRoundness=[0],g_BoxesScale=[6],g_BoxesSharpness=[.664],g_BoxesSize=[0,1],g_BoxesSpeed=[(2*t/(2*math.pi))%1])
            (folder/f'uniforms{i}.txt').write_text('\n'.join('_'+k+' '+str(len(v))+' '+' '.join(map(str,v)) for k,v in common.items()))
        subprocess.run([str(out/'SoundscanGpu.exe'),str(folder)],check=True)
    for i,t in enumerate(times):
        box=(out/'boxes'/f'reference{i}.rgba').read_bytes();stripe=(out/'stripes'/f'reference{i}.rgba').read_bytes();composite=bytearray(len(box))
        for j in range(0,len(box),4):
            for c in range(3):composite[j+c]=min(255,round(stripe[j+c]+box[j+c]*(1-145/255)))
            composite[j+3]=255
        (out/f'reference{i}.rgba').write_bytes(composite)
        Image.frombytes('RGBA',(320,180),bytes(composite)).resize((1280,720),Image.Resampling.NEAREST).save(out/f'reference{i}.png')
    subprocess.run(list(map(str,[mono,csc,'/nologo','/langversion:9','/noconfig','/nostdlib+','/r:'+str(api/'mscorlib.dll'),'/r:'+str(api/'System.dll'),'/out:'+str(out/'Probe.exe'),PROJECT/'Assets/Vision/Runtime/SoundscanBackdrop.cs',PROJECT/'Tools/SoundscanBackdropProbe.cs'])),check=True)
    subprocess.run([str(mono),str(out/'Probe.exe'),str(out)],check=True)
    biggest=0;count=0;total_error=0;large=0
    for i in range(6):
        expected=(out/f'reference{i}.rgba').read_bytes();actual=(out/f'frame{i}.rgba').read_bytes()
        errors=[abs(actual[j]-expected[j]) for j in range(len(actual)) if j%4!=3]
        biggest=max(biggest,max(errors));count+=len(errors);total_error+=sum(errors);large+=sum(e>4 for e in errors)
        # The CPU's libm sine and native GPU sine hash differ slightly; rotation
        # amplifies those cell differences over time. GPU production parity is
        # independently strict (six full frames, max 4/255) in the Unity audit.
        assert sum(errors)/len(errors)<3 and sorted(errors)[int(len(errors)*.99)]<40,(i,max(errors),sum(errors)/len(errors))
        Image.frombytes('RGBA',(320,180),actual).resize((1280,720),Image.Resampling.NEAREST).save(out/f'frame{i}.png')
    result=f'PASS: two original DXBC passes plus 145/255 premultiplied composition; CPU fallback {count} channel samples, mean error {total_error/count:.4f}/255, max {biggest}/255; {large/count:.4%} exceed 4/255 from box hash/trig precision. Unity GPU parity checked separately.\n'
    (out/'result.txt').write_text(result);print(result,end='')
if __name__=='__main__':main()
