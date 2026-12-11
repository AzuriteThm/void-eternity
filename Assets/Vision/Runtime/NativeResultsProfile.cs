using System;
using UnityEngine;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        int ResultDifficultyFrame()
        {
            switch(Chart.difficulty)
            {case "OPENING":return 0;case "MIDDLE":return 1;case "FINALE":return 2;case "ENCORE":return 3;case "BACKSTAGE":return 4;case "PRELUDE":return 5;default:return 6;}
        }
        void DrawResultProfile()
        {
            NativeSprite("title_basic",0,76,7);
            NativeSprite("sp_classes",Math.Max(0,Math.Min(13,profile.highestClass)),222,4);
            // The native frame covers the outer pixels of the Class/title art.
            NativeSprite("sp_2023res_playerwindow",0,4,4);
            // Profile progression will populate these local fields; source-game
            // screenshots are not used as this player's name, class or rating.
            string title=autoplay?"Autoplay":Chart.noteMechanicsOnly?"Stage Preview":profile.profileTitle;
            DrawResultOutlined(MenuFont,title,149,13,Color.white,Color.black,1,1);
            PixelCanvas.BeginGroup(new Rect(5,5,68,13));
            MenuFont.Draw(profile.playerName,36,3,Color.white,1);
            PixelCanvas.EndGroup();
            RatingStyle(profile.rating,out int font,out int stars);
            NativeSprite("sp_rate1225_star",font*6+5,269,6,45f/7,13f/7);
            // Original x=4+310. The proportional font now applies its native
            // origin, replacing the old one-pixel placement workaround.
            resultRatingFonts[font].Draw(profile.rating.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),314,9,Color.white,2);
            NativeSprite("sp_rate1225_star",font*6+stars,271,9);
        }
        static readonly double[] ratingThresholds={0,2,4,6,8,10,11,12,13,14,14.5,15,15.5,16,16.5,17,17.5,18,18.25,18.5,18.75,19,19.25,19.5,19.75,20,20.5,21,21.5,22};
        static readonly int[] ratingFonts={0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,9,9,10,10,10,10,11,11,11,11,11};
        static readonly int[] ratingStars={0,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,2,3,0,1,2,3,0,1,2,3,4};
        static void RatingStyle(double rating,out int font,out int stars)
        {
            int index=0;while(index+1<ratingThresholds.Length && rating>=ratingThresholds[index+1])index++;
            font=ratingFonts[index];stars=ratingStars[index];
        }
    }
}
