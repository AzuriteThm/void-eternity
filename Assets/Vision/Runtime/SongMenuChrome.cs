using System;

namespace VisionStarchasers
{
    public static class SongMenuChrome
    {
        // o_songselect_main_Create_0: GameMaker ABGR, top then bottom.
        static readonly int[,] palette={{2227968,9240320},{16746496,16776960},{255,27391},{16711858,14614775},{12459263,289023}};
        public static int Color(int difficulty,int edge)=>palette[difficulty,edge];
        public static int SelectionX(int slot)=>150+14*slot;
        // Move the complete rim one native pixel right from the previous revision;
        // both horizontal boundaries were reported left of the original.
        public static int SelectionFrameX(int slot)=>SelectionX(slot)-1;
        public const int SelectionFrameY=16,SelectionFrameWidth=15,SelectionFrameHeight=14;
        public static int NumberX(int slot)=>151+14*slot;
        public static int ColorIndex(int slot,bool backstage)=>slot==3 && backstage?4:slot;
        public static string Digits(string label)=>label.EndsWith("+")?label.Substring(0,label.Length-1):label;
        public static bool HasPlus(string label)=>label.EndsWith("+");
    }

    // The active room's two upper background layers are identical opaque,
    // vertically tiled copies of sp_v3bg_mainmenu. They hide the deeper rain
    // layers. Collapse them only after checking that the source is opaque and
    // constant across each row. V3BG_Chroma also draws sp_v4bg_pattern BEFORE
    // applying its filter: an effect-bearing background is still a background.
    public sealed class SongMenuBackdrop
    {
        readonly byte[] gradient,noise,pattern;
        readonly int gradientHeight,noiseWidth,noiseHeight;
        readonly int[] noiseLeft=new int[320],noiseRight=new int[320];
        readonly double[] noiseFraction=new double[320];
        readonly double speed1,speed2,amount1,amount2;
        public SongMenuBackdrop(byte[] source,int width,int height,byte[] distort,int distortWidth,int distortHeight,byte[] overlay,int overlayWidth,int overlayHeight,
            double speed1=.026,double speed2=.026,double amount1=49,double amount2=49)
        {
            if(width!=320 || height<=0 || source.Length!=width*height*4 || distortWidth<=0 || distortHeight<=0 ||
                distort.Length!=distortWidth*distortHeight*4 || overlayWidth!=320 || overlayHeight!=180 || overlay.Length!=320*180*4)
                throw new ArgumentException("Invalid native menu texture dimensions");
            gradient=new byte[height*4];gradientHeight=height;
            noise=distort;noiseWidth=distortWidth;noiseHeight=distortHeight;
            pattern=overlay;
            this.speed1=speed1;this.speed2=speed2;this.amount1=amount1;this.amount2=amount2;
            for(int x=0;x<320;x++)
            {
                double nx=(x+.5)/65-.5;int left=(int)Math.Floor(nx);
                noiseLeft[x]=Wrap(left,noiseWidth)*4;noiseRight[x]=Wrap(left+1,noiseWidth)*4;
                noiseFraction[x]=Math.Round((nx-left)*256)/256;
            }
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                int at=(y*width+x)*4;
                if(source[at+3]!=255)throw new ArgumentException("Native menu foreground must be opaque");
                for(int c=0;c<4;c++)
                {
                    if(source[at+c]!=source[y*width*4+c])throw new ArgumentException("Native menu gradient row is not uniform");
                    if(x==0)gradient[y*4+c]=source[at+c];
                }
            }
        }
        static int Wrap(int value,int size)=>(value%size+size)%size;
        double SampleNoise(int a,int b,int c,int d,double fx,double fy,int channel)
        {
            return ((noise[a+channel]*(1-fx)+noise[b+channel]*fx)*(1-fy)+
                (noise[c+channel]*(1-fx)+noise[d+channel]*fx)*fy)/255;
        }
        public void Render(double seconds,byte[] output)
        {
            if(output.Length!=320*180*4)throw new ArgumentException("Native menu output is 320 by 180");
            // Source layer speed is -1 pixel per 60-Hz step. Filter parameters
            // convertValueToTimeModulated=1 turn .026 into .026 * elapsed time.
            long frame=(long)Math.Floor(Math.Max(0,seconds)*60+1e-7);
            double time=frame/60.0;
            int scroll=(int)(frame%gradientHeight);
            for(int y=0;y<180;y++)
            {
                double ny=(y+.5)/65+noiseHeight*speed1*time-.5;int top=(int)Math.Floor(ny);
                // Match the original GPU sampler's eight fractional weight bits.
                double fy=Math.Round((ny-top)*256)/256;int row0=Wrap(top,noiseHeight)*noiseWidth*4,row1=Wrap(top+1,noiseHeight)*noiseWidth*4;
                double ny2=(y+.5)/65+noiseHeight*speed2*time-.5;int top2=(int)Math.Floor(ny2);
                double fy2=Math.Round((ny2-top2)*256)/256;int row20=Wrap(top2,noiseHeight)*noiseWidth*4,row21=Wrap(top2+1,noiseHeight)*noiseWidth*4;
                for(int x=0;x<320;x++)
                {
                    // Song selection has matching noise samplers. Main menu
                    // supplies independent speeds and strengths. Both displace
                    // X as well as Y; the pattern varies across each row.
                    int a=row0+noiseLeft[x],b=row0+noiseRight[x],c=row1+noiseLeft[x],d=row1+noiseRight[x];double fx=noiseFraction[x];
                    double r=SampleNoise(a,b,c,d,fx,fy,0)-.5,g=SampleNoise(a,b,c,d,fx,fy,1)-.5;
                    double r2=r,g2=g;
                    if(speed1!=speed2)
                    {
                        int aa=row20+noiseLeft[x],bb=row20+noiseRight[x],cc=row21+noiseLeft[x],dd=row21+noiseRight[x];
                        r2=SampleNoise(aa,bb,cc,dd,fx,fy2,0)-.5;g2=SampleNoise(aa,bb,cc,dd,fx,fy2,1)-.5;
                    }
                    int sx=Math.Max(0,Math.Min(319,(int)Math.Floor(x+.5+r*amount1+r2*amount2)));
                    int sy=Math.Max(0,Math.Min(179,(int)Math.Floor(y+.5+g*amount1+g2*amount2)));
                    int src=Wrap(sy+scroll,gradientHeight)*4,dst=(y*320+x)*4;
                    int overlay=(sy*320+sx)*4,alpha=pattern[overlay+3];
                    // Compose in the original gamma-space RGBA8 room surface, then
                    // point-sample that surface through the filter (not afterwards).
                    for(int channel=0;channel<3;channel++)output[dst+channel]=(byte)((pattern[overlay+channel]*alpha+gradient[src+channel]*(255-alpha)+127)/255);
                    output[dst+3]=255;
                }
            }
        }
    }
}
