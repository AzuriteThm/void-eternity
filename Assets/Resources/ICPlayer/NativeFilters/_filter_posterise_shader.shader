// Equations translated from the user-supplied original shader: _filter_posterise_shader
Shader "InfinityCreatingPlayer/Native/_filter_posterise_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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








uniform float gm_pPreMultiplyAlpha;
uniform float g_ColourLevels;

float3 yyround(float3 _vec)
{
	float3 outvec;
	outvec.r = frac(_vec.r) < 0.5 ? floor(_vec.r) : ceil(_vec.r);
	outvec.g = frac(_vec.g) < 0.5 ? floor(_vec.g) : ceil(_vec.g);
	outvec.b = frac(_vec.b) < 0.5 ? floor(_vec.b) : ceil(_vec.b);
	
	return outvec;
}

void OriginalMain()
{
	float4 texcol = texture2D( _MainTex, v_vTexcoord );
	if (gm_pPreMultiplyAlpha > 0.0)
	{
		texcol.a += 0.001;
		texcol.rgb /= texcol.a;
	}

	texcol *= g_ColourLevels;	
	texcol.rgb = yyround(texcol.rgb);
	texcol /= g_ColourLevels;
	

	if (gm_pPreMultiplyAlpha > 0.0)
	{		
		texcol.rgb *= texcol.a;
		texcol.a -= 0.001;
	}
		
    gl_FragColor = texcol;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
