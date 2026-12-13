// Equations translated from the user-supplied original shader: _filter_colourise_shader
Shader "InfinityCreatingPlayer/Native/_filter_colourise_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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
uniform float gm_pPreMultiplyAlpha;
uniform float g_Intensity;
uniform float4 g_TintCol;

float YUVval(float4 _rgb)
{
	return dot(float3(0.299, 0.587, 0.114), _rgb.rgb);
}

void OriginalMain()
{
	
	float4 texcol = texture2D( _MainTex, v_vTexcoord);
	if (gm_pPreMultiplyAlpha > 0.0)
	{
		texcol.a += 0.001;
		texcol.rgb /= texcol.a;
	}
	
	float tintval = YUVval(g_TintCol);
	float texval = YUVval(texcol);
	
	float4 outcol;
	if (texval < tintval)
	{
		outcol = lerp(float4(0.0, 0.0, 0.0, 1.0), g_TintCol, texval / tintval);
	}
	else if (texval < 1.0)
	{
		outcol = lerp(g_TintCol, float4(1.0, 1.0, 1.0, 1.0), (texval - tintval) / (1.0 - tintval));
	}
	else
	{
		outcol = float4(1.0, 1.0, 1.0, 1.0);	
	}

	if (gm_pPreMultiplyAlpha > 0.0)
	{		
		outcol.rgb *= texcol.a;
		texcol.a -= 0.001;
	}
	
	outcol.a = texcol.a;	
	
	gl_FragColor = lerp(texcol, outcol, g_Intensity);
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
