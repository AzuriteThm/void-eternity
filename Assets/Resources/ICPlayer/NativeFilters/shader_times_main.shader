// Equations translated from the user-supplied original shader: shader_times_main
Shader "InfinityCreatingPlayer/Native/shader_times_main" {Properties {_MainTex ("_MainTex",2D)="white" {} samplerRandom ("samplerRandom",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 samplerRandom_TexelSize; float samplerRandom_Point;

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








#define saturate(x) clamp(x,0.,1.)
#define lofi(x,d) (floor((x)/(d))*(d))

uniform sampler2D samplerRandom;
uniform float time;
uniform float uGlitchAmp;
uniform float UHnoise;

float fractSin( float x ) {
  return frac( 127.461 * sin( 228.671 * x ) );
}

float2 doDeform( float2 uv ) {
  float2 sum = (float2)( 0.0 );
  float p = 1.0;
  if ( uGlitchAmp != 0.0 ) {
    [loop] for(int i=0;i<4; i ++ ) {
      p *= 0.4;
      float2 v = float2( 0.0, lofi( uv.y, 0.2 * p ) );
      float modOffset = fractSin( v.y );
      v.x = lofi( uv.x + modOffset, p ) - modOffset;
      float4 tex = texture2D( samplerRandom, frac( v + 0.1 * time ) );
      sum += lerp( 1.0 - (uGlitchAmp*0.6), 1.0, p ) < tex.z ? ( tex.xy - 0.5 ) * p : (float2)( 0.0 );
    }
  }
  sum.x += 0.0 != UHnoise
    ? UHnoise * ( texture2D( samplerRandom, float2( uv.y, frac( 0.2 * time ) ) ).x - 0.5 )
    : 0.0;
  return sum;
}

void OriginalMain() {
  float2 uv = v_vTexcoord;
  float2 deform = doDeform( uv );
  float3 tex = float3(
    texture2D( _MainTex, ( frac( uv + 0.6 * deform ) ) ).x,
    texture2D( _MainTex, ( frac( uv + 0.8 * deform ) ) ).y,
    texture2D( _MainTex, ( frac( uv +       deform ) ) ).z
  );

  float3 col = tex;

  gl_FragColor = float4( col, 1.0 );
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
