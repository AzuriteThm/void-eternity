// Translated from the original OLDTV filter by Vortex Game Studios.
Shader "InfinityCreatingPlayer/Native/sh_OLDTVFilter_Tube" {Properties {_MainTex ("_MainTex",2D)="white" {} t_texMask ("t_texMask",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
float glslMod(float x,float y){return x-y*floor(x/y);}
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 t_texMask_TexelSize; float t_texMask_Point;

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






















uniform sampler2D t_texMask;
uniform float f_magnetudeTube;



float2 radialDistortion(float2 uv) {
    float2 cc = uv - 0.5;
    float dt = dot(cc, cc) * f_magnetudeTube;
    dt -= 0.2 * f_magnetudeTube;
    return uv + cc * (1.0 + dt) * dt;
}

void OriginalMain() {
    float4 o;
    float2 uv;
    
    
    if( f_magnetudeTube > 0.0 ) {
        uv = radialDistortion( v_vTexcoord );
        if( uv.x < 0.0025 || uv.x > 0.9975 || uv.y < 0.0025 || uv.y > 0.9975 ) {
            gl_FragColor = float4(0.0, 0.0, 0.0, 1.0);
            return;
        }
    } else {
        uv = v_vTexcoord;
    }
    
    o = texture2D( _MainTex, uv );
 
    
    o.rgb *= texture2D( t_texMask, uv ).rgb;
    gl_FragColor = o;
}


float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
