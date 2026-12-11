using System;

namespace VisionStarchasers
{
    public static class TitleMarquee
    {
        // Show the beginning and end for a beat. Return along the same path so
        // the reader never loses a word at a looping seam.
        public static double Offset(double textWidth,double viewport,double seconds)
        {
            double distance=Math.Max(0,textWidth-viewport);if(distance==0)return 0;
            const double hold=1.25,speed=18;double travel=distance/speed;
            double t=Math.Max(0,seconds)%(2*hold+2*travel);
            if(t<hold)return 0;t-=hold;
            if(t<travel)return t*speed;t-=travel;
            if(t<hold)return distance;return distance-Math.Min(travel,t-hold)*speed;
        }
    }
}
