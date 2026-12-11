using System;
using System.IO;
using VisionStarchasers;

// Dedicated renderer probe. MenuChromeTests covers profile/wallet metadata.
static class MenuBackdropProbe
{
    static void Main(string[] args)
    {
        string root=args[0];
        byte[] gradient=File.ReadAllBytes(Path.Combine(root,"gradient.rgba")),noise=File.ReadAllBytes(Path.Combine(root,"noise.rgba"));
        byte[] pattern=File.ReadAllBytes(Path.Combine(root,"pattern.rgba")),coordinates=File.ReadAllBytes(Path.Combine(root,"coordinates.rgba"));
        int height=gradient.Length/(320*4);
        var backdrop=new SongMenuBackdrop(gradient,320,height,noise,64,64,pattern,320,180);
        var points=new SongMenuBackdrop(gradient,320,height,noise,64,64,coordinates,320,180);
        var output=new byte[320*180*4];double[] times={0,.5,1,4,16.5,41.3};
        for(int i=0;i<times.Length;i++)
        {
            backdrop.Render(times[i],output);File.WriteAllBytes(Path.Combine(root,"frame"+i+".rgba"),output);
            points.Render(times[i],output);File.WriteAllBytes(Path.Combine(root,"point"+i+".rgba"),output);
        }
    }
}
