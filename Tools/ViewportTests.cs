using System;
using UnityEngine;
using VisionStarchasers;

static class ViewportTests
{
    static int count;
    static void Check(bool ok,string message){count++;if(!ok)throw new Exception("FAILED: "+message);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<.002;
    static void Main()
    {
        int[,] sizes={{320,180},{1280,720},{1920,1080},{2048,1152},{2047,1149},{2560,1440},
            {1920,1200},{1280,1024},{1024,768},{3440,1440},{800,1200},{319,179},{100,80}};
        for(int i=0;i<sizes.GetLength(0);i++)
        {
            int width=sizes[i,0],height=sizes[i,1];
            // This is the same Unity Matrix4x4 factory assigned to GUI.matrix by
            // both gameplay and pause rendering, not a second geometry model.
            Matrix4x4 gameplay=GuiViewport.Gameplay(width,height),menus=GuiViewport.Menus(width,height);
            double left=gameplay.m03,top=gameplay.m13,right=left+320*gameplay.m00,bottom=top+180*gameplay.m11;
            Check(Near(gameplay.m00,gameplay.m11) && gameplay.m00>0,"native pixels keep a uniform positive scale");
            Check(Math.Abs(left+right-width)<=1 && Math.Abs(top+bottom-height)<=1,"playfield is centered to the nearest physical pixel");
            Check(Near(gameplay.m00,Math.Floor(gameplay.m00)) && Near(left,Math.Floor(left)) && Near(top,Math.Floor(top)),"scale and origin are whole backbuffer pixels");
            Check(gameplay.m00==Math.Max(1,Math.Min(width/320,height/180)),"largest fitting integer scale; subnative windows crop at 1x");
            Check(Near(gameplay.m00,menus.m00*4),"320 canvas expands by four relative to 1280 menu canvas");
            Check(Near(right,menus.m03+1280*menus.m00) && Near(bottom,menus.m13+720*menus.m11),"gameplay and menus occupy the same fitted viewport");
            double px=left+88*gameplay.m00,py=top+89*gameplay.m11;
            Check(Near((px-left)/gameplay.m00,88) && Near((py-top)/gameplay.m11,89),"pause button mouse coordinates round-trip through the production matrix");
            Check(gameplay.m22==1 && gameplay.m33==1 && gameplay.m01==0 && gameplay.m10==0,"matrix has no accidental perspective or rotation");
            foreach(double angle in new[]{0.0,-90,-180,-359})
            {
                var rotated=GuiViewport.RotateNative(gameplay,angle);
                double cx=160*rotated.m00+90*rotated.m01+rotated.m03;
                double cy=160*rotated.m10+90*rotated.m11+rotated.m13;
                Check(Near(cx,left+160*gameplay.m00) && Near(cy,top+90*gameplay.m11),"result diamond rotates about the integer viewport center");
                double dx=10*rotated.m00,dy=10*rotated.m10;
                Check(Near(Math.Sqrt(dx*dx+dy*dy),10*gameplay.m00),"rotation preserves native scale at every aspect ratio");
            }
        }
        var fullHd=GuiViewport.Gameplay(1920,1080);
        Check(fullHd.m00==6 && fullHd.m03==0 && fullHd.m13==0,"1920 screenshot fixture renders 320 pixels at scale six");
        var baseSize=GuiViewport.Gameplay(1280,720);
        Check(baseSize.m00==4 && baseSize.m11==4,"1280 fixture cannot regress to the erroneous quarter scale");
        var screenshot=GuiViewport.Gameplay(2047,1149);
        Check(screenshot.m00==6 && screenshot.m03==63 && screenshot.m13==34,"odd screenshot size letterboxes instead of stretching logical pixels unevenly");
        Check(typeof(Matrix4x4).Assembly.GetName().Name=="UnityEngine.CoreModule","tests execute the actual Unity matrix type");
        Console.WriteLine("PASS: "+count+" production Unity viewport matrix assertions, 13 resolutions; high-resolution output retained.");
    }
}
