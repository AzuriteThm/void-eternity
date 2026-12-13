// Equations translated from the user-supplied original shader: _filter_edgedetect_shader
Shader "InfinityCreatingPlayer/Native/_filter_edgedetect_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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
uniform float g_Threshold;

void OriginalMain()
{
	float2 fragcoord = v_vTexcoord;
	fragcoord.x = floor(fragcoord.x) + 0.5;
	fragcoord.y = floor(fragcoord.y) + 0.5;
	
	float4 texcol = texture2D( _MainTex, fragcoord / v_vColour.xy);
	float4 texcol_right = texture2D( _MainTex, float2(fragcoord.x + 1.0, fragcoord.y) / v_vColour.xy );
	float4 texcol_down = texture2D( _MainTex, float2(fragcoord.x, fragcoord.y + 1.0) / v_vColour.xy );

	float4 diffx = abs(texcol_right - texcol);
	float4 diffy = abs(texcol_down - texcol);	
	diffx -= g_Threshold;
	diffy -= g_Threshold;
	diffx *= 1.0 / (1.0 - g_Threshold);
	diffy *= 1.0 / (1.0 - g_Threshold);
	
	float4 outcol = max(diffx, diffy);

	if (gm_pPreMultiplyAlpha > 0.0)
	{
		outcol.a = max(outcol.a, max(outcol.r, max(outcol.g, outcol.b)));
	}
	else
	{
		outcol.a = 1.0;
	}
	
	gl_FragColor = outcol;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
