// Equations translated from the user-supplied original shader: _filter_large_blur_shader
Shader "InfinityCreatingPlayer/Native/_filter_large_blur_shader" {Properties {_MainTex ("_MainTex",2D)="white" {} g_NoiseTexture ("g_NoiseTexture",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 g_NoiseTexture_TexelSize; float g_NoiseTexture_Point;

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







uniform float2 gm_pSurfaceDimensions;

uniform sampler2D g_NoiseTexture;
uniform float2 g_NoiseTextureDimensions;
uniform float g_Radius;



#define NUM_SAMPLES	32

float2 noise2D(float2 _in)
{
	
	
	return texture2D( g_NoiseTexture, _in ).xy;
}

void OriginalMain()
{
	float2 noiseCoords;
	noiseCoords = frac((v_vTexcoord * gm_pSurfaceDimensions) / g_NoiseTextureDimensions);
		
	float4 accumcol = float4(0.0,0.0,0.0,0.0);
	
	for(int s = 0; s < NUM_SAMPLES; s++)
	{
		noiseCoords = noise2D(noiseCoords);		
		float2 sampleCoords = v_vTexcoord + (((noiseCoords - 0.5) * 4.0 * g_Radius) / gm_pSurfaceDimensions);		
		accumcol += texture2D( _MainTex, sampleCoords );
	}
	
	gl_FragColor = accumcol / float(NUM_SAMPLES);
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
