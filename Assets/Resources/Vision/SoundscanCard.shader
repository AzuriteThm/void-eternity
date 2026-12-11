Shader "Vision/SoundscanCard"
{
    Properties { _MainTex("Card",2D)="white"{} _Backdrop("Backdrop",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_Backdrop;
            float4 _Region,_Tint;
            float _Opacity;
            float Encode(float v){return v<=.0031308?v*12.92:1.055*pow(max(v,0),1/2.4)-.055;}
            float Decode(float v){return v<=.04045?v/12.92:pow((v+.055)/1.055,2.4);}
            float4 frag(v2f_img i):SV_Target
            {
                float4 card=tex2D(_MainTex,i.uv);
                float2 p=_Region.xy+float2(i.uv.x,1-i.uv.y)*_Region.zw;
                float3 backdrop=tex2D(_Backdrop,float2(p.x/320,1-p.y/180)).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                card.rgb=float3(Encode(card.r),Encode(card.g),Encode(card.b));backdrop=float3(Encode(backdrop.r),Encode(backdrop.g),Encode(backdrop.b));
                #endif
                float3 color=lerp(backdrop,card.rgb*_Tint.rgb,card.a*_Opacity);
                #ifndef UNITY_COLORSPACE_GAMMA
                color=float3(Decode(color.r),Decode(color.g),Decode(color.b));
                #endif
                return float4(color,1);
            }
            ENDCG
        }
    }
}
