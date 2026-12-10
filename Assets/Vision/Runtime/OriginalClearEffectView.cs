using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        readonly OriginalClearEffect clearEffect=new OriginalClearEffect(Environment.TickCount);
        void AdvanceClearEffect(double now)
        {
            clearEffect.Observe(session,now);
            clearEffect.Advance(now,profile.backgroundParticles);
        }
        static Color ClearHsv(double hue,int saturation,float alpha=1)
        {
            // make_color_hsv takes byte components; all production source hues
            // here are nonnegative, including the AC random range ending at 255.6.
            int h=(int)hue&255;
            Color color=Color.HSVToRGB(h/255f,saturation/255f,1);
            color.a=alpha;return color;
        }
        void DrawNativeClearEffect(double now)
        {
            if(clearEffect.Kind==ClearEffectKind.None)return;
            foreach(var p in clearEffect.Particles)
            {
                float alpha=(float)p.Alpha(now);if(alpha<=0 || now<p.Born)continue;
                GUI.color=ClearHsv(p.Hue,255,alpha);
                PixelCanvas.DrawTexture(new Rect((float)p.X(now)-4,(float)p.Y(now)-4,9,9),diamondParticleArt[p.Frame]);
            }
            GUI.color=Color.white;
            // World particles at depth -9999 are below the opaque bands.
            for(int i=0;i<clearEffect.StripeCount;i++)
            {
                float height=(float)clearEffect.StripeHeight(i,now);
                // Negative source heights extend beyond the camera, not inward.
                if(height<=0)continue;
                var color=ClearHsv(clearEffect.StripeHue(i),215);
                Rect(-1,-1,322,height,color);Rect(-1,181-height,322,height,color);
            }
            NativeSprite(clearEffect.Kind==ClearEffectKind.AllCritical?"sp_allcrit":"sp_fullcombo",0,160,90,
                (float)clearEffect.BadgeScaleX(now),(float)clearEffect.BadgeScaleY(now),(float)clearEffect.BadgeAlpha(now));
        }
        void DrawNativeClearFlash(double now)
        {
            float flash=(float)clearEffect.FlashAlpha(now);
            if(flash>0)Rect(0,0,320,180,new Color(1,1,1,flash));
        }
    }
}
