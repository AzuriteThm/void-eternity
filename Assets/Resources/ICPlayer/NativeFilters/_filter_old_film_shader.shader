// Equations translated from the user-supplied original shader: _filter_old_film_shader
Shader "InfinityCreatingPlayer/Native/_filter_old_film_shader" {Properties {_MainTex ("_MainTex",2D)="white" {} g_OldFilmTexture ("g_OldFilmTexture",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 g_OldFilmTexture_TexelSize; float g_OldFilmTexture_Point;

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

uniform float2 gm_pSurfaceTexelSize;


uniform float g_OldFilmFlickerIntensity;

uniform float g_OldFilmFlickerSpeed;

uniform float g_OldFilmJitterIntensity;

uniform float g_OldFilmSaturation;

uniform float g_OldFilmSpeckIntensity;

uniform float g_OldFilmBarScale;

uniform float g_OldFilmBarSpeed;

uniform float g_OldFilmBarFrequency;

uniform float g_OldFilmRingScale;

uniform float g_OldFilmRingSharpness;

uniform float g_OldFilmRingIntensity;


uniform sampler2D g_OldFilmTexture;

uniform float2 g_OldFilmTextureTexelSize;


float4 noise_sample(float2 p)
{
	float2 f = floor(p);
	float2 s = p-f;
	
	s *= s*(3.0-s*2.0);

	return texture2D(g_OldFilmTexture, (f+s+0.5) * g_OldFilmTextureTexelSize);
}

float noise_fractal(in float2 p)
{
	
	float2x2 trans = float2x2(-0.7373688, -0.6754904, 0.6754904, -0.7373688) * 2.5;

	
	float total = 0.0;
	
	for(int i = 0; i<3; i++)
	{
		p = mul(trans,p);
		total += noise_sample(p+gm_pTime*9.)[i];
	}
	
	return total;
}
void OriginalMain()
{
	
	float2 offset_coord = v_vTexcoord * 0.1 + g_OldFilmFlickerSpeed;
	
	float3 offset = noise_sample(offset_coord).rgb - 0.5;
	
	float flicker = offset.b * g_OldFilmFlickerIntensity;

	
	float2 coord = v_vTexcoord + offset.xy * g_OldFilmJitterIntensity * gm_pSurfaceTexelSize;
	
	float4 base_colour = texture2D(_MainTex, coord);

	
	float2 pixel = coord * gm_pSurfaceDimensions;

	
	float2 noise_coord = pixel * g_OldFilmTextureTexelSize;

	
	float2 speck_coord = noise_coord*0.7;

	
	float noise = noise_fractal(speck_coord);
	
	float speck = clamp((noise - g_OldFilmSpeckIntensity) * 4.0, 0.0, 1.0);

	
	float2 bar_coord = noise_coord.x*float2(5,2)/g_OldFilmBarScale + noise_coord.y*float2(0,6e-3);
	
	bar_coord += float2(-2e2,5e2)*g_OldFilmBarSpeed;
	
	float bar = max(1.0 - exp(0.5 - noise - noise_sample(bar_coord).b*g_OldFilmBarFrequency),0.0);

	
	float2 ring_coord = noise_coord / g_OldFilmRingScale * float2(0.1, 0.06);
	
	float ring = noise_fractal(ring_coord) + noise*0.03;
	
	float bias = noise_sample(ring_coord + offset.xy*9.0).r * 20.0 - 2.0;
	
	ring = clamp(abs(ring-2.0) * g_OldFilmRingSharpness + bias, 1.0-g_OldFilmRingIntensity, 1.0);

	
	float light = speck * ring * bar + flicker;

	
	float gray = dot(base_colour.rgb, float3(0.299, 0.587, 0.114));

	
	float4 colour = base_colour;
	
	colour.rgb = (gray + (colour.rgb - gray) * g_OldFilmSaturation) * light;
	
	gl_FragColor = v_vColour * colour;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
