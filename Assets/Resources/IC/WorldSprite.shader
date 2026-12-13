Shader "InfinityCreating/WorldSprite"
{
    Properties { _MainTex ("Texture",2D)="white" {} _Color ("Tint",Color)=(1,1,1,1) }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;float4 _Color,_IcSpriteColor;float4x4 _IcLocalToClip;
            struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
            v2f vert(appdata v){v2f o;o.vertex=mul(_IcLocalToClip,v.vertex);o.uv=v.uv;o.color=v.color*_Color*_IcSpriteColor;return o;}
            float4 frag(v2f i):SV_Target{return tex2D(_MainTex,i.uv)*i.color;}
            ENDCG
        }
    }
}
