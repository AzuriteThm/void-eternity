// Translated from the original OLDTV filter by Vortex Game Studios.
Shader "InfinityCreatingPlayer/Native/sh_OLDTVFilter_Noise" {Properties {_MainTex ("_MainTex",2D)="white" {} t_texNoise ("t_texNoise",2D)="white" {} t_texStatic ("t_texStatic",2D)="white" {} t_texDirt ("t_texDirt",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float glslMod(float x,float y){return x-y*floor(x/y);}
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 t_texNoise_TexelSize; float t_texNoise_Point;
float4 t_texStatic_TexelSize; float t_texStatic_Point;
float4 t_texDirt_TexelSize; float t_texDirt_Point;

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




















uniform sampler2D t_texNoise;
uniform float f_magnetudeNoise;
uniform float f_offsetNoise;
uniform sampler2D t_texStatic;
uniform float f_magnetudeStatic;
uniform float f_scaleStatic;
uniform float f_offsetStatic;
uniform sampler2D t_texDirt;
uniform float f_magnetudeDirt;




float RGB2Y(float3 _rgb) {
    return dot(_rgb, float3(0.29900, 0.58700, 0.11400));
}

void OriginalMain()
{
    float2 offset = float2(sin(f_offsetNoise), cos(f_offsetNoise));
    
    float staticOffset = 0.0;
    float staticMask = texture2D( t_texStatic, v_vTexcoord + float2(offset.x, 0.0) ).g;
    
    if( f_magnetudeStatic > 0.0 ) {
        staticOffset = (RGB2Y(texture2D( t_texNoise, float2(offset.x, v_vTexcoord.y) ).rgb)-0.5)*2.0*staticMask*f_magnetudeStatic;
    }
    
    float4 o = texture2D( _MainTex, v_vTexcoord + float2(staticOffset, 0.0) );
    float3 noise = texture2D( t_texNoise, v_vTexcoord + float2(offset.x + staticOffset, offset.y) ).rgb;

    if( f_magnetudeNoise > 0.0 )
        o.rgb = lerp( o.rgb, noise, f_magnetudeNoise );
    else if( f_magnetudeNoise < 0.0 )
        o.rgb = lerp( o.rgb, o.rgb*noise, -f_magnetudeNoise );

    if( f_magnetudeDirt > 0.0 ) {
        float3 dirt = texture2D( t_texDirt, v_vTexcoord + float2(offset.y, 0.0) ).rgb*10.0*staticMask*f_magnetudeDirt;
        dirt.r = clamp(dirt.r, 0.0, 1.0);
        dirt.g = clamp(dirt.g, 0.0, 1.0);
        dirt.b = clamp(dirt.b, 0.0, 1.0);
        
        o.rgb = o.rgb*(float3(1.0,1.0,1.0)-dirt)+dirt;
    }
    
    gl_FragColor = o;
}


float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
