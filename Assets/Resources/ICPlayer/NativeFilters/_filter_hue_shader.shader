// Equations translated from the user-supplied original shader: _filter_hue_shader
Shader "InfinityCreatingPlayer/Native/_filter_hue_shader" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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








uniform float g_HueShift;

uniform float g_HueSaturation;


#define TAU 6.283185



float3 hue(float3 col, float ang, float sat)
{
	
	static const float3x3 RGBtoYIQ = float3x3(0.299,  0.587,  0.114,
							   0.596, -0.275, -0.321,
							   0.212, -0.523,  0.311);
	
	static const float3x3 YIQtoRGB = float3x3(1.0,  0.956,  0.621,
							   1.0, -0.272, -0.647,
							   1.0, -1.107,  1.704);
	
	float3 YIQ = mul(RGBtoYIQ,col);
	
	YIQ.yz = mul(float2x2(cos(ang), -sin(ang), sin(ang), cos(ang)),YIQ.yz)*sat;
	
	
    return mul(YIQtoRGB,YIQ);
}

void OriginalMain()
{
	
	float4 colour = texture2D(_MainTex, v_vTexcoord);
	
	
	colour.rgb = hue(colour.rgb, g_HueShift * TAU, g_HueSaturation);
	
	
	gl_FragColor = v_vColour * colour;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
