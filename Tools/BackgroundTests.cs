using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class BackgroundTests
{
    static int count;
    static void Check(bool ok,string message){count++;if(!ok)throw new Exception("FAILED: "+message);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<1e-6;
    static string Snapshot(OriginalBackgroundState state) => string.Join(";",state.Particles.Select(p=>string.Join(",",p.Born,p.X,p.Y,p.Vx,p.Vy,p.Frame)));
    static void Main(string[] args)
    {
        foreach(int density in new[]{0,1,2,3})
        {
            var reference=new OriginalBackgroundState(0,237);reference.Advance(5,density);
            foreach(int fps in new[]{30,60,240})
            {
                var s=new OriginalBackgroundState(0,237);
                for(int frameNumber=0;frameNumber<=fps*5;frameNumber++)s.Advance((double)frameNumber/fps,density);
                Check(Snapshot(s)==Snapshot(reference),"ambient state is frame-rate independent at "+fps+" Hz, density "+density);
                string frozen=Snapshot(s);for(int i=0;i<100;i++)s.Advance(5,density);
                Check(Snapshot(s)==frozen,"pause freezes particle positions, ages and emission cadence");
                Check(s.Particles.Count<=120 && s.Particles.All(p=>p.Alpha(5)>0 && p.Alpha(5)<=1),"expired particles never accumulate or return after a hitch");
                Check(s.Particles.All(p=>p.X>=0 && p.X<=320 && p.Y>=0 && p.Y<=180 && Math.Abs(p.Vx)<=1.5 && Math.Abs(p.Vy)<=1.5 && p.Frame>=0 && p.Frame<4),"ambient source ranges match original emission arguments");
            }
            var retry=new OriginalBackgroundState(0,237);retry.Advance(0,density);
            Check(retry.Particles.Count==0,"a new song/retry contains no old ambient particles");
        }
        var disabled=new OriginalBackgroundState(0,33);disabled.Advance(1,1);disabled.Advance(4,0);
        Check(disabled.Particles.Count==0,"disabled emission lets existing particles finish fading");
        disabled.Advance(6,1);Check(disabled.Particles.Count==120,"enabling ambient effects starts fresh emission without stale bursts");
        var hitch=new OriginalBackgroundState(0,237);hitch.Advance(100000,1);
        Check(hitch.Particles.Count==120,"very long forward jumps are bounded by the two-second live window");
        bool backwards=false;try{hitch.Advance(99999,1);}catch(ArgumentOutOfRangeException){backwards=true;}
        Check(backwards,"retry must explicitly reset history instead of reversing a live background clock");
        var motion=new AmbientParticle(1,20,30,1,-1,0);
        Check(motion.Alpha(1)==1 && motion.Alpha(2)==.5 && motion.Alpha(3)==0,"ambient alpha fades over two seconds");
        Check(motion.PositionX(1.5)==50 && motion.PositionY(1.5)==0,"ambient motion uses delta seconds times sixty");
        Check(Near(NativeBackgroundMath.JacketU(0),50.5/420) && Near(NativeBackgroundMath.JacketV(179),229.5/268),"original stretched jacket crop uses texel centers");
        Check(NativeBackgroundMath.Contrast(0,1)==0 && NativeBackgroundMath.Contrast(1,0)==1 && Near(NativeBackgroundMath.Contrast(.5f,0),.5),"jacket destination-color blend and 1.6 contrast preserve black/white/midpoint");
        var frame=new byte[9*9*4];for(int c=0;c<4;c++)frame[(4*9+4)*4+c]=255;
        var frames=new[]{frame,frame,frame,frame};var jacket=new float[320*180*3];var image=new byte[320*180*4];
        var p=new AmbientParticle(0,20,20,0,0,0);int at=(20*320+20)*4;
        NativeBackgroundMath.Rasterize(new[]{p},0,frames,jacket,image);
        Check(image[at]==255 && image[at+3]==255 && image[0]==0 && image[3]==255,"opaque diamond texels rasterize into an opaque black background");
        NativeBackgroundMath.Rasterize(new[]{p},1,frames,jacket,image);
        Check(Math.Abs(image[at]-128)<=1,"life alpha is applied before contrast");
        jacket[(20*320+20)*3]=1;
        NativeBackgroundMath.Rasterize(new[]{p},1,frames,jacket,image);
        Check(image[at]==255 && Math.Abs(image[at+1]-128)<=1,"jacket colors multiply existing particle light rather than replacing black");
        Array.Clear(jacket,0,jacket.Length);NativeBackgroundMath.Rasterize(new[]{p,p},1,frames,jacket,image);
        Check(Math.Abs(image[at]-231)<=1,"overlapping particles use source-over alpha before glow");
        NativeBackgroundMath.Rasterize(new[]{p},2,frames,jacket,image);
        Check(image.Where((value,i)=>i%4<3).All(v=>v==0),"expired diamonds do not leave old image pixels behind");
        var source=new JavaScriptSerializer().Deserialize<Source>(File.ReadAllText(args[0]));
        Check(source.glowRadii.Length==5 && source.glowRadii.Select((r,i)=>Math.Abs(r-NativeBackgroundMath.GlowRadii[i])<1e-4).All(v=>v),"production glow chain radii match original bytecode extraction");
        Check(source.width==NativeBackgroundMath.Width && source.height==NativeBackgroundMath.Height,"render surfaces retain original 320x180 dimensions");
        Check(NativeBackgroundMath.GlowIntensity==.5f,"ordinary background glow keeps original strength");
        Console.WriteLine("PASS: "+count+" original background lifecycle, raster, blend and source-parameter assertions.");
    }
    public sealed class Source{public double[] glowRadii{get;set;}public int width{get;set;}public int height{get;set;}}
}
