// Translated from the original OLDTV filter by Vortex Game Studios.
Shader "InfinityCreatingPlayer/Native/sh_OLDTVFilter_Bleeding" {Properties {_MainTex ("_MainTex",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float glslMod(float x,float y){return x-y*floor(x/y);}
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;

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











uniform float f_screenWidth;
uniform float f_screenHeight;
uniform float f_bleeding;




float RGB2Y(float3 _rgb) {
    return dot(_rgb, float3(0.29900, 0.58700, 0.11400));
}

float RGB2U(float3 _rgb) {
   return dot(_rgb, float3(-0.14713, -0.28886, 0.43600));
}

float RGB2V(float3 _rgb) {
   return dot(_rgb, float3(0.61500, -0.51499, -0.10001));
}

float3 RGB2YUV(float3 _rgb) {
    float3 _yuv;
    _yuv.r = RGB2Y(_rgb);
    _yuv.g = RGB2U(_rgb);
    _yuv.b = RGB2V(_rgb);

   return _yuv;
}

float YUV2R(float3 _yuv) {
   return dot(_yuv, float3(1, 0.00000, 1.13983));
}

float YUV2G(float3 _yuv) {
   return dot(_yuv, float3(1.0, -0.39465, -0.58060));
}

float YUV2B(float3 _yuv) {
    return dot(_yuv, float3(1.0, 2.03211, 0.00000));
}

float3 YUV2RGB(float3 _yuv) {
    float3 _rgb;
    _rgb.r = YUV2R(_yuv);
    _rgb.g = YUV2G(_yuv);
    _rgb.b = YUV2B(_yuv);

   return _rgb;
}

void OriginalMain() {
    
    float a_kernel[5];
    a_kernel[0] = 2.0; a_kernel[1] = 4.0; a_kernel[2] = 1.0; a_kernel[3] = 4.0; a_kernel[4] = 2.0; 
    
    int x = 0;
    float px = 0.0;
    
    
    float4 o = texture2D( _MainTex, v_vTexcoord );
    if( glslMod( floor(v_vTexcoord.y / f_screenHeight), 2.0 ) == 0.0 ) {
        o = texture2D( _MainTex, v_vTexcoord + float2(f_screenWidth*0.125, 0.0) );
    } else {
        o = texture2D( _MainTex, v_vTexcoord - float2(f_screenWidth*0.125, 0.0) );
    }
    
    float3 yuv = float3(0.0, 0.0, 0.0);
    
    for( x = -2; x <= 2; x++ ) {
        px = float(x) * f_screenWidth - f_screenWidth * 0.5;
        yuv.g += RGB2U( texture2D( _MainTex, v_vTexcoord + float2(px, 0.0) ).rgb ) * a_kernel[x + 2];
        yuv.b += RGB2V( texture2D( _MainTex, v_vTexcoord + float2(px, 0.0) ).rgb ) * a_kernel[x + 2];
    }
    
    yuv.r = RGB2Y(o.rgb);
    yuv.g /= 13.0;
    yuv.b /= 13.0;

    o.rgb = (o.rgb * (1.0 - f_bleeding)) + (YUV2RGB(yuv) * f_bleeding);
    gl_FragColor = o;
}


float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
