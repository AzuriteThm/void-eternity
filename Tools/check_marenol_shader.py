"""Prepare independent original-DXBC references for the Unity MARENOL audit."""
import hashlib
import json
import subprocess
import shutil
from PIL import Image
from import_original import Archive, ORIGINAL, PROJECT, DEST
from import_marenol_texture import read_noise_page


def main():
    output=PROJECT/'Validation/Marenol';output.mkdir(parents=True,exist_ok=True)
    archive=Archive(ORIGINAL/'data.win');shader=archive.named('SHDR')['shader_marenol_main']
    start=archive.u32(shader+36);start=archive.data.find(b'DXBC',start,start+5000)
    assert start>=0
    binary=archive.data[start:start+archive.u32(start+24)]
    (output/'original.dxbc').write_bytes(binary)
    # The original samples sprite_get_texture(sp_noise2, 0) at unrestricted UVs,
    # so the reference must bind its entire atlas, not the extracted sprite.
    noise,noise_metadata=read_noise_page()
    noise.save(output/'original-noise-page.png')
    (output/'noise.rgba').write_bytes(noise.tobytes());(output/'noise-size.txt').write_text(f'{noise.width} {noise.height}')
    (output/'noise-point.txt').write_text('point');(output/'sampler.txt').write_text('texture__samplerRandom')
    (output/'uv-slot0.txt').write_text('uv in register zero')
    pattern=Image.new('RGBA',(320,180));pattern.putdata([(x*3%256,y*7%256,255 if (x//13+y//11)%2 else 32,255) for y in range(180) for x in range(320)])
    pattern.save(output/'input.png');(output/'coordinates.rgba').write_bytes(pattern.tobytes())
    defaults=dict(time=0,stime=0,glitchAmp=0,fish=0,move=[0,0],sinm=[0,1,0],cosm=[0,1,0],tanm=[0,1,0],
                  twist1=[0,0,0,.4],twist2=[0,0,0,.4],twist3=[0,0,0,.4],twist4=[0,0,0,.4])
    overrides=[{},dict(time=2.125,stime=.17,glitchAmp=.7),dict(sinm=[.2,.8,.14],cosm=[.1,1.2,.2],tanm=[.15,1.5,.1]),
               dict(twist1=[.43,.62,.55,.4],twist2=[.68,.4,-.3,.35]),dict(fish=.8,move=[.02,-.03]),
               dict(time=35.125,stime=3.2,glitchAmp=.9,fish=.35,move=[-.01,.02],sinm=[.15,1,.1],tanm=[.2,1.4,.07],twist1=[.4,.6,.3,.4]),
               dict(time=1.8,stime=504000,glitchAmp=.52*.333),
               dict(time=2,stime=567000,glitchAmp=1.3*.333),
               dict(time=2.2,stime=630000,glitchAmp=1.3*.333)]
    cases=[]
    for i,override in enumerate(overrides):
        values=defaults|override
        with (output/f'uniforms{i}.txt').open('w') as file:
            for name,value in values.items():
                items=value if isinstance(value,list) else [value]
                file.write(f'_{name} {len(items)} '+ ' '.join(map(str,items))+'\n')
        (output/f'room{i}.rgba').write_bytes(pattern.tobytes())
        cases.append(dict(time=values['time'],offset=values['stime'],glitch=values['glitchAmp'],fish=values['fish'],move=values['move'],
                          sine=values['sinm'],cosine=values['cosm'],tangent=values['tanm'],twists=[dict(value=values[f'twist{j}']) for j in range(1,5)]))
    (output/'cases.json').write_text(json.dumps(dict(cases=cases),indent=2))
    (output/'case-count.txt').write_text(str(len(cases)))
    executable=output/'NativeGpu.exe'
    subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(executable),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
    subprocess.run([str(executable),str(output)],check=True)
    for i in range(len(cases)):Image.frombytes('RGBA',(320,180),(output/f'reference{i}.rgba').read_bytes()).save(output/f'reference{i}.png')
    full=output/'FullResolution';full.mkdir(exist_ok=True)
    for name in ['original.dxbc','noise.rgba','noise-size.txt','noise-point.txt','sampler.txt','uv-slot0.txt','coordinates.rgba','case-count.txt']:
        shutil.copyfile(output/name,full/name)
    for i in range(len(cases)):
        for name in [f'uniforms{i}.txt',f'room{i}.rgba']:shutil.copyfile(output/name,full/name)
    (full/'output-size.txt').write_text('1920 1080')
    subprocess.run([str(executable),str(full)],check=True)
    for i in range(len(cases)):Image.frombytes('RGBA',(1920,1080),(full/f'reference{i}.rgba').read_bytes()).save(full/f'reference{i}.png')
    (output/'native-source.json').write_text(json.dumps(dict(shaderSha256=hashlib.sha256(binary).hexdigest(),noise=noise_metadata,cases=len(cases)),indent=2))
    print(f'Prepared {len(cases)} original MARENOL DXBC outputs at 320x180 and 1920x1080 with the original whole texture page.')


if __name__=='__main__':main()
