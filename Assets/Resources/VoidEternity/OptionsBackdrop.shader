Shader "VoidEternity/OptionsBackdrop"
{
    Properties { _MainTex ("Surface",2D)="black" {} _Noise ("Original noise",2D)="gray" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_Noise;
        float4 _MainTex_TexelSize,_Noise_TexelSize;
        float _Seconds;
        float4 Base(v2f_img i):SV_Target
        {
            float2 pixel=float2(i.uv.x,1-i.uv.y)*float2(320,180);
            float4 c=tex2D(_MainTex,float2(pixel.x/1000,1-pixel.y/750));
            return float4(c.rgb*float3(178.0/255,0,1),1);
        }
        float4 Underwater(v2f_img i):SV_Target
        {
            // scene_options / Background: original _filter_underwater parameters.
            float2 uv=float2(i.uv.x,1-i.uv.y);
            float2 p=uv*float2(320,180)*abs(_Noise_TexelSize.xy)/35;
            float2 a=p+float2(0,_Seconds*.024),b=p+float2(0,_Seconds*.025);
            float2 n1=tex2D(_Noise,float2(a.x,1-a.y)).rg-.5;
            float2 n2=tex2D(_Noise,float2(b.x,1-b.y)).rg-.5;
            float2 offset=(n1*23+n2*18)/float2(320,180);offset.y=-offset.y;
            return float4(tex2D(_MainTex,i.uv+offset*8.5).r,tex2D(_MainTex,i.uv+offset*4.75).g,tex2D(_MainTex,i.uv+offset).b,1);
        }
        ENDCG
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Base
        ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Underwater
        ENDCG }
    }
}
