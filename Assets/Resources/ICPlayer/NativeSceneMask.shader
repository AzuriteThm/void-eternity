Shader "InfinityCreatingPlayer/NativeSceneMask"
{
    Properties { _MainTex ("Scene", 2D) = "black" {} _MaskTex ("Mask", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _MaskTex;
            fixed4 frag(v2f_img i):SV_Target
            {
                fixed4 scene=tex2D(_MainTex,i.uv);
                fixed4 mask=tex2D(_MaskTex,i.uv);
                return fixed4(scene.rgb*mask.rgb,1);
            }
            ENDCG
        }
    }
}
