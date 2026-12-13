using System;
using InfinityCreatingPlayer.Play;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    // Draw GUI (64) follows the full-surface shader in Draw GUI Begin (74).
    public static class NativeMarenolOverlay
    {
        static readonly int[] TileX={0,1,1,0},TileY={0,0,1,1};
        public static void Draw(SkinProvider skin,VsmTimeline timeline,double timeMs,double beat,ModValueStore mods)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color old=GUI.color;Matrix4x4 matrix=GUI.matrix;
            try
            {
                GUI.matrix=Matrix4x4.identity;
                float grid=Mathf.Min(Screen.width/320f,Screen.height/180f),width=320*grid,height=180*grid;
                float x=(Screen.width-width)/2,y=(Screen.height-height)/2;
                var full=new Rect(x,y,width,height);
                void Cover(Texture texture,float alpha,Rect destination)
                {if(alpha<=0||texture==null)return;GUI.color=new Color(1,1,1,alpha);GUI.DrawTexture(destination,texture);}
                Cover(skin.ScreenOutsideCover(),(float)ModRead.At(mods,timeline,"cover2",timeMs,0),full);
                Cover(skin.ScreenTrackCover(),(float)ModRead.At(mods,timeline,"cover3",timeMs,0),full);
                float snow=(float)ModRead.At(mods,timeline,"static",timeMs,0);
                int frame=((int)Math.Floor(beat*16)%4+4)%4;
                for(int i=0;i<4;i++)Cover(skin.StaticNoiseFrame((frame+i)%4),snow,
                    new Rect(x+TileX[i]*width/2,y+TileY[i]*height/2,width/2,height/2));
            }
            finally{GUI.color=old;GUI.matrix=matrix;}
        }
    }
}
