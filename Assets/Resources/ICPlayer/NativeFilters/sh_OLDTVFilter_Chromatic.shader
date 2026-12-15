// Translated from the original OLDTV filter by Vortex Game Studios.
Shader "InfinityCreatingPlayer/Native/sh_OLDTVFilter_Chromatic" {Properties {_MainTex ("_MainTex",2D)="white" {} t_texChromatic ("t_texChromatic",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float glslMod(float x,float y){return x-y*floor(x/y);}
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 t_texChromatic_TexelSize; float t_texChromatic_Point;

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

















uniform sampler2D t_texChromatic;
uniform float f_magnetudeChromatic;



void OriginalMain() {
    float4 o = texture2D( _MainTex, v_vTexcoord );

    
    if( f_magnetudeChromatic != 0.0 ) {
        float3 c = texture2D( t_texChromatic, v_vTexcoord ).rgb * f_magnetudeChromatic;

        o.r = texture2D( _MainTex, v_vTexcoord - c.r ).r;
        o.b = texture2D( _MainTex, v_vTexcoord + c.b ).b;
    }

    gl_FragColor = o;
}


float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
