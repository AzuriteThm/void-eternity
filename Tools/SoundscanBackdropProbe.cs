using System;
using System.IO;
using VisionStarchasers;
static class SoundscanBackdropProbe
{
    static void Main(string[] args)
    {
        string root=args[0];var bg=new SoundscanBackdrop(File.ReadAllBytes(Path.Combine(root,"palette.rgba")));var output=new byte[320*180*4];double[] times={0,.5,1,4,16.5,41.3};
        for(int i=0;i<times.Length;i++){bg.Render(times[i],output);File.WriteAllBytes(Path.Combine(root,"frame"+i+".rgba"),output);}
    }
}
