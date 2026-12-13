Shader "InfinityCreatingPlayer/Marenol"
{
    Properties { _MainTex ("Application surface",2D)="black" {} _NoiseTex ("sp_noise2",2D)="gray" {} }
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
            // Original shader_marenol_main: daikyi & fms_cat, modified by TaroNuke.
            sampler2D _MainTex,_NoiseTex;
            float4 _NoiseTex_TexelSize;
            float _ShaderTime,_GlitchOffset,_Glitch,_FishEye;
            float2 _Move;
            float3 _Sin,_Cos,_Tan;
            float4 _Twist1,_Twist2,_Twist3,_Twist4;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;};
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
            v2f vert(appdata v){v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=float2(v.uv.x,1-v.uv.y);return o;}
            float3 sampleNative(float2 uv){return tex2D(_MainTex,float2(uv.x,1-uv.y)).rgb;}
            float2 spiral(float2 offset,float4 twist)
            {
                float2 origin=float2(twist.x,1-twist.y);
                offset-=origin;float radius=length(offset);
                float angle=atan2(offset.y,offset.x);
                angle=lerp(angle+(1/max(radius*radius,1e-12))*twist.z*.05,angle,radius/twist.w);
                float2 result=radius*float2(cos(angle),sin(angle));
                if(radius>twist.w)result=offset;
                return result+origin;
            }
            float2 deform(float2 uv)
            {
                float2 sum=0;float p=1;
                if(_Glitch!=0)
                {
                    // Match the original compiled shader's float recurrence.
                    // Unrolling constant-folds p and changes the sine-hash cells.
                    [loop]for(int i=0;i<4;i++)
                    {
                        p*=.4;
                        float2 v=float2(0,floor(uv.y/(.2*p))*(.2*p));
                        float offset=frac(127.461*sin(228.671*v.y));
                        v.x=floor((uv.x+offset)/p)*p-offset;
                        float2 noiseUv=frac(v+.1*(_ShaderTime+_GlitchOffset));
                        // At the chart's large offsets UVs often land exactly
                        // on texel boundaries. Select the original top-down row
                        // before flipping Unity's image coordinates.
                        float noiseY=1-(floor(noiseUv.y*_NoiseTex_TexelSize.w)+.5)*_NoiseTex_TexelSize.y;
                        float4 noise=tex2D(_NoiseTex,float2(noiseUv.x,noiseY));
                        sum+=lerp(1-_Glitch,1,p)<noise.z?(noise.xy-.5)*p:float2(0,0);
                    }
                }
                return sum;
            }
            float4 frag(v2f input):SV_Target
            {
                float2 uv=spiral(spiral(spiral(spiral(input.uv,_Twist1),_Twist2),_Twist3),_Twist4);
                float2 displacement=deform(uv);
                uv.x+=_Sin.x*sin(8*(1-uv.y)*(1/_Sin.y)+_Sin.z*3.1415927*2)*.06;
                uv.y+=_Cos.x*cos(8*uv.x*(1/_Cos.y)+_Cos.z*3.1415927*2)*.06;
                uv.x+=_Tan.x*tan(8*(1-uv.y)*(1/_Tan.y)+_Tan.z*3.1415927*2)*.06;
                uv-=.5;uv*=1-_FishEye/2;uv*=1+length(uv)*_FishEye;uv+=.5;
                uv+=_Move;
                clip(min(uv.x,uv.y));
                float3 rgb=float3(sampleNative(frac(uv+.6*displacement)).r,
                    sampleNative(frac(uv+.8*displacement)).g,
                    sampleNative(frac(uv+displacement)).b);
                return float4(rgb,1);
            }
            ENDCG
        }
    }
}
