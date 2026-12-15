// Equations translated from the user-supplied original shader: shader_ram_main
Shader "InfinityCreatingPlayer/Native/shader_ram_main" {Properties {_MainTex ("_MainTex",2D)="white" {} samplerRandom ("samplerRandom",2D)="white" {}}
SubShader {Cull Off ZWrite Off ZTest Always Blend Off Pass {CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float4 _MainTex_TexelSize; float _MainTex_Point;
float4 samplerRandom_TexelSize; float samplerRandom_Point;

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








static const float blurSize = 4.0/512.0;

#define saturate(x) clamp(x,0.,1.)
#define lofi(x,d) (floor((x)/(d))*(d))
#define PI 3.1415927

uniform sampler2D samplerRandom;
uniform float time;
uniform float stime;
uniform float glitchAmp;

uniform float4 twist1;
uniform float4 twist2;
uniform float4 twist3;
uniform float4 twist4;

uniform float2 move;

uniform float3 tanm;
uniform float3 sinm;
uniform float3 cosm;

uniform float fish;

uniform float howGray;
uniform float vig;
uniform float bloom;


float fractSin( float x ) {
  return frac( 127.461 * sin( 228.671 * x ) );
}

float gray( float3 _i ) {
  return dot( _i, float3( 0.299, 0.587, 0.114 ) );
}

float2 doDeform( float2 uv ) {
  float2 sum = (float2)( 0.0 );
  float p = 1.0;
  if ( glitchAmp != 0.0 ) {
    [loop] for(int i=0;i<4; i ++ ) {
      p *= 0.4;
      float2 v = float2( 0.0, lofi( uv.y, 0.2 * p ) );
      float modOffset = fractSin( v.y );
      v.x = lofi( uv.x + modOffset, p ) - modOffset;
      float4 tex = texture2D( samplerRandom, frac( v + 0.1 * (time+stime) ) );
      sum += lerp( 1.0 - glitchAmp, 1.0, p ) < tex.z ? ( tex.xy - 0.5 ) * p : (float2)( 0.0 );
    }
  }
  return sum;
}


float2 Spiral( float2 p, float2 o, float a, float d)
{
    p.x=p.x-o.x;
    p.y=p.y-o.y;
	float maxdist = d;
    float r = length(p);
    float theta = lerp(glslAtan(p.y, p.x) + ((1.0/(r*r))*a*0.05), glslAtan(p.y, p.x), r/maxdist);
	
    float x = r * cos(theta);
    float y = r * sin(theta);
	
	if (r > maxdist)
	{
		x = p.x;
		y = p.y;
	}
	
    return float2(x+o.x, y+o.y);
}

void OriginalMain() {

	float2 uv = Spiral(Spiral(Spiral(Spiral(v_vTexcoord, 
					float2(twist1.x,1.0-twist1.y), twist1.z, twist1.a),
					float2(twist2.x,1.0-twist2.y), twist2.z, twist2.a),
					float2(twist3.x,1.0-twist3.y), twist3.z, twist3.a),
					float2(twist4.x,1.0-twist4.y), twist4.z, twist4.a);
					
  
	float2 deform = doDeform( uv );
  
	uv.x += sinm.x*(sin((8.0*(1.0-uv.y)*(1.0/sinm.y)) + sinm.z * PI * 2.0)*0.06);
	uv.y += cosm.x*(cos((8.0*uv.x*(1.0/cosm.y)) + cosm.z * PI * 2.0)*0.06);
	uv.x += tanm.x*(tan((8.0*(1.0-uv.y)*(1.0/tanm.y)) + tanm.z * PI * 2.0)*0.06);
	
	
	uv -= 0.5;
	uv *= 1.0 - fish / 2.0;

	float r = sqrt(dot(uv,uv));
	uv *= 1.0 + r * fish;
	uv += 0.5;
	
	uv += move;
  
	if( uv.x < 0.0 || uv.y < 0.0 ){
		discard;
	}

	float3 tex = float3(
		texture2D( _MainTex,  frac( uv + 0.6 * deform ) ).x,
		texture2D( _MainTex,  frac( uv + 0.8 * deform ) ).y,
		texture2D( _MainTex,  frac( uv +       deform ) ).z
	);
	
	
	float2 resolution = float2(320.0, 180.0);
	
	float2 fragCoord = uv * resolution;
	float3 col = tex;

	float len = length( fragCoord - resolution * 0.5 ) / resolution.x;
	col -= vig * float3( 0.1, 0.3, 0.3 ) * 10.0 * pow(max(len,0.0),2.0);

	
	col = lerp(
		col,
		float3(
		    smoothstep( 0.0, 1.0, col.x ),
		    smoothstep( 0.2, 0.8, col.y ),
		    smoothstep( -0.1, 1.1, col.z )
		),
		vig*0.2
	);

	float3 coli = lerp(
		col,
		(float3)(gray(col)),
		howGray
	);
	
	float4 sum = (float4)(0.0);
	if (bloom != 0.0){		
		sum += texture2D(_MainTex, float2(v_vTexcoord.x - 4.0*blurSize, v_vTexcoord.y)) * 0.05;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x - 3.0*blurSize, v_vTexcoord.y)) * 0.09;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x - 2.0*blurSize, v_vTexcoord.y)) * 0.12;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x - blurSize, v_vTexcoord.y)) * 0.15;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y)) * 0.16;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x + blurSize, v_vTexcoord.y)) * 0.15;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x + 2.0*blurSize, v_vTexcoord.y)) * 0.12;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x + 3.0*blurSize, v_vTexcoord.y)) * 0.09;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x + 4.0*blurSize, v_vTexcoord.y)) * 0.05;
	   
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y - 2.0*blurSize)) * 0.12;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y - blurSize)) * 0.15;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y)) * 0.16;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y + blurSize)) * 0.15;
		sum += texture2D(_MainTex, float2(v_vTexcoord.x, v_vTexcoord.y + 2.0*blurSize)) * 0.12;
	}

	gl_FragColor = (sum * bloom * .7) + float4( coli, 1.0 );
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
