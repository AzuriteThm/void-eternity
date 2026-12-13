Shader "InfinityCreatingPlayer/Native/white_cover" {
 Properties { _MainTex("Source",2D)="white" {} _Alpha("Alpha",Float)=0 }
 SubShader { Cull Off ZWrite Off ZTest Always Blend Off Pass { CGPROGRAM
 #pragma vertex vert_img
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex; float _Alpha;
 float4 frag(v2f_img i):SV_Target {float4 c=tex2D(_MainTex,i.uv);c.rgb=lerp(c.rgb,1,saturate(_Alpha));return c;}
 ENDCG } }
}
