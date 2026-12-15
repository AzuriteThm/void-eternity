// Equations translated from the user-supplied original shader: _filter_colour_balance_shader
Shader "InfinityCreatingPlayer/Native/_filter_colour_balance_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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








uniform float3 g_ColourBalanceShadows;

uniform float3 g_ColourBalanceMidtones;

uniform float3 g_ColourBalanceHighlights;

void OriginalMain()
{
	
	float4 base_colour = v_vColour * texture2D(_MainTex, v_vTexcoord);
	
	
	static const float3 luma = float3(0.299, 0.587, 0.114);
	
	float luminosity = dot(base_colour.rgb, luma);
		
	
	float blend1 = smoothstep(0.3, 0.4, luminosity);
	float3 tones = lerp(g_ColourBalanceShadows, g_ColourBalanceMidtones, blend1);
	
	
	float blend2 = smoothstep(0.6, 0.7, luminosity);
	tones = lerp(tones, g_ColourBalanceHighlights, blend2);
	
	
	float3 colour = base_colour.rgb + base_colour.rgb * tones + max(tones, 0.0)/1.5;
	
	colour = clamp(colour, 0.0, 1.0);
	
	
	colour *= luminosity / dot(colour, luma);
	
	
    gl_FragColor = float4(colour, base_colour.a);
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
