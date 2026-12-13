Shader "VoidEternity/PixelCanvas"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _SrcBlend ("Source blend", Float) = 5 _DstBlend ("Destination blend", Float) = 10 }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _ClipRect;
            float4x4 _CanvasProjection;
            struct appdata { float4 vertex:POSITION; float2 origin:TEXCOORD0; float2 du:TEXCOORD1; float2 dv:TEXCOORD2; float2 uvOrigin:TEXCOORD3; float2 uvSize:TEXCOORD4; float2 mode:TEXCOORD5; float4 color:COLOR; };
            struct v2f { float4 vertex:SV_POSITION; nointerpolation float2 origin:TEXCOORD0; float2 pixel:TEXCOORD1; nointerpolation float4 inverse:TEXCOORD2; nointerpolation float4 uvRect:TEXCOORD3; nointerpolation float2 mode:TEXCOORD4; nointerpolation float4 color:COLOR; };
            v2f vert(appdata v)
            {
                v2f o;o.vertex=mul(_CanvasProjection,v.vertex);o.origin=v.origin;o.pixel=v.vertex.xy;o.inverse=float4(v.du,v.dv);o.uvRect=float4(v.uvOrigin,v.uvSize);o.mode=v.mode;o.color=v.color;return o;
            }
            float4 frag(v2f i):SV_Target
            {
                float2 samplePosition=i.mode.x>.5?i.pixel:floor(i.pixel)+.5;
                if(samplePosition.x<_ClipRect.x || samplePosition.y<_ClipRect.y || samplePosition.x>=_ClipRect.z || samplePosition.y>=_ClipRect.w)discard;
                float2 delta=samplePosition-i.origin;
                float2 local=float2(dot(delta,i.inverse.xy),dot(delta,i.inverse.zw));
                if(local.x<0 || local.y<0 || local.x>=1 || local.y>=1)discard;
                float2 uv=i.uvRect.xy+local*i.uvRect.zw;
                // Pixel layers use point samples even when the same jacket is
                // bilinear-filtered by a later high-resolution GUI command.
                if(i.mode.x<.5)uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*abs(_MainTex_TexelSize.xy);
                float4 texel=tex2D(_MainTex,uv);
                if(i.mode.y>.5)texel.rgb=1; // Unity dynamic fonts store coverage in alpha.
                return texel*i.color;
            }
            ENDCG
        }
    }
    Fallback Off
}
