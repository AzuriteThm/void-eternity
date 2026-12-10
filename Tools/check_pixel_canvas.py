"""Exercise the production hybrid fragment/vertex code on offscreen D3D11.
This is not a Unity GL, ShaderLab import, Game view or full-page acceptance.
"""
from pathlib import Path
import json,subprocess,tempfile
from PIL import Image
from import_original import PROJECT

shader=PROJECT/'Assets/Resources/VoidEternity/PixelCanvas.shader'
log=[]
with tempfile.TemporaryDirectory(prefix='void-eternity-pixels-') as directory:
    temp=Path(directory);helper=temp/'PixelCanvasGpu.exe'
    subprocess.run(['g++','-O2','-std=c++17',str(PROJECT/'Tools/PixelCanvasGpu.cpp'),'-o',str(helper),'-ld3d11','-ld3dcompiler','-ldxguid'],check=True)
    base=None;detail=[]
    for scale in [1,2,3,4,6,12]:
        raw=temp/f'{scale}.rgba'
        result=subprocess.run([str(helper),str(shader),str(raw),str(scale)],capture_output=True,text=True)
        assert result.returncode==0,result.stdout+result.stderr
        data=raw.read_bytes();width=320*scale
        image=Image.frombytes('RGBA',(width,180*scale),data)
        native=[];uniform=[];mask=[]
        for y in range(180):
            for x in range(320):
                at=(y*scale*width+x*scale)*4;color=data[at:at+4];native.append(color)
                uniform.append(all(data[at+dy*width*4:at+dy*width*4+scale*4]==color*scale for dy in range(scale)))
                mask.append(not (20<=y<120 and 180<=x<280) or (45<=y<95 and 200<=x<225))
        assert all(u for u,m in zip(uniform,mask) if m),('Uneven logical pixels',scale)
        if base is None:base=native[:]
        error=max(abs(a-b) for c,d,m in zip(native,base,mask) if m for a,b in zip(c,d))
        assert error<=1,('Pixel UI changes across resolutions',scale,error)
        if scale>1:
            detailed=sum(not uniform[y*320+x] for y in range(25,40) for x in range(230,270))
            assert detailed>570,('HD jacket was inadvertently reduced to 100x100',scale)
            detail.append({'scale':scale,'hdLogicalBlocksWithSubpixelDetail':detailed})
        if scale==4:image.save(PROJECT/'Validation/hybrid-renderer-probe.png')
        log.append(result.stdout.strip())
    source=json.loads((PROJECT/'Assets/StreamingAssets/Vivid/catalog.json').read_text(encoding='utf-8'))
    aefp=next(s for s in source['songs'] if s['key']=='plaudite')
    jacket=PROJECT/'Assets/StreamingAssets/Vivid/Art/song_plaudite_0.png'
    assert Image.open(jacket).size==(1500,1500)
    runtime=(PROJECT/'Assets/Vision/Runtime/OriginalSongMenu.cs').read_text(encoding='utf-8')
    assert 'DrawHighResolutionTexture(new Rect(214,19,100,100)' in runtime
    gml=(PROJECT/'Docs/Research/Phase02J/gml_Object_o_songselect_Draw_64.gml').read_text(encoding='utf-8-sig')
    assert 'sprite_get_width(jacket) > 100' in gml and 'gpu_set_tex_filter(true)' in gml
    log.append('PASS: every pixel UI block uniform at 1x/2x/3x/4x/6x/12x, including rotation, fractional position and clipping; HD artwork retains subpixel detail; later pixel UI occludes HD artwork.')
    log.append('PASS: aefp original jacket remains 1500x1500; native Draw GUI filtering evidence and explicit HD command retained.')
    log.append('LIMIT: Unity GL delivery, RenderTexture orientation, Editor Game view and full-page visual acceptance NOT executed.')
    (PROJECT/'Validation/hybrid-renderer-proof.json').write_text(json.dumps({'checks':log,'highResolutionDetail':detail},indent=2)+'\n',encoding='utf-8')
    (PROJECT/'Validation/hybrid-renderer.log').write_text('\n'.join(log)+'\n',encoding='utf-8')
    print('\n'.join(log))
