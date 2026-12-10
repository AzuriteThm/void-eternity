"""Original results room composition and DXBC regression, without launching game."""
from pathlib import Path
import json,subprocess,tempfile,math,struct
from PIL import Image
from import_original import PROJECT,DEST,Archive,ORIGINAL
data=Path('D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor/Data');mono=data/'MonoBleedingEdge/bin/mono.exe';api=data/'MonoBleedingEdge/lib/mono/4.8-api'
evidence=json.loads((PROJECT/'Docs/Research/Phase02J/results-room-layers.json').read_text())
layers=evidence['layers'];warp=next(l for l in layers if l['filter']=='_filter_heathaze')
assert warp['sprite']=='bg_eventline' and warp['speed']==[-1,-1]
assert not next(l for l in layers if l['sprite']=='sp_resultsNewObjects')['visible']
assert next(l for l in layers if l['sprite']=='sp_v3bg_mainmenu')['speed']==[0,0]
gradient=Image.open(DEST/'Art/sp_v3bg_mainmenu_0.png').convert('RGBA');pattern=Image.open(DEST/'Art/bg_eventline_0.png').convert('RGBA');noise=Image.open(DEST/'Art/_filter_heathaze_noise_sprite_0.png').convert('RGBA')
with tempfile.TemporaryDirectory(prefix='void-eternity-results-') as directory:
    temp=Path(directory)
    for name,im in [('gradient',gradient),('pattern',pattern),('noise',noise)]:(temp/(name+'.rgba')).write_bytes(im.tobytes())
    (temp/'sizes.txt').write_text(f'{pattern.width} {pattern.height}')
    command=[mono,data/'MonoBleedingEdge/lib/mono/4.5/csc.exe','/nologo','/noconfig','/nostdlib+','/r:'+str(api/'mscorlib.dll'),'/r:'+str(api/'System.dll'),'/out:'+str(temp/'probe.exe'),PROJECT/'Assets/Vision/Runtime/ResultBackdrop.cs',PROJECT/'Tools/ResultsBackdropProbe.cs']
    subprocess.run(list(map(str,command)),check=True);subprocess.run([str(mono),str(temp/'probe.exe'),str(temp)],check=True)
    (temp/'coordinates.rgba').write_bytes(bytes(v for y in range(180) for x in range(320) for v in (x&255,x>>8,y,255)))
    times=[0,.5,1,4,16.5,41.3]
    for i,time in enumerate(times):
        frame=math.floor(time*60+1e-7)
        tile=Image.new('RGBA',(320,180));tile.putdata([pattern.getpixel(((x+frame)%pattern.width,(y+frame)%pattern.height)) for y in range(180) for x in range(320)])
        room=Image.alpha_composite(gradient.crop((0,0,320,180)),tile).tobytes()
        assert room==(temp/f'composed{i}.rgba').read_bytes(),'Results room composition differs from original layer order'
        (temp/f'room{i}.rgba').write_bytes(room)
        params={}
        for name,value in warp['parameters']:
            if name!='g_DistortTexture':params.setdefault(name,[]).append(float(value))
        params['g_Distort1Speed']=[time*.036%1];params['g_Distort2Speed']=[0]
        params.update(gm_pSurfaceDimensions=[320,180],gm_pSurfaceTexelSize=[1/320,1/180],g_DistortTextureTexelSize=[1/64,1/64],gm_pCamOffset=[0,0])
        (temp/f'uniforms{i}.txt').write_text('\n'.join('_'+k+' '+str(len(v))+' '+' '.join(map(str,v)) for k,v in params.items()))
    archive=Archive(ORIGINAL/'data.win');p=archive.named('SHDR')['_filter_heathaze_shader'];at=archive.u32(p+36);at=archive.data.find(b'DXBC',at,at+5000);assert at>=0
    (temp/'original.dxbc').write_bytes(archive.data[at:at+archive.u32(at+24)])
    helper=temp/'gpu.exe';subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(helper),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True);subprocess.run([str(helper),str(temp)],check=True)
    coordinate_results={}
    for kind in ['xlow','xhigh','y']:
        (temp/'coordinates.rgba').write_bytes(bytes(v for y in range(180) for x in range(320) for v in (([x&255,x>>8,y][['xlow','xhigh','y'].index(kind)],)*3+(255,))))
        subprocess.run([str(helper),str(temp)],check=True,stdout=subprocess.DEVNULL)
        coordinate_results[kind]=[(temp/f'reference-point{i}.rgba').read_bytes() for i in range(6)]
    total=differences=maximum=position_differences=0
    for i,time in enumerate(times):
        actual=(temp/f'frame{i}.rgba').read_bytes();reference=(temp/f'reference{i}.rgba').read_bytes()
        xs=struct.unpack('<'+'i'*(320*180*3),(temp/f'x{i}.i32').read_bytes());ys=struct.unpack('<'+'i'*(320*180*3),(temp/f'y{i}.i32').read_bytes())
        xl=coordinate_results['xlow'][i];xh=coordinate_results['xhigh'][i];yy=coordinate_results['y'][i]
        bad=0
        for pixel in range(320*180):
            for channel in range(3):
                at=pixel*4+channel;sample=pixel*3+channel;rx=xl[at]+xh[at]*256;ry=yy[at]
                assert abs(xs[sample]-rx)<=1 and abs(ys[sample]-ry)<=1,('Result warp position differs',time,pixel,channel,xs[sample],ys[sample],rx,ry)
                if (xs[sample],ys[sample])!=(rx,ry):position_differences+=1
                else:assert abs(actual[at]-reference[at])<=2,('Same-sample result color differs',time,pixel,channel)
                maximum=max(maximum,abs(actual[at]-reference[at]))
            if max(abs(actual[pixel*4+c]-reference[pixel*4+c]) for c in range(4))>2:bad+=1
        total+=320*180;differences+=bad
    Image.frombytes('RGBA',(320,180),(temp/'frame3.rgba').read_bytes()).resize((1280,720),Image.Resampling.NEAREST).save(PROJECT/'Validation/results-backdrop-probe.png')
    result=f'PASS: source results room layers, visibility and composition; original DXBC at six times, {total} pixels; all {total*3} channel sample positions differ by <=1 source texel; same-sample RGB error <=2/255. {position_differences} channel sample-boundary differences; {differences} pixels with RGBA error >2/255; max error {maximum}/255. No full Unity/Player acceptance.'
    print(result);(PROJECT/'Validation/results-backdrop.log').write_text(result+'\n',encoding='utf-8')
