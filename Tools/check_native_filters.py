"""Prepare independent original-DXBC fixtures for every translated native shader."""
import json, pathlib, shutil, subprocess, re, struct
from PIL import Image
from import_original import PROJECT, DEST

def main():
    folder=PROJECT/'Validation/NativeFilters';folder.mkdir(parents=True,exist_ok=True)
    binary=folder/'NativeGpu.exe'
    subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(binary),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
    entries=json.loads((DEST/'native-filter-shaders.json').read_text())['shaders']
    tv=json.loads((DEST/'native-tv-shaders.json').read_text())['shaders']
    next(e for e in tv if e['name']=='sh_OLDTVFilter_Composite')['uniforms'].append(dict(type='float[]',name='a_kernel'))
    entries+=tv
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
        television=name.startswith('sh_OLDTVFilter_')
        shutil.copyfile(PROJECT/'Docs/Research/FilterAudit/Shaders'/(name+'.dxbc'),root/'original.dxbc')
        props=next((l['properties'] for r in rooms for l in r['layers'] if l['shader']==name),[])
        values=common|stage;sampler='none';noise=Image.new('RGBA',(2,2),'white');point=False
        if television:
            values.update(f_screenWidth=1/400,f_screenHeight=1/225,f_distortion=.07,f_artifact=.02,f_fringing=.1,
                a_kernel=[1,-2,1],f_bleeding=.1,f_brightness=.1,f_contrast=(1.016*1.1)/(1.016*(1.016-.1)),
                f_saturation=0,f_sharpness=0,f_magnetudeChromatic=.01,f_magnetudeNoise=0,f_offsetNoise=0,
                f_magnetudeStatic=.025**2,f_magnetudeDirt=0,f_magnetude=.25,f_magnetudeTube=.2)
            if name.endswith('Scanline'):values.update(f_screenWidth=640,f_screenHeight=360)
        for u in entry['uniforms']:
            if u['type']=='sampler2D':
                if television and u['name']!='t_texStatic' and name.endswith('Noise'):continue
                sampler=u['name']
                if sampler=='samplerRandom':noise=Image.open(DEST/'IcPlayer/Play/marenol_noise_page.png').convert('RGBA');point=True
                else:
                    texture=next((p['value'] for p in props if p['name']==sampler),None)
                    if not texture:
                        texture={'g_WhiteNoiseTexture':'_filter_old_film_texture','g_DistortTexture':'_filter_heathaze_noise_sprite',
                            't_texStatic':'sprStatic1','t_texChromatic':'sprChromatic1','t_texScanline':'sprScanline1','t_texMask':'sprMaskWide1'}[sampler]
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
        extras=[]
        if name=='sh_OLDTVFilter_Noise':
            for slot in ['t_texNoise','t_texDirt']:
                image=Image.open(DEST/'IcPlayer/Play/sprNoise1_0.png').convert('RGBA')
                image.save(root/(slot+'.png'));(root/(slot+'.rgba')).write_bytes(image.tobytes())
                (root/(slot+'-size.txt')).write_text(f'{image.width} {image.height}')
                extras.append(dict(name=slot,file=slot))
            (root/'extra-samplers.txt').write_text(''.join('texture__'+e['name']+' '+e['file']+'\n' for e in extras))
        (root/'sampler.txt').write_text('none' if sampler=='none' else 'texture__'+sampler)
        if point:(root/'noise-point.txt').write_text('point')
        if television:(root/'input-linear.txt').write_text('linear')
        # Read the original input register mask instead of guessing by family.
        dxbc=(root/'original.dxbc').read_bytes();at=dxbc.index(b'ISGN');count=struct.unpack_from('<I',dxbc,at+8)[0]
        uv0=any(struct.unpack_from('<I',dxbc,at+16+i*24+16)[0]==0 and dxbc[at+16+i*24+20]==3 for i in range(count))
        if uv0:(root/'uv-slot0.txt').write_text('uv')
        elif (root/'uv-slot0.txt').exists():(root/'uv-slot0.txt').unlink()
        (root/'allow-unused.txt').write_text('Optimized-out uniforms may be absent from DXBC reflection.')
        (root/'coordinates.rgba').write_bytes(pattern.tobytes())
        fixtures=[]
        variants=[{},dict(time=17.25,gm_pTime=17.25,stime=567000,glitchAmp=.433,uGrayAmp=1,howGray=.8,g_OldFilmSaturation=0,g_HueShift=.6,seed=31)]
        if name in ['shader_ram_main','shader___main']:variants += [dict(bloom=0),dict(glitchAmp=0,bloom=0,vig=0,howGray=0,fish=0,move=[0,0],sinm=[0,1,0],cosm=[0,1,0],tanm=[0,1,0],twist1=[0,0,0,.4],twist2=[0,0,0,.4]),dict(glitchAmp=0,bloom=.2,vig=0,howGray=0,fish=0,move=[0,0],sinm=[0,1,0],cosm=[0,1,0],tanm=[0,1,0],twist1=[0,0,0,.4],twist2=[0,0,0,.4])]
        if name=='sh_dracula_jpeg':variants += [dict(artifactSize=4.17)]
        for index,extra in enumerate(variants):
            v=values|extra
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
        (root/'case-count.txt').write_text(str(len(fixtures)))
        result=subprocess.run([str(binary),str(root)],capture_output=True,text=True)
        if result.returncode:raise RuntimeError(name+' '+result.stderr)
        for index in range(len(fixtures)):Image.frombytes('RGBA',(320,180),(root/f'reference{index}.rgba').read_bytes()).save(root/f'reference{index}.png')
        cases.append(dict(name=name,sampler=sampler,point=point,linear=television,extras=extras,cases=fixtures))
        print(name,'reference ready')
    (folder/'cases.json').write_text(json.dumps(dict(shaders=cases),indent=2))

if __name__=='__main__':main()
