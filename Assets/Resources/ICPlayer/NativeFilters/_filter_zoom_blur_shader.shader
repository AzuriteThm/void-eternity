// Equations translated from the user-supplied original shader: _filter_zoom_blur_shader
Shader "InfinityCreatingPlayer/Native/_filter_zoom_blur_shader" {Properties {_MainTex ("_MainTex",2D)="white" {} g_ZoomBlurTexture ("g_ZoomBlurTexture",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 g_ZoomBlurTexture_TexelSize; float g_ZoomBlurTexture_Point;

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








uniform float2 gm_pSurfaceTexelSize;

uniform float2 gm_pSurfaceDimensions;


uniform float2  g_ZoomBlurCenter;

uniform float g_ZoomBlurIntensity;

uniform float g_ZoomBlurFocusRadius;


uniform sampler2D g_ZoomBlurTexture;

uniform float2 g_ZoomBlurTextureTexelSize;


#define FADE 0.5

#define SAMPLES 64


#define STEP_SIZE 0.015625

void OriginalMain()
{
	
	float4 samples_total = float4(0.0, 0.0, 0.0, 0.0);
	
	float weights_total = 0.0;
	
	
	float2 pixel_coord = v_vTexcoord * gm_pSurfaceDimensions;
	
	float2 pixel_center = g_ZoomBlurCenter * gm_pSurfaceDimensions;
	
	
	float2 noise_texcoord = pixel_coord * g_ZoomBlurTextureTexelSize;
	
	float noise = texture2D(g_ZoomBlurTexture, noise_texcoord).r;
	
	
	float step_size = g_ZoomBlurIntensity * STEP_SIZE;
	
	float focus_dist = length(pixel_coord - pixel_center);
	
	step_size *= smoothstep(0.0, g_ZoomBlurFocusRadius, focus_dist);
	
	
	float pos = noise * step_size;
	
	float fade = noise * STEP_SIZE;
	
	
	for(int i = 0; i < SAMPLES; i++)
	{
		
		float2 sample_texcoord = lerp(v_vTexcoord, g_ZoomBlurCenter, pos);
		
		float4 nativeSampleValue = texture2D(_MainTex, sample_texcoord);
		nativeSampleValue *= nativeSampleValue;
		
		float weight = 1.0 - fade * fade * FADE;
		
		
		samples_total += nativeSampleValue * weight;
		weights_total += weight;
		
		
		pos += step_size;
		
		fade += STEP_SIZE;
	}
	
	float4 blur_colour = sqrt(samples_total / weights_total);
	
	gl_FragColor = v_vColour * blur_colour;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
