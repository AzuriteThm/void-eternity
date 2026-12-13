Shader "InfinityCreatingPlayer/Unraveling"
{
    Properties { _MainTex ("Application surface",2D)="black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _ShaderTime,_Gray,_Barrel,_HorizontalDistortion,_FishEye,_Vignette,_AberrationX,_AberrationY;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=float2(v.uv.x,1-v.uv.y);return o;}
            float3 sampleNative(float2 uv)
            {
                float3 rgb=tex2D(_MainTex,float2(uv.x,1-uv.y)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb=LinearToGammaSpace(rgb);
                #endif
                return rgb;
            }
            float3 barrel(float amp,float2 uv)
            {
                float corner=length(float2(.5,.5));float a=min(3*sqrt(amp),corner*3.14159265);
                float zoom=corner/(tan(corner*a)+corner);
                float2 delta=uv-.5;float len=length(delta);float2 direction=delta/max(len,.0000001);
                float2 p=saturate((uv+direction*tan(len*a))*zoom+.5*(1-zoom));
                float2 ab=.02*float2(_AberrationX,_AberrationY);
                return float3(sampleNative(p+ab).r,sampleNative(p).g,sampleNative(p-ab).b);
            }
            float4 frag(v2f i):SV_Target
            {
                float2 uv=i.uv;
                uv.x=uv.x-_HorizontalDistortion/2+frac(sin(dot(float2(i.uv.y,_ShaderTime),float2(12.9898,78.233)))*43758.5453)*_HorizontalDistortion;
                uv-=.5;uv*=1-_FishEye/2;uv*=1+length(uv)*_FishEye;uv+=.5;
                uv=clamp(uv,1/float2(320,180),(float2(320,180)-1)/float2(320,180));
                float3 tex=0;float amount=max(_Barrel,0);
                [unroll]for(int index=0;index<10;index++)
                {
                    float fi=(index+.5)/10;
                    float3 weights=saturate(1-3*abs(float3(1.0/6,.5,5.0/6)-fi))/10*4;
                    tex+=lerp(float3(.1,.1,.1),weights,smoothstep(0,.2,amount))*barrel(.5*amount+.5*amount*fi,uv);
                }
                tex=lerp(tex,dot(tex,float3(.299,.587,.114)).xxx,_Gray);
                tex-=_Vignette*float3(.1,.3,.3)*length(uv*float2(320,180)-float2(160,90))/320;
                tex=lerp(tex,float3(smoothstep(0,1,tex.r),smoothstep(.2,.8,tex.g),smoothstep(-.1,1.1,tex.b)),_Vignette);
                #ifndef UNITY_COLORSPACE_GAMMA
                tex=GammaToLinearSpace(tex);
                #endif
                return float4(tex,1);
            }
            ENDCG
        }
    }
}
