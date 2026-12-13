"""Prepare independent original-DXBC fixtures for every translated native shader."""
import json, pathlib, shutil, subprocess, re, struct
from PIL import Image
from import_original import PROJECT, DEST

def main():
    folder=PROJECT/'Validation/NativeFilters';folder.mkdir(parents=True,exist_ok=True)
    binary=folder/'NativeGpu.exe'
    subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(binary),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
    entries=json.loads((DEST/'native-filter-shaders.json').read_text())['shaders']
    rooms=json.loads((DEST/'native-filter-rooms.json').read_text())['rooms']
    pattern=Image.new('RGBA',(320,180));pattern.putdata([(x*3%256,y*7%256,240 if (x//13+y//11)%2 else 32,255) for y in range(180) for x in range(320)])
    pattern.save(folder/'input.png')
    common=dict(gm_pTime=3.125,gm_pSurfaceDimensions=[320,180],gm_pSurfaceTexelSize=[1/320,1/180],gm_pCamOffset=[0,0],gm_pPreMultiplyAlpha=1)
    stage=dict(time=3.125,stime=.17,glitchAmp=.3,fish=.2,howGray=.4,vig=.2,bloom=.2,uHnoise=.12,
               move=[.01,-.02],sinm=[.03,1,.1],cosm=[.02,1.2,.1],tanm=[.03,1.3,.1],
               twist1=[.43,.62,.15,.4],twist2=[.68,.4,-.1,.35],twist3=[0,0,0,.4],twist4=[0,0,0,.4],
               aberrationx=.002,aberrationy=.001,uGrayAmp=.4,uBarrelAmp=.1,uVigAmp=.2,uFishAmp=.2,uHDistortAmp=.015,
               uGlitchAmp=.3,UHnoise=0,artifactSize=4,desaturate=.2,segments=32,colorSegments=80,noSegment=.8,maxShift=.015,seed=7,coloring=.2)
    cases=[]
    for entry in entries:
        name=entry['name'];root=folder/name;root.mkdir(exist_ok=True)
        shutil.copyfile(PROJECT/'Docs/Research/FilterAudit/Shaders'/(name+'.dxbc'),root/'original.dxbc')
        props=next((l['properties'] for r in rooms for l in r['layers'] if l['shader']==name),[])
        values=common|stage;sampler='none';noise=Image.new('RGBA',(2,2),'white');point=False
        for u in entry['uniforms']:
            if u['type']=='sampler2D':
                sampler=u['name']
                if sampler=='samplerRandom':noise=Image.open(DEST/'IcPlayer/Play/marenol_noise_page.png').convert('RGBA');point=True
                else:
                    texture=next((p['value'] for p in props if p['name']==sampler),None)
                    if not texture:
                        texture={'g_WhiteNoiseTexture':'_filter_old_film_texture','g_DistortTexture':'_filter_heathaze_noise_sprite'}[sampler]
                    noise=Image.open(DEST/'IcPlayer/Play'/(texture+'_0.png')).convert('RGBA')
                values[sampler+'TexelSize']=[1/noise.width,1/noise.height]
        for p in props:
            if p['kind']=='Sampler':continue
            if p['kind']=='Color':
                c=int(p['value'][1:],16);v=[(c>>16&255)/255,(c>>8&255)/255,(c&255)/255,(c>>24&255)/255]
            else:v=float(p['value'])
            if p['name'] in [q['name'] for q in props if q!=p] and p['kind']=='Real':
                values[p['name']]=[float(q['value']) for q in props if q['name']==p['name']]
            else:values[p['name']]=v
        values.update(g_Intensity=.6,g_TintCol=[.8,.2,.3,1],g_ColourLevels=5,g_Threshold=.25,g_HueShift=.12,g_HueSaturation=.75,
                      g_ColourBalanceShadows=[.2,-.1,0],g_ColourBalanceMidtones=[0,.1,-.1],g_ColourBalanceHighlights=[-.1,0,.2],
                      g_DistortAngle=60,g_DistortRadius=.8,g_DistortOffset=[0,0],g_Radius=3,g_NoiseTextureDimensions=[noise.width,noise.height],
                      g_WhiteNoiseIntensity=.3,g_WhiteNoiseAnimation=1,g_ZoomBlurCenter=[.5,.5],g_ZoomBlurIntensity=.2,g_ZoomBlurFocusRadius=.1)
        noise.save(root/'noise.png');(root/'noise.rgba').write_bytes(noise.tobytes());(root/'noise-size.txt').write_text(f'{noise.width} {noise.height}')
        (root/'sampler.txt').write_text('none' if sampler=='none' else 'texture__'+sampler)
        if point:(root/'noise-point.txt').write_text('point')
        # Read the original input register mask instead of guessing by family.
        dxbc=(root/'original.dxbc').read_bytes();at=dxbc.index(b'ISGN');count=struct.unpack_from('<I',dxbc,at+8)[0]
        uv0=any(struct.unpack_from('<I',dxbc,at+16+i*24+16)[0]==0 and dxbc[at+16+i*24+20]==3 for i in range(count))
        if uv0:(root/'uv-slot0.txt').write_text('uv')
        elif (root/'uv-slot0.txt').exists():(root/'uv-slot0.txt').unlink()
        (root/'allow-unused.txt').write_text('Optimized-out uniforms may be absent from DXBC reflection.')
        (root/'case-count.txt').write_text('2');(root/'coordinates.rgba').write_bytes(pattern.tobytes())
        fixtures=[]
        for index in range(2):
            v=values.copy()
            if index==1:
                v.update(time=17.25,gm_pTime=17.25,stime=567000,glitchAmp=.433,uGrayAmp=1,howGray=.8,g_OldFilmSaturation=0,g_HueShift=.6,seed=31)
            uniforms=[]
            for u in entry['uniforms']:
                if u['type']=='sampler2D':continue
                val=v.get(u['name'],1 if u['name'].endswith('Scale') else 0)
                if isinstance(val,list):arr=val
                else:arr=[val]*int(u['type'][-1]) if u['type'].startswith('vec') else [val]
                uniforms.append(dict(name=u['name'],values=arr))
            (root/f'uniforms{index}.txt').write_text(''.join('_'+u['name']+' '+str(len(u['values']))+' '+' '.join(map(str,u['values']))+'\n' for u in uniforms))
            (root/f'room{index}.rgba').write_bytes(pattern.tobytes())
            fixtures.append(dict(uniforms=uniforms))
        result=subprocess.run([str(binary),str(root)],capture_output=True,text=True)
        if result.returncode:raise RuntimeError(name+' '+result.stderr)
        for index in range(2):Image.frombytes('RGBA',(320,180),(root/f'reference{index}.rgba').read_bytes()).save(root/f'reference{index}.png')
        cases.append(dict(name=name,sampler=sampler,point=point,cases=fixtures))
        print(name,'reference ready')
    (folder/'cases.json').write_text(json.dumps(dict(shaders=cases),indent=2))

if __name__=='__main__':main()
