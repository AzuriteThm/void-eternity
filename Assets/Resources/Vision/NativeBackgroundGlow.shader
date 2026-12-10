Shader "Vision/NativeBackgroundGlow"
{
    Properties { _MainTex("Background",2D)="black"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_Stage1,_Stage2,_Stage3,_Stage4,_Stage5;
        float4 _NativeTexel;
        float _GlowRadius,_GlowEnabled;
        #define VISION_GLOW_SAMPLE(uv) tex2D(_MainTex,uv)
        #include "NativeGlowKernel.cginc"
        float4 Blur(v2f_img input):SV_Target
        {
            return VisionDiskGlow(input.uv,_NativeTexel.xy,_GlowRadius);
        }
        float4 Display(v2f_img input):SV_Target
        {
            float3 color=tex2D(_MainTex,input.uv).rgb;
            if(_GlowEnabled>.5)
                color+=.5*(tex2D(_Stage1,input.uv).rgb+tex2D(_Stage2,input.uv).rgb+
                    tex2D(_Stage3,input.uv).rgb+tex2D(_Stage4,input.uv).rgb+tex2D(_Stage5,input.uv).rgb);
            color=saturate(color);
            #ifndef UNITY_COLORSPACE_GAMMA
            color=GammaToLinearSpace(color);
            #endif
            return float4(color,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Blur
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Display
            ENDCG
        }
    }
}
