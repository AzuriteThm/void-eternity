// Equations translated from the user-supplied original shader: sh_dracula_glitch
Shader "InfinityCreatingPlayer/Native/sh_dracula_glitch" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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








uniform	float segments; 
uniform	float colorSegments; 
uniform	float noSegment; 
uniform	float maxShift; 
uniform	float seed; 
uniform float coloring; 

float rand(float2 co){
    precise float d=dot(co.xy,float2(12.9898,78.233)); precise float n=sin(d)*43758.5453; return frac(n);
}

void OriginalMain()
{
	float2 textureCoord = v_vTexcoord;
	
	float4 color = texture2D(_MainTex, textureCoord.xy);

	float segmentSize = 1.0 / segments;
	float curSegment = floor(textureCoord.y / segmentSize + 0.5) * segmentSize;
	curSegment = curSegment + sin(curSegment * 20.0);
	float random = rand(float2(seed, curSegment));

	if (random > noSegment)
	{
		float2 coord = float2(textureCoord.x + clamp(random * 2.0 - 1.0, -maxShift, maxShift), textureCoord.y);
		if (coord.x > 1.0) coord.x -= floor(coord.x);
		else if (coord.x < 0.0) coord.x = 1.0 - abs(coord.x);
		color = texture2D(_MainTex, coord);

		float colorSegmentSize = 1.0 / colorSegments;
		float curColorSegmentX = floor(textureCoord.x * 5.0 + 0.5) / 5.0;
		float curColorSegmentY = floor(textureCoord.y * (colorSegmentSize * 3.0) + 0.5) / (colorSegmentSize * 3.0);

		float curColorSegment = floor(textureCoord.y + (rand(float2(seed, curColorSegmentX + curColorSegmentY))) * 0.5 / colorSegmentSize + 0.5) * colorSegmentSize;
		float colorRandom = rand(float2(seed, curColorSegment));

		if(rand(float2(seed, curColorSegmentX + curColorSegmentY)) > 0.05){
			
			if(colorRandom < 0.2) color.x -= colorRandom * 5.0 * coloring;
			else if(colorRandom >= 0.1 && colorRandom < 0.2) color.yz *= colorRandom * 2.5 * coloring;
			else if(colorRandom >= 0.2 && colorRandom < 0.3) color.xy -= colorRandom * 2.5 * coloring;
			else if(colorRandom >= 0.3 && colorRandom < 0.4) color.xz /= colorRandom * 1.25 * coloring;
			else if(colorRandom >= 0.4 && colorRandom < 0.5) color.yz -= colorRandom * 1.25 * coloring;
			else if(colorRandom >= 0.5 && colorRandom < 0.6) color.xy += colorRandom * 0.625 * coloring;
			else if(colorRandom >= 0.6 && colorRandom < 0.7) color.xy -= colorRandom * 0.625 * coloring;
			else if(colorRandom >= 0.7 && colorRandom < 0.8) color.xz -= colorRandom * coloring;
			else if(colorRandom >= 0.8 && colorRandom < 0.9) color.yz -= colorRandom * coloring;
			else if(colorRandom >= 0.9) color.xyz += colorRandom * coloring;
		}
	}

	
	float curColorSegmentX = floor(textureCoord.x * 100.0 + 0.5) / 100.0;
	float curColorSegmentY = floor(textureCoord.y * 100.0 + 0.5) / 100.0;
	float colorRandom = rand(float2(seed, curColorSegmentX  * curColorSegmentY));

	if(colorRandom > 0.09 && colorRandom < 0.1) color.xyz -= 0.03;
	else if(colorRandom >= 0.29 && colorRandom < 0.3) color.xyz *= 0.95;
	else if(colorRandom >= 0.499 && colorRandom < 0.5) color.xyz = 1.0 - color.xyz;
	else if(colorRandom >= 0.69 && colorRandom < 0.7) color.xyz *= 1.05;
	else if(colorRandom >= 0.899 && colorRandom < 0.9) color.xyz += color.xyz;
	
    gl_FragColor = v_vColour * color;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
