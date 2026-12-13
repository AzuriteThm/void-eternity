// Equations translated from the user-supplied original shader: _filter_whitenoise_shader
Shader "InfinityCreatingPlayer/Native/_filter_whitenoise_shader" {Properties {_MainTex ("_MainTex",2D)="white" {} g_WhiteNoiseTexture ("g_WhiteNoiseTexture",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 g_WhiteNoiseTexture_TexelSize; float g_WhiteNoiseTexture_Point;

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








uniform float gm_pTime;

uniform float2 gm_pSurfaceDimensions;


uniform float g_WhiteNoiseIntensity;

uniform float g_WhiteNoiseAnimation;


uniform sampler2D g_WhiteNoiseTexture;

uniform float2 g_WhiteNoiseTextureTexelSize;

#define TAU 6.283185307

void OriginalMain()
{
	
	float4 base_colour = texture2D(_MainTex, v_vTexcoord);

	
	float time = g_WhiteNoiseAnimation;

	
	float2 pixel = floor(v_vTexcoord * gm_pSurfaceDimensions + time) + 0.5;
	
	float2 noise_coord = pixel * g_WhiteNoiseTextureTexelSize;
	
	float noise = texture2D(g_WhiteNoiseTexture, noise_coord).r;
	
	noise = frac(sin(noise*94.3 + dot(pixel,float2(0.063,0.127)) + (time * TAU))*5945.);

	
	float4 colour = base_colour;
	
	colour.rgb = colour.rgb + (noise - colour.rgb) * colour.a * g_WhiteNoiseIntensity;

	gl_FragColor = v_vColour * colour;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
