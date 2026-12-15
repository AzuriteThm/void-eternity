"""Translate the supplied game's native filter GLSL without replacing its equations.

The source GLSL, compiled DXBC and uniform manifest are retained for independent
comparisons. Only coordinate conventions, vector constructors and matrix syntax
are adapted to Unity HLSL.
"""
import re,json,hashlib,shutil
from pathlib import Path
from import_original import Archive,ORIGINAL,PROJECT,DEST,extract_art

FINAL=['shader_unraveling_main','shader_angelstar_main','shader_supernova_main','shader_ram_main','shader___main','shader_times_main','sh_dracula_jpeg','sh_dracula_glitch']
ROOM=['_filter_colourise_shader','_filter_colour_balance_shader','_filter_contrast_shader','_filter_edgedetect_shader','_filter_hue_shader','_filter_heathaze_shader','_filter_large_blur_shader','_filter_old_film_shader','_filter_posterise_shader','_filter_twirl_distort_shader','_filter_underwater_shader','_filter_whitenoise_shader','_filter_zoom_blur_shader']

def constructors(source):
    # HLSL requires explicit scalar splats; GLSL's vecN(scalar) is a splat.
    for match in reversed(list(re.finditer(r'\bfloat([234])\s*\(',source))):
        start=source.index('(',match.start());depth=1;at=start+1;commas=0
        while depth:
            if source[at]=='(':depth+=1
            elif source[at]==')':depth-=1
            elif source[at]==',' and depth==1:commas+=1
            at+=1
        if commas==0:source=source[:match.start()]+'(float'+match.group(1)+')('+source[start+1:at-1]+')'+source[at:]
    return source

def convert(source):
    body=source.split('#define _YY_GLSLES_ 1',1)[1]
    body=re.sub(r'/\*.*?\*/|//[^\n]*','',body,flags=re.S)
    body=re.sub(r'\b(?:highp|mediump|lowp)\s+','',body)
    body=body.replace('gm_BaseTexture','_MainTex')
    # The original JPEG code divides 0/0 exactly on a block edge. Different
    # rasterizers then produce black columns. Define that boundary as block start.
    body=body.replace('(textureCoordinates.x - xMin) / (xMax - xMin)', '(textureCoordinates.x - xMin) / max(xMax - xMin, dx)')
    uniforms=re.findall(r'uniform\s+(sampler2D|float|vec[234]|int|bool)\s+(\w+)\s*;',body)
    body=re.sub(r'varying\s+\w+\s+\w+\s*;','',body)
    body=re.sub(r'\bvec([234])\b',r'float\1',body)
    body=re.sub(r'\bmat([234])\b',r'float\1x\1',body)
    # GLSL const globals are compile-time values. HLSL needs static const;
    # otherwise Unity can expose the initializer as an unbound material value.
    body=re.sub(r'\bconst\s+', 'static const ',body)
    body=re.sub(r'\bfract\b','frac',body);body=re.sub(r'\bmix\b','lerp',body)
    body=body.replace('return frac(sin(dot(co.xy ,float2(12.9898,78.233))) * 43758.5453);', 'precise float d=dot(co.xy,float2(12.9898,78.233)); precise float n=sin(d)*43758.5453; return frac(n);')
    body=re.sub(r'\batan\b','glslAtan',body)
    body=re.sub(r'\bvoid\s+main\s*\(', 'void OriginalMain(',body)
    body=body.replace('p *= trans;','p = mul(trans,p);')
    body=body.replace('col * RGBtoYIQ','mul(RGBtoYIQ,col)').replace('YIQ * YIQtoRGB','mul(YIQtoRGB,YIQ)')
    body=re.sub(r'YIQ\.yz\s*\*=\s*(float2x2\([^;]+\))\s*\*\s*sat;',r'YIQ.yz = mul(\1,YIQ.yz)*sat;',body)
    body=constructors(body)
    # Keep the float recurrence used by the original fault/noise cell sampler.
    body=re.sub(r'for\s*\(\s*int i\s*=\s*0\s*;\s*i\s*<\s*4\s*;', '[loop] for(int i=0;i<4;',body)
    textures=['_MainTex']+[name for kind,name in uniforms if kind=='sampler2D']
    textures=list(dict.fromkeys(textures))
    header='sampler2D _MainTex;\n'+''.join(f'float4 {n}_TexelSize; float {n}_Point;\n' for n in textures)
    header+='''
static float2 v_vTexcoord; static float4 v_vColour; static float4 gl_FragColor;
float glslAtan(float a){return atan(a);}
float glslAtan(float y,float x){return atan2(y,x);}
float4 NativeTexture(sampler2D tex,float2 uv,float4 size,float pointSample)
{
    float y=pointSample>.5 ? 1-(floor(uv.y*size.w)+.5)*size.y : 1-uv.y;
    return tex2D(tex,float2(uv.x,y));
}
#define texture2D(tex,uv) NativeTexture(tex,uv,tex##_TexelSize,tex##_Point)
struct NativeVertex {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
struct NativeFragment {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
NativeFragment vert(NativeVertex v){NativeFragment o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=float2(v.uv.x,1-v.uv.y);return o;}
'''
    footer='float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}\n'
    properties=' '.join(f'{n} ("{n}",2D)="white" {{}}' for n in textures)
    return properties,header+'\n'+body+'\n'+footer,uniforms

def room_catalog():
    rooms=[]
    for path in (PROJECT/'Docs/Research/FilterAudit').glob('scene_gameplay*.json'):
        source=json.loads(path.read_text(encoding='utf-8-sig'));layers=[]
        for layer in source.get('Layers',[]):
            name=layer['LayerName'].strip('"');kind=layer.get('EffectType')
            if layer['LayerType']=='Effect' and kind:
                props=[]
                for p in layer['EffectProperties']:
                    props.append(dict(name=p['Name'].strip('"'),kind=p['Kind'],value=p['Value'].strip('"')))
                layers.append(dict(name=name,shader=kind.strip('"')+'_shader',depth=int(layer['LayerDepth']),visible=layer['IsVisible']=='True',properties=props))
            elif any(i.get('ObjectDefinition')=='obj_optimized_glow_141' for i in (layer.get('InstancesData') or {}).get('Instances',[])):
                layers.append(dict(name=name,shader='@glow',depth=int(layer['LayerDepth']),visible=True,properties=[]))
        rooms.append(dict(name=path.stem,layers=sorted(layers,key=lambda l:-l['depth'])))
    (PROJECT/'Assets/StreamingAssets/Vivid/native-filter-rooms.json').write_text(json.dumps(dict(rooms=rooms),indent=2))

def main():
    archive=Archive(ORIGINAL/'data.win');folder=PROJECT/'Assets/Resources/ICPlayer/NativeFilters';folder.mkdir(parents=True,exist_ok=True)
    evidence=PROJECT/'Docs/Research/FilterAudit/Shaders';evidence.mkdir(parents=True,exist_ok=True)
    manifest=[]
    for name in FINAL+ROOM:
        pointer=archive.named('SHDR')[name];source=archive.string(archive.u32(pointer+12))
        (evidence/(name+'.glsl')).write_text(source,encoding='utf8')
        start=archive.u32(pointer+36);start=archive.data.find(b'DXBC',start,start+5000)
        binary=archive.data[start:start+archive.u32(start+24)];(evidence/(name+'.dxbc')).write_bytes(binary)
        properties,body,uniforms=convert(source)
        body=re.sub(r'\bsample\b','nativeSampleValue',body)
        text='// Equations translated from the user-supplied original shader: '+name+'\n'
        text+='Shader "InfinityCreatingPlayer/Native/'+name+'" {Properties {'+properties+'}\nSubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM\n#pragma target 3.0\n#pragma vertex vert\n#pragma fragment frag\n#include "UnityCG.cginc"\n'+body+'\nENDCG\n}}}\n'
        (folder/(name+'.shader')).write_text(text,encoding='utf8')
        manifest.append(dict(name=name,uniforms=[dict(type=t,name=n) for t,n in uniforms],dxbcSha256=hashlib.sha256(binary).hexdigest()))
    (PROJECT/'Assets/StreamingAssets/Vivid/native-filter-shaders.json').write_text(json.dumps(dict(shaders=manifest),indent=2))
    room_catalog()
    rooms=json.loads((DEST/'native-filter-rooms.json').read_text())
    samplers={p['value'] for r in rooms['rooms'] for l in r['layers'] for p in l['properties'] if p['kind']=='Sampler'}
    missing=[n for n in samplers if not (DEST/'Art'/(n+'_0.png')).exists()]
    if missing:extract_art(archive,missing)
    for name in samplers:shutil.copyfile(DEST/'Art'/(name+'_0.png'),DEST/'IcPlayer/Play'/(name+'_0.png'))
    print('Translated',len(manifest),'native shader programs; original GLSL/DXBC retained.')

if __name__=='__main__':main()
