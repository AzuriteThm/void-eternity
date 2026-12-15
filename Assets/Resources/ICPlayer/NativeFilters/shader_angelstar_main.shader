// Equations translated from the user-supplied original shader: shader_angelstar_main
Shader "InfinityCreatingPlayer/Native/shader_angelstar_main" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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






#define BARREL_ITER 10
#define BARREL_AMP 0.5
#define BARREL_DIFF 0.5

#define HUGE 9E16
#define PI 3.14159265
#define saturate(i) clamp(i,0.,1.)

static const float blurSize = 4.0/512.0;






uniform float uBarrelAmp;
uniform float uGrayAmp;
uniform float uVigAmp;
uniform float uFishAmp;
uniform float uHDistortAmp;
uniform float aberrationx;
uniform float aberrationy;
uniform float time;
uniform float bloom;



float gray( float3 rgb ) {
  return 0.299 * rgb.r + 0.587 * rgb.g + 0.114 * rgb.b;
}

float rand(float2 co){
    precise float d=dot(co.xy,float2(12.9898,78.233)); precise float n=sin(d)*43758.5453; return frac(n);
}

bool isValidUV( float2 v ) { return 0.0 < v.x && v.x < 1.0 && 0.0 < v.y && v.y < 1.0; }

float3 barrel( float amp, float2 uv ) {
	float corn = length( (float2)( 0.5 ) );
	float a = min( 3.0 * sqrt( amp ), corn * PI );
	float zoom = corn / ( tan( corn * a ) + corn );
	float2 p = saturate(
    ( uv + normalize( uv - 0.5 ) * tan( length( uv - 0.5 ) * a ) ) * zoom +
    0.5 * ( 1.0 - zoom )
  );
  
  
	
	float4 cola;
	if (aberrationx == 0.0 && aberrationy == 0.0)
	{
		cola = (float4)(texture2D( _MainTex, (p) ));
	}
	else
	{
		float r = texture2D( _MainTex, (float2(p.x+.02*aberrationx,p.y+.02*aberrationy)) ).r;
		float g = texture2D( _MainTex, (p)                                              ).g;
		float b = texture2D( _MainTex, (float2(p.x-.02*aberrationx,p.y-.02*aberrationy)) ).b;
		cola = float4(r, g, b, 1.0);
	}
  
	return cola.xyz;
}



void OriginalMain()
{
	float2 uv = v_vTexcoord;
	
	float2 resolution = float2(320.0, 180.0);
	
	
	uv.x = uv.x - (uHDistortAmp/2.0) + (rand(float2(v_vTexcoord.y, time)) * uHDistortAmp);
  
	
	uv -= 0.5;
	uv *= 1.0 - uFishAmp / 2.0;

	float r = sqrt(dot(uv,uv));
	uv *= 1.0 + r * uFishAmp;
	uv += 0.5;

	float2 res = resolution;
	uv = clamp( uv, 1.0 / res, (res - 1.0) / res );

	float3 tex = (float3)( 0.0 );
	
	float testBarrel = max(uBarrelAmp,0.0);
	
	
	for ( int i = 0; i < BARREL_ITER; i ++ ) {
		float fi = ( float( i ) + 0.5 ) / float( BARREL_ITER );
		float3 a = saturate( float3(
		    1.0 - 3.0 * abs( 1.0 / 6.0 - fi ),
		    1.0 - 3.0 * abs( 1.0 / 2.0 - fi ),
		    1.0 - 3.0 * abs( 5.0 / 6.0 - fi )
		) ) / float( BARREL_ITER ) * 4.0;
		float3 b = (float3)(1.0 / float(BARREL_ITER));
		tex += lerp(b, a, smoothstep(0.0, 0.2, testBarrel)) * barrel( BARREL_AMP * testBarrel + BARREL_DIFF * testBarrel * fi, uv );
	}
	
	
	float3 grayOut = (float3)(gray(tex.rgb));
	tex = lerp( tex, grayOut, uGrayAmp );
	
	
	float2 fragCoord = uv * resolution;
	float3 coli = tex.xyz;

	float len = length( fragCoord - resolution * 0.5 ) / resolution.x;
	coli -= uVigAmp * float3( 0.1, 0.3, 0.3 ) * len;

	
	coli = lerp(
		coli,
		float3(
		    smoothstep( 0.0, 1.0, coli.x ),
		    smoothstep( 0.2, 0.8, coli.y ),
		    smoothstep( -0.1, 1.1, coli.z )
		),
		uVigAmp
	);
	
    gl_FragColor = float4 (coli, 1.0);
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
