using System;
using UnityEngine;

namespace VisionStarchasers
{
    public static class GuiViewport
    {
        // Absolute screen transform: never compose native gameplay coordinates
        // with the separate menu canvas, or inherit another IMGUI draw's matrix.
        public static Matrix4x4 Fit(int width,int height,float canvasWidth,float canvasHeight)
        {
            float scale=Math.Min(width/canvasWidth,height/canvasHeight);
            var matrix=new Matrix4x4();
            matrix.m00=scale;matrix.m11=scale;matrix.m22=1;matrix.m33=1;
            matrix.m03=(width-canvasWidth*scale)/2;matrix.m13=(height-canvasHeight*scale)/2;
            return matrix;
        }
        public static Matrix4x4 Gameplay(int width,int height)
        {
            // A native pixel occupies exactly N by N backbuffer pixels.
            // Below 320x180, preserve 1:1 and crop instead of uneven downscaling.
            int scale=Math.Max(1,Math.Min(width/320,height/180));
            var matrix=Matrix4x4.identity;matrix.m00=matrix.m11=scale;
            matrix.m03=(float)Math.Floor((width-320*scale)/2.0);
            matrix.m13=(float)Math.Floor((height-180*scale)/2.0);return matrix;
        }
        public static Matrix4x4 Menus(int width,int height)
        {var matrix=Gameplay(width,height);matrix.m00/=4;matrix.m11/=4;return matrix;}
        public static Matrix4x4 RotateNative(Matrix4x4 viewport,double degrees)
        {
            // Compose in native coordinates so the pivot survives screen fitting
            // and letterboxing. No implicit screen-space IMGUI pivot conversion.
            float c=(float)Math.Cos(degrees*Math.PI/180),s=(float)Math.Sin(degrees*Math.PI/180);
            var rotation=Matrix4x4.identity;
            rotation.m00=c;rotation.m01=-s;rotation.m10=s;rotation.m11=c;
            rotation.m03=160-160*c+90*s;rotation.m13=90-160*s-90*c;
            return viewport*rotation;
        }
    }
}
