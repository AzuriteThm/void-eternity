// Equations translated from the user-supplied original shader: _filter_twirl_distort_shader
Shader "InfinityCreatingPlayer/Native/_filter_twirl_distort_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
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







uniform float2 gm_pSurfaceDimensions;

uniform float g_DistortAngle;
uniform float g_DistortRadius;
uniform float2 g_DistortOffset;

void OriginalMain()
{
	float2 distortCentre = float2(0.5, 0.5) + g_DistortOffset;
	float2 vectocentre = distortCentre - v_vTexcoord;
	
	float disttocentre = length(vectocentre);
	disttocentre /= g_DistortRadius;
	
	float blendratio = 1.0 - (disttocentre * 2.0);
	blendratio = clamp(blendratio, 0.0, 1.0);	
	blendratio = smoothstep(0.0, 1.0, blendratio);
	float powscale = clamp(g_DistortRadius, 1.0, 16.0);	
	blendratio = pow(blendratio, powscale);
		
	float rotangle = g_DistortAngle * blendratio;
	rotangle = (rotangle / 180.0) * 3.14159;
	float sinrot = sin(rotangle);
	float cosrot = cos(rotangle);
	
	float2 transCoord = v_vTexcoord - distortCentre;
	transCoord = float2((transCoord.x * cosrot) + (transCoord.y * sinrot),
					 (transCoord.x * -sinrot) + (transCoord.y * cosrot));
	transCoord = transCoord + distortCentre;	
	
	float4 texcol = texture2D(_MainTex, transCoord);	
	
	gl_FragColor = texcol;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
