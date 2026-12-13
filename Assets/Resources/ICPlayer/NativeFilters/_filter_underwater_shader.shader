// Equations translated from the user-supplied original shader: _filter_underwater_shader
Shader "InfinityCreatingPlayer/Native/_filter_underwater_shader" {Properties {_MainTex ("_MainTex",2D)="white" {} g_DistortTexture ("g_DistortTexture",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 g_DistortTexture_TexelSize; float g_DistortTexture_Point;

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
uniform float gm_pPreMultiplyAlpha;
uniform float2 gm_pSurfaceTexelSize;
uniform float2 gm_pCamOffset;
uniform float gm_pTime;

uniform sampler2D g_DistortTexture;

uniform float2 g_DistortTextureTexelSize;
uniform float g_Distort1Speed;
uniform float g_Distort2Speed;
uniform float2 g_Distort1Scale;
uniform float2 g_Distort2Scale;
uniform float g_Distort1Amount;
uniform float g_Distort2Amount;
uniform float g_ChromaSpreadAmount;
uniform float g_CamOffsetScale;
uniform float4 g_GlintCol;
uniform float4 g_TintCol;
uniform float4 g_AddCol;

void OriginalMain()
{
	
	float2 rcpDistort1Scale = float2(1.0 / g_Distort1Scale.x, 1.0 / g_Distort1Scale.y);
	float2 rcpDistort2Scale = float2(1.0 / g_Distort2Scale.x, 1.0 / g_Distort2Scale.y);
	
	float2 noise1coord = ((v_vTexcoord * gm_pSurfaceDimensions) * g_DistortTextureTexelSize) * rcpDistort1Scale;
	float2 noise2coord = ((v_vTexcoord * gm_pSurfaceDimensions) * g_DistortTextureTexelSize) * rcpDistort2Scale;	
	noise1coord.y += g_Distort1Speed;
	noise2coord.y += g_Distort2Speed;	
	
	noise1coord += (gm_pCamOffset * g_DistortTextureTexelSize) * rcpDistort1Scale * g_CamOffsetScale;	
	noise2coord += (gm_pCamOffset * g_DistortTextureTexelSize) * rcpDistort2Scale * g_CamOffsetScale;
	
	float4 noise1col = texture2D( g_DistortTexture, noise1coord );
	float4 noise2col = texture2D( g_DistortTexture, noise2coord );	
	noise1col -= 0.5;
	noise2col -= 0.5;	
	
	float4 blendednoisecol = (noise1col * g_Distort1Amount) + (noise2col * g_Distort2Amount);	
	
	float4 tempcol = blendednoisecol / ((g_Distort1Amount + g_Distort2Amount) * 0.5);	
	float colscale = dot(tempcol.rg, tempcol.rg);
	colscale *= 0.70711;
	colscale *= colscale;
	colscale *= colscale;	
	
	float2 sampleoffset = blendednoisecol.xy * gm_pSurfaceTexelSize;
	float2 sampleoffset_r = sampleoffset * (1.0 + g_ChromaSpreadAmount);
	float2 sampleoffset_g = sampleoffset * (1.0 + (g_ChromaSpreadAmount * 0.5));
	float2 sampleoffset_b = sampleoffset * 1.0;
	
	float4 wobbledcol;
	wobbledcol.r = texture2D( _MainTex, v_vTexcoord + sampleoffset_r ).r;
	wobbledcol.g = texture2D( _MainTex, v_vTexcoord + sampleoffset_g ).g;
	wobbledcol.b = texture2D( _MainTex, v_vTexcoord + sampleoffset_b ).b;
	wobbledcol.a = texture2D( _MainTex, v_vTexcoord + sampleoffset_r ).a;

	float colmul = 1.0;
	if (gm_pPreMultiplyAlpha > 0.0)
	{
		colmul = wobbledcol.a;
	}
	
	wobbledcol.rgb += float3(colscale, colscale, colscale) * (g_GlintCol.rgb * colmul);
	wobbledcol.rgb *= g_TintCol.rgb;
	wobbledcol.rgb += (g_AddCol.rgb * colmul);
	    
	gl_FragColor = v_vColour * wobbledcol;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
