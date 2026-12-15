using System;
using System.IO;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeFilterStack
    {
        BitmapFont windowFont;
        Material WindowPaint
        {
            get
            {
                const string key="@window-paint";
                if(!materials.TryGetValue(key,out var material))materials[key]=material=new Material(Resources.Load<Shader>("ICPlayer/NativeScenePaint"));
                return material;
            }
        }
        void WindowImage(Texture texture,Rect rect,Color color)
        {if(texture!=null)Graphics.DrawTexture(rect,texture,new Rect(0,0,1,1),0,0,0,0,color,WindowPaint);}
        void WindowText(string text,float x,float y,float scale,Color color)
        {
            if(windowFont==null)
            {string root=Path.Combine(skin.NativeContentRoot,"Fonts");windowFont=BitmapFont.Load(Path.Combine(root,"fnt_monacovs.png"),Path.Combine(root,"fnt_monacovs.txt"));}
            foreach(char c in text)
            {
                if(!windowFont.TryGetGlyph(c,out var rect,out float advance,out _))continue;
                var uv=new Rect(rect.x/windowFont.Sheet.width,rect.y/windowFont.Sheet.height,rect.width/windowFont.Sheet.width,rect.height/windowFont.Sheet.height);
                Graphics.DrawTexture(new Rect(x,y,rect.width*scale,rect.height*scale),windowFont.Sheet,uv,0,0,0,0,color,WindowPaint);x+=advance*scale;
            }
        }
        RenderTexture DrawTimesWindows(RenderTexture source,int width,int height)
        {
            var target=Surface("times/windows",width,height);var old=RenderTexture.active;bool srgb=GL.sRGBWrite;GL.PushMatrix();
            try
            {
                Graphics.SetRenderTarget(target);GL.Clear(false,true,Color.black);GL.LoadPixelMatrix(0,320,180,0);
                WindowImage(skin.NativeTexture("sp_desktop_0"),new Rect(0,0,320,180),Color.white);
                double beat=timeline.BeatAtTime(time);
                if(beat>276&&beat<279)WindowImage(skin.NativeTexture("sp_shaq_0"),new Rect(172,73,30,35),Color.white);
                string clock=DateTime.Now.ToString("HH:mm");WindowText(clock,303,173,.5f,Color.black);
                float tx=(V("tx")+V("tx2")+V("tx3")+V("txj"))*.375f;
                float ty=(V("ty")+V("ty2")+V("ty3")+V("tyj"))*.375f;
                float sx=V("tz",1)*V("tzx",1),sy=V("tz",1)*V("tzy",1);
                if(sy>0)
                {float multiplier=difficulty=="OPENING"||difficulty=="MIDDLE"?.625f:1.25f;sx=1-(1-sx)*multiplier;sy=1-(1-sy)*multiplier;}
                float angle=V("trz")+V("trz2"),split=V("tspl")*.375f;
                void Window(float x,float y)
                {
                    if(Mathf.Abs(sx)<.00001f||Mathf.Abs(sy)<.00001f)return;
                    GL.PushMatrix();
                    try
                    {
                        GL.MultMatrix(Matrix4x4.TRS(new Vector3(x+160,y+90,0),Quaternion.Euler(0,0,-angle),new Vector3(sx,sy,1))*Matrix4x4.Translate(new Vector3(-160,-90,0)));
                        WindowImage(Texture2D.whiteTexture,new Rect(0,0,320,180),Color.black);
                        WindowImage(source,new Rect(0,0,320,180),Color.white);
                        WindowImage(skin.NativeTexture("sp_window320_0"),new Rect(-2,-14,324,196),Color.white);
                        WindowImage(Texture2D.whiteTexture,new Rect(0,0,320,180),new Color(1,1,1,V("wflash")));
                        WindowText("Saturday Tasogare's Bizarre Adventure",1,-11,1,Color.black);
                    }
                    finally{GL.PopMatrix();}
                }
                if(V("hid2")==0&&beat>10)Window(tx-split,ty-V("sepy",480)*.375f);
                if(V("hid1")==0)Window(tx,ty);
                if(V("hid3")==0&&beat>10)Window(tx+split,ty+V("sepy",480)*.375f);
                if(V("hid4")==0&&beat>10)Window(tx-V("sepx",853.333333)*.375f,ty);
                if(V("hid5")==0&&beat>10)Window(tx+V("sepx",853.333333)*.375f,ty);
                float noise=V("static");
                if(noise>0)
                {
                    int frame=(int)Math.Floor(beat*16);
                    for(int i=0;i<4;i++)WindowImage(skin.NativeTexture("sp_static_"+((frame+i)%4)),new Rect(i==1||i==2?160:0,i>=2?90:0,160,90),new Color(1,1,1,noise));
                }
                applied.Add("native_times_windows");
            }
            finally{GL.PopMatrix();RenderTexture.active=old;GL.sRGBWrite=srgb;if(old!=null)GL.Viewport(new Rect(0,0,old.width,old.height));}
            return target;
        }
        void DisposeWindows(){if(windowFont?.Sheet!=null)DestroyOwned(windowFont.Sheet);windowFont=null;}
    }
}
