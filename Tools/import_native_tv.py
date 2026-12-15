"""Translate the original seven OLDTV passes used by Stopmotion and Self."""
import hashlib
import json
import re
import shutil
from import_original import Archive, ORIGINAL, PROJECT, DEST, extract_art
from import_native_filters import convert


def main():
    ar=Archive(ORIGINAL/'data.win');folder=PROJECT/'Assets/Resources/ICPlayer/NativeFilters'
    evidence=PROJECT/'Docs/Research/FilterAudit/Shaders';manifest=[]
    for name,pointer in ar.named('SHDR').items():
        if not name.startswith('sh_OLDTVFilter_'):continue
        source=ar.string(ar.u32(pointer+12));(evidence/(name+'.glsl')).write_text(source,encoding='utf-8')
        start=ar.u32(pointer+36);start=ar.data.find(b'DXBC',start,start+5000)
        binary=ar.data[start:start+ar.u32(start+24)];(evidence/(name+'.dxbc')).write_bytes(binary)
        properties,body,uniforms=convert(source)
        body=body.replace('\nfloat a_kernel[3];','\nstatic float a_kernel[3];')
        body=re.sub(r'\bmod\(', 'glslMod(',body)
        body='float glslMod(float x,float y){return x-y*floor(x/y);}\n'+body
        shader='// Translated from the original OLDTV filter by Vortex Game Studios.\nShader "InfinityCreatingPlayer/Native/'+name+'" {Properties {'+properties+'}\nSubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM\n#pragma target 3.0\n#pragma vertex vert\n#pragma fragment frag\n#include "UnityCG.cginc"\n'+body+'\nENDCG\n}}}\n'
        (folder/(name+'.shader')).write_text(shader,encoding='utf-8')
        manifest.append(dict(name=name,uniforms=[dict(type=t,name=n) for t,n in uniforms],dxbcSha256=hashlib.sha256(binary).hexdigest()))
    textures=['sprNoise1','sprStatic1','sprChromatic1','sprScanline1','sprMaskWide1']
    missing=[n for n in textures if not (DEST/'Art'/(n+'_0.png')).exists()]
    if missing:extract_art(ar,missing)
    for name in textures:shutil.copyfile(DEST/'Art'/(name+'_0.png'),DEST/'IcPlayer/Play'/(name+'_0.png'))
    (DEST/'native-tv-shaders.json').write_text(json.dumps(dict(shaders=manifest),indent=2)+'\n',encoding='utf-8')
    print('Translated',len(manifest),'original OLDTV passes')


if __name__=='__main__':main()
