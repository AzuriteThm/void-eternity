// Rebuilt from Xor / GameMaker Boxes Background and Stripes Background math.
Shader "Vision/SoundscanBackdrop"
{
    Properties { _MainTex("Source",2D)="white"{} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        float4 _Palette0,_Palette1,_Palette2;
        float _Seconds,_Phase,_PaletteMode;
        float3 Palette(float uv)
        {
            float v=frac(uv)*3-.5,lo=floor(v),f=round(frac(v)*256)/256;
            int a=(int)(lo+3)%3,b=(a+1)%3;
            float3 ca=a==0?_Palette0.rgb:a==1?_Palette1.rgb:_Palette2.rgb;
            float3 cb=b==0?_Palette0.rgb:b==1?_Palette1.rgb:_Palette2.rgb;
            return lerp(ca,cb,f);
        }
        float2 Pixel(v2f_img i) {return float2(i.uv.x,1-i.uv.y)*float2(320,180);}
        float4 Boxes(v2f_img i):SV_Target
        {
            float2 coord=Pixel(i)/6,cell=floor(coord);float3 color=1;const float edge=1/.664/6;
            [unroll]for(int x=-1;x<=1;x++)[unroll]for(int y=-1;y<=1;y++)
            {
                float2 current=cell+float2(x,y),h=current+1;
                float4 random=frac(sin(h.x*float4(45,61,53,50)-h.y*float4(52,63,42,59))*394);
                float angle=lerp(5,-5,random.x)*_Seconds;
                float2 v=cos(float2(-angle,-angle+1.570796));
                float2 wave=sin(_Phase+current.yx+cos(float2(current.x*.78-current.y*.11,current.x*.07+current.y*.89)))*.7+.5;
                float2 delta=coord-current-wave;
                float2 rotated=float2(delta.x*v.x+delta.y*v.y,-delta.x*v.y+delta.y*v.x);
                float size=random.y*.5;
                float2 square=max(abs(rotated)-size-edge,0);
                float alpha=saturate(1-length(square)*6*.664);
                color=lerp(color,Palette((floor(random.z*5)+.5)/5),alpha);
            }
            return float4(color,1);
        }
        float Wave(float p) {return sin(p+_Phase+.6*cos(p*.91-_Phase))*.5;}
        float4 Composite(v2f_img i):SV_Target
        {
            float2 pixel=Pixel(i),dir=float2(cos(radians(24)),-sin(radians(24)));
            float p=dot(pixel,dir/9)+cos(dot(pixel,float2(dir.y,-dir.x))*3.1415/120)*25;
            float w=Wave(p),d=2/abs(w-Wave(p+1.0/9)-1.0/9);
            float stripe=floor(p+w)+saturate((frac(p+w)-.5)*d+.5)+.5;
            const float alpha=145.0/255;
            // Filter the premultiplied stripe surface, then composite it above
            // the independently rotating/displaced boxes in source RGBA8.
            float3 foreground=round(saturate(alpha*(1-alpha)+Palette(stripe/5)*alpha)*255)/255;
            float3 color=saturate(foreground+tex2D(_MainTex,i.uv).rgb*(1-alpha));
            if(_PaletteMode>.5)
            {
                float luma=dot(color,float3(.299,.587,.114));
                if(_PaletteMode<1.5)color=luma;
                else color=luma<.299?float3(luma/.299,0,0):lerp(float3(1,0,0),1,(luma-.299)/.701);
                color=saturate(color-.6);
            }
            #ifndef UNITY_COLORSPACE_GAMMA
            color=GammaToLinearSpace(color);
            #endif
            return float4(color,1);
        }
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Boxes
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Composite
            ENDCG
        }
    }
}
