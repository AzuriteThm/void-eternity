// Equations translated from the user-supplied original shader: sh_dracula_jpeg
Shader "InfinityCreatingPlayer/Native/sh_dracula_jpeg" {Properties {_MainTex ("_MainTex",2D)="white" {}}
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








uniform float artifactSize;
uniform float desaturate;
uniform float2 move;


float threshold(in float thr1, in float thr2 , in float val) {
     if (val < thr1) {return 0.0;}
     if (val > thr2) {return 1.0;}
     return val;
}


float avg_intensity(in float4 pix) {
    return (pix.r + pix.g + pix.b)/3.;
}

float4 get_pixel(in float2 coords, in float dx, in float dy) {
    return texture2D(_MainTex, coords + float2(dx, dy));
}



float IsEdge(in float2 coords){
    float dxtex = 1.0 / 512.0 ;
    float dytex = 1.0 / 512.0 ;
    float pix[9];
    int k = -1;
    float delta;

    
    for (int i=-1; i<2; i++) {
        for(int j=-1; j<2; j++) {
            k++;
            pix[k] = avg_intensity(get_pixel(coords,float(i)*dxtex,
                                                  float(j)*dytex));
        }
    }

    
    delta = (abs(pix[1]-pix[7])+
          abs(pix[5]-pix[3]) +
          abs(pix[0]-pix[8])+
          abs(pix[2]-pix[6])
           )/4.;

    return threshold(0.25,0.4,clamp(1.8*delta,0.0,1.0));
}

void OriginalMain()
{
    
    float2 textureCoordinates = v_vTexcoord;
    float dx = artifactSize * (1.0 / 2048.0);
    float dy = artifactSize * (1.0 / 2048.0);

    float xMin = dx * floor(textureCoordinates.x / dx);
    float xMax = dx * ceil(textureCoordinates.x / dx);
    float amt = (textureCoordinates.x - xMin) / max(xMax - xMin, dx);
	
	textureCoordinates += move;

    float4 col = texture2D(_MainTex, (float2)(textureCoordinates));

    
    float2 Coord = float2(dx * floor(textureCoordinates.x / dx), dy * floor(textureCoordinates.y / dy));
    float4 colComp = texture2D(_MainTex, Coord);

    
    float2 Coord2 = float2((dx / 8.0) * floor(textureCoordinates.x / (dx / 8.0)), (dy / 8.0) * floor(textureCoordinates.y / (dy / 8.0)));
    float4 colComp2 = texture2D(_MainTex, Coord2);

    float4 colFin = lerp(col, colComp, amt * 20.0);
    float4 contrast = colComp2 * 2.0;
	
	if( artifactSize > 0.0 ){
		colFin = lerp(colFin, colComp2, amt * .8);
	}else{
		colFin = col;
	}

    float luma = colFin.x * 0.3 + colFin.y * 0.59 + colFin.z * 0.11;
    float4 grayscale = float4(luma, luma, luma, 1.0);
    colFin = lerp(colFin, grayscale, desaturate);

    float edge = IsEdge(textureCoordinates);
    
    float4 edgeCol = float4(col.x * edge, col.y * edge, col.z * edge, 1.0);
    colFin = colFin + edgeCol * 1.0;
	
	
    gl_FragColor = v_vColour * colFin;
}

float4 frag(NativeFragment input):SV_Target {v_vTexcoord=input.uv;v_vColour=1;gl_FragColor=0;OriginalMain();return gl_FragColor;}

ENDCG
}}}
