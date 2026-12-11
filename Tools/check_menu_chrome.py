#!/usr/bin/env python3
"""Compare production output with the original filter on the COMPLETE room.

Read room layers, filter uniforms and startup canvas requests from data.win.
Windows executes original DXBC on offscreen D3D11; Linux uses original GLSL.
Neither backend launches the game or claims Unity Player acceptance.
"""
import argparse,ctypes as C,hashlib,json,math,os,subprocess,tempfile
from pathlib import Path
from PIL import Image
from import_original import PROJECT,DEST
from import_song_menu_chrome import evidence

def main():
    parser=argparse.ArgumentParser()
    default='D:/Program Files/Unity/Hub/Editor/6000.6.9f1/Editor' if os.name=='nt' else '/home/azurite-theorem/Unity/Hub/Editor/6000.6.9f1/Editor'
    parser.add_argument('--editor',type=Path,default=Path(default));args=parser.parse_args()
    data=args.editor/'Data';api=data/'MonoBleedingEdge/lib/mono/4.8-api'
    mono=data/('MonoBleedingEdge/bin/mono.exe' if os.name=='nt' else 'MonoBleedingEdge/bin/mono')
    csc=data/'MonoBleedingEdge/lib/mono/4.5/csc.exe'
    native,c=evidence();a=c.a
    init=native['initialization'];calls=init['resolutionConstructorCalls']
    surface=next(x['arguments'][1:] for x in calls if x['function']=='surface_resize')
    gui=next(x['arguments'] for x in calls if x['function']=='display_set_gui_size')
    assert surface==gui==native['canvas']==[320,180]
    assert init['startupRoom']=='scene_pre_init' and init['defaultWindow']==[320,180] and not init['textureFiltering']
    resolution=a.named('OBJT')['obj_resolution_handler'];assert a.u32(resolution+24)==1
    startup=a.named('ROOM')[init['startupRoom']];instances=a.u32(startup+48)
    assert any(a.u32(a.u32(instances+4+i*4)+8)==a.pointers('OBJT').index(resolution) for i in range(a.u32(instances)))
    layers=native['layers'];fx=next(x for x in layers if x.get('effect')=='_filter_heathaze')
    assert fx['sprite']=='sp_v4bg_pattern' and fx['backgroundVisible'] and fx['visible'] and fx['tile']==[True,True]
    assert fx['speed']==[0,0] and fx['offset']==[0,0] and fx['color']==0xffffffff
    gradients=[x for x in layers if x.get('sprite')=='sp_v3bg_mainmenu']
    assert len(gradients)==2 and all(x['depth']>fx['depth'] and x['speed']==[0,-1] and x['offset']==[0,0] and x['visible'] for x in gradients)
    params={}
    for v in fx['parameters']:params.setdefault(v['name'],[]).append(v['value'])
    for name in ['g_Distort1Scale','g_Distort2Scale']:assert params[name]==[65,65]
    sam=next(x for x in native['effectDefinition']['parameters'] if x['name']=='g_DistortTexture')
    assert sam['options']=='repeat|filter'
    print('PASS: data.win startup order, persistent resolution handler, application/GUI canvases, effect-layer sprite and sampler options.')
    gradient=Image.open(DEST/'Art/sp_v3bg_mainmenu_0.png').convert('RGBA');raw=gradient.tobytes()
    pattern=Image.open(DEST/'Art/sp_v4bg_pattern_0.png').convert('RGBA')
    noise=Image.open(DEST/'Art/_filter_heathaze_noise_sprite_0.png').convert('RGBA')
    assert pattern.size==tuple(surface) and pattern.getextrema()[3]==(0,74)
    capture=PROJECT/'Validation/menu-native-uniforms.json'
    if capture.exists():
        captured=json.loads(capture.read_text(encoding='utf-8'))
        assert captured['dataWinSha256']==hashlib.sha256(a.data).hexdigest(),'Live capture is from a different archive'
        actual=captured['uniforms']
        expected={'_gm_pSurfaceDimensions':surface,'_gm_pSurfaceTexelSize':[1/surface[0],1/surface[1]],
            '_g_DistortTextureTexelSize':[1/noise.width,1/noise.height],'_gm_pCamOffset':[0,0]}
        expected.update({'_'+name:values for name,values in params.items() if name not in ('g_DistortTexture','g_Distort1Speed','g_Distort2Speed')})
        for name,values in expected.items():
            assert len(actual[name])==len(values) and all(abs(x-y)<1e-7 for x,y in zip(actual[name],values)),('Captured original uniform differs',name)
        print('PASS: captured original runtime surface, texel sizes, scale, amount and offset agree with source initialization/configuration.')
    times=[0,.5,1,4,16.5,41.3]
    with tempfile.TemporaryDirectory(prefix='vision-menu-chrome-') as folder:
        folder=Path(folder)
        for name,pixels in [('gradient',raw),('noise',noise.tobytes()),('pattern',pattern.tobytes())]:(folder/(name+'.rgba')).write_bytes(pixels)
        coordinates=bytes(v for y in range(180) for x in range(320) for v in (x&255,x>>8,y,255))
        (folder/'coordinates.rgba').write_bytes(coordinates)
        command=[mono,csc,'/nologo','/optimize+','/langversion:9','/noconfig','/nostdlib+',
            '/r:'+str(api/'mscorlib.dll'),'/r:'+str(api/'System.dll'),'/r:'+str(api/'System.Core.dll'),
            '/out:'+str(folder/'MenuChromeTests.exe'),PROJECT/'Assets/Vision/Runtime/SongMenuChrome.cs',PROJECT/'Tools/MenuBackdropProbe.cs']
        subprocess.run([str(x) for x in command],check=True)
        subprocess.run([str(mono),str(folder/'MenuChromeTests.exe'),str(folder)],check=True)
        uniforms=[]
        for i,t in enumerate(times):
            scroll=math.floor(t*native['fps']+1e-7)%gradient.height
            base=b''.join(raw[((y+scroll)%gradient.height)*320*4:((y+scroll)%gradient.height+1)*320*4] for y in range(180))
            # Independent source-room composition. The sprite is drawn BEFORE
            # its layer-end filter, and does not scroll with the gradient.
            room=Image.alpha_composite(Image.frombytes('RGBA',(320,180),base),pattern)
            (folder/f'room{i}.rgba').write_bytes(room.tobytes())
            u={k:list(v) for k,v in params.items() if k!='g_DistortTexture'}
            for name in ['g_Distort1Speed','g_Distort2Speed']:
                convert=next(x['convertValueToTimeModulated'] for x in native['effectDefinition']['parameters'] if x['name']==name)
                period=convert/abs(u[name][0]);u[name]=[(t%period)/period]
            u.update(gm_pSurfaceDimensions=surface,gm_pSurfaceTexelSize=[1/surface[0],1/surface[1]],
                g_DistortTextureTexelSize=[1/noise.width,1/noise.height],gm_pCamOffset=[0,0])
            uniforms.append(u)
            (folder/f'uniforms{i}.txt').write_text('\n'.join('_'+name+' '+str(len(v))+' '+' '.join(map(str,v)) for name,v in u.items()))
        p=a.named('SHDR')['_filter_heathaze_shader']
        if os.name=='nt':
            start=a.u32(p+36);start=a.data.find(b'DXBC',start,start+5000);assert start>=0
            (folder/'original.dxbc').write_bytes(a.data[start:start+a.u32(start+24)])
            helper=folder/'MenuBackdropGpu.exe'
            subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/MenuBackdropGpu.cpp'),'-o',str(helper),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
            subprocess.run([str(helper),str(folder)],check=True);backend='supplied Windows DXBC / offscreen D3D11'
        else:
            setup=(PROJECT/'Tools/check_background_gpu.py').read_text(encoding='utf-8').split('\narchive=Archive(')[0]
            gpu={};exec(compile(setup,'check_background_gpu.py setup','exec'),gpu)
            reference=gpu['program'](a.string(a.u32(p+12)).replace('precision mediump float;','precision highp float;'))
            gpu['active'](0x84C1);nt=gpu['U']();gpu['gentex'](1,C.byref(nt));gpu['bindtex'](0x0DE1,nt)
            for key,value in [(0x2800,0x2601),(0x2801,0x2601),(0x2802,0x2901),(0x2803,0x2901)]:gpu['texparam'](0x0DE1,key,value)
            payload=C.create_string_buffer(noise.tobytes());gpu['teximage'](0x0DE1,0,0x1908,64,64,0,0x1908,0x1401,payload)
            gpu['active'](0x84C0);gpu['use'](reference);gpu['ui'](gpu['uniform'](reference,b'g_DistortTexture'),1)
            for i,u in enumerate(uniforms):
                for name,v in u.items():
                    loc=gpu['uniform'](reference,name.encode());(gpu['uf'] if len(v)==1 else gpu['u2'])(loc,*v)
                source=gpu['texture']((folder/f'room{i}.rgba').read_bytes());_,expected=gpu['render'](reference,source)
                (folder/f'reference{i}.rgba').write_bytes(expected)
                source=gpu['texture'](coordinates);_,points=gpu['render'](reference,source)
                (folder/f'reference-point{i}.rgba').write_bytes(points)
            backend='supplied GLSL / '+gpu['renderer']
            gpu['fn'](gpu['egl'],'eglMakeCurrent',gpu['U'],gpu['P'],gpu['P'],gpu['P'],gpu['P'])(gpu['display'],None,None,None)
        max_error=0;pixels=0;point_differences=0;max_sample_error=0
        for i in range(len(times)):
            actual=(folder/f'frame{i}.rgba').read_bytes();expected=(folder/f'reference{i}.rgba').read_bytes()
            error=max(abs(x-y) for x,y in zip(actual,expected));max_error=max(max_error,error)
            points=(folder/f'point{i}.rgba').read_bytes();reference_points=(folder/f'reference-point{i}.rgba').read_bytes()
            differences=0
            for at in range(0,len(actual),4):
                x,y=points[at]+256*points[at+1],points[at+2]
                rx,ry=reference_points[at]+256*reference_points[at+1],reference_points[at+2]
                # Hardware bilinear weights can place a point lookup on the
                # other side of a texel boundary. Verify positions directly,
                # rather than hiding large pattern-edge errors in RGB tolerance.
                assert abs(x-rx)<=1 and abs(y-ry)<=1,('warp position differs',times[i],at//4,x,y,rx,ry)
                if (x,y)!=(rx,ry):differences+=1
                else:
                    sample_error=max(abs(actual[at+j]-expected[at+j]) for j in range(4))
                    max_sample_error=max(max_sample_error,sample_error)
                    assert sample_error<=2,('room composition differs at the same sample',times[i],at//4,sample_error)
            assert differences/(320*180)<.005,('too many sample-boundary differences',times[i],differences)
            point_differences+=differences
            pixels+=320*180
        preview=Image.frombytes('RGBA',(320,180),(folder/'frame3.rgba').read_bytes())
        preview.save(PROJECT/'Validation/menu-backdrop-preview.png')
        preview.resize((1280,720),Image.Resampling.NEAREST).save(PROJECT/'Validation/menu-backdrop-fixed.png')
        message=f'PASS: complete background (gradient + effect-layer pattern BEFORE heat haze) compared against {backend}; {pixels} pixels at six times; same-sample max RGBA error {max_sample_error}/255; {point_differences}/{pixels} hardware point-boundary differences, each <=1 source texel (threshold <0.5% per frame); full-frame max RGBA error {max_error}/255. Startup/canvas checked against data.win. Unity Player NOT run. Old gradient-only parity is superseded.'
        print(message);(PROJECT/'Validation/menu-chrome-gpu.log').write_text(message+'\n')

if __name__=='__main__':main()
