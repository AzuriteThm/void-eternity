using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        HudBitmapFont transitionFont;
        double introDsp,leadIn,finishDsp;
        bool openingVisible;
        AudioSource transitionSound;
        AudioClip entrySoundClip,exitSoundClip;

        void DrawOpeningUnderlay()
        {
            // The gameplay background clock begins at the room handoff. Rendering
            // it while an earlier intro is paused would move that clock backwards.
            bool enabled=GUI.enabled;
            try{GUI.enabled=false;DrawConfirm();}
            finally{GUI.enabled=enabled;}
        }

        void DrawOpeningOverlay()
        {
            if(!openingVisible)return;
            // Song time remains frozen while paused; offset changes judgement only.
            double rawTime=state==ScreenState.Paused?pausedTime:SongTime;
            DrawOriginalOpening(SongTransition.SwitchAt+rawTime+leadIn);
        }

        void DrawOriginalOpening(double age)
        {
            if(Event.current.type!=EventType.Repaint || age>=SongTransition.FinishedAt)return;
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            try
            {
                float scale=(float)SongTransition.BackgroundScale(age);
                NativeSprite("sp_transitionbg",0,160,90,scale,scale,(float)SongTransition.BackgroundAlpha(age));
                for(int i=0;i<8;i++)
                {
                    SongTransition.Drape(age,i,out var x,out var y);
                    NativeSprite("sp_newtransitiondrapes",i,(float)x,(float)y);
                }
                TransitionLine(SongTitle,39,136,0,0,age);
                TransitionLine(SongArtist,39,152,0,0,age);
                TransitionLine(Chart.difficulty,281,136,.2,0,age,true,TransitionDifficultyColor());
                TransitionLine("Level "+Chart.level,281,151,.2,0,age,true);
                TransitionLine("NOTE DESIGNER",151,38,1.5,0,age);
                TransitionLine("JACKET DESIGNER",151,72,1.7,0,age);
                TransitionLine(Chart.designer,151,50,1.8,1,age);
                TransitionLine(Song.jacketCredit,151,85,2,1,age);
                float jacketAlpha=(float)SongTransition.JacketAlpha(age);
                float jx=(float)SongTransition.JacketX(age),jy=(float)SongTransition.JacketY(age);
                NativeSprite("sp_transitionjacket",0,jx,jy,1,1,jacketAlpha);
                GUI.color=new Color(1,1,1,jacketAlpha);
                PixelCanvas.DrawHighResolutionTexture(new Rect(jx+2,jy+2,100,100),Artwork("song_"+JacketKey+"_0"));
                GUI.color=Color.white;
            }
            finally{PixelCanvas.EndGroup();GUI.matrix=matrix;GUI.color=color;}
        }
        Color TransitionDifficultyColor()
        {
            int value=Chart.difficulty=="OPENING"?2793472:Chart.difficulty=="MIDDLE"?16734464:
                Chart.difficulty=="FINALE"?255:Chart.difficulty=="BACKSTAGE"?7209215:Chart.difficulty=="ENCORE"?16711858:5592405;
            return new Color32((byte)value,(byte)(value>>8),(byte)(value>>16),255);
        }
        void TransitionLine(string value,float x,float y,double start,int style,double age,bool right=false,Color? outline=null)
        {
            if(string.IsNullOrEmpty(value))return;
            // Source switches title/artist/difficulty to phosphor at >200 px.
            var font=style==1 || hudFont.Metrics.Measure(value)>200?transitionFont:hudFont;
            if(right)x-=font.Metrics.Measure(value);
            Color tint=outline??Color.black;
            for(int i=0;i<value.Length;i++)
            {
                SongTransition.Letter(age,start,i,out var dy,out var alpha);
                string letter=value[i].ToString();float ly=y+(float)dy;
                if(alpha>0)
                {
                    // Original letter draws 13 outline copies, then white (x,y-1).
                    var ink=new Color(tint.r,tint.g,tint.b,(float)alpha);
                    for(int oy=-2;oy<=1;oy++)for(int ox=-1;ox<=2;ox++)
                        if(!(oy==-2&&ox==2) && !(oy==-1&&ox==0) && !(oy==1&&ox==-1))font.Draw(letter,x+ox,ly+oy,ink);
                    font.Draw(letter,x,ly-1,new Color(1,1,1,(float)alpha));
                }
                x+=font.Metrics.Measure(letter);
            }
        }
        void DrawOriginalFinish(double age)
        {
            if(Event.current.type!=EventType.Repaint || age>=4.0/3)return;
            var matrix=GUI.matrix;var color=GUI.color;
            GUI.matrix=GuiViewport.Gameplay(UnityEngine.Screen.width,UnityEngine.Screen.height);
            PixelCanvas.BeginGroup(new Rect(0,0,320,180));
            var groupMatrix=GUI.matrix;
            try
            {
                GUI.matrix=GuiViewport.RotateNative(groupMatrix,-SongTransition.FinishAngle(age));
                NativeSprite("sp_transition_diamond",0,160,90,(float)SongTransition.FinishScaleX(age),
                    (float)SongTransition.FinishScaleY(age),(float)SongTransition.FinishAlpha(age),lifeFailed?Color.red:Color.white);
            }
            finally{GUI.matrix=groupMatrix;PixelCanvas.EndGroup();GUI.matrix=matrix;GUI.color=color;}
        }
    }
}
