using System;

namespace VisionStarchasers
{
    // Full CPU fallback: displaced/rotating boxes plus the native 145/255 stripe layer.
    public sealed class SoundscanBackdrop
    {
        const int CellWidth=56,CellHeight=32;
        public const double StripeAlpha=145.0/255;
        readonly byte[] palette;
        readonly double[] positions=new double[320*180];
        readonly Cell[] cells=new Cell[CellWidth*CellHeight];
        struct Cell {public double random,size,r,g,b,x,y,vx,vy;}
        public SoundscanBackdrop(byte[] palette)
        {
            if(palette.Length!=12)throw new ArgumentException("Soundscan needs the three-colour palette");this.palette=palette;
            double angle=24*Math.PI/180,cos=Math.Cos(angle),sin=-Math.Sin(angle);
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)positions[y*320+x]=((x+.5)*cos+(y+.5)*sin)/9+Math.Cos(((x+.5)*sin-(y+.5)*cos)*3.1415/120)*25;
            for(int y=-1;y<CellHeight-1;y++)for(int x=-1;x<CellWidth-1;x++)
            {
                var c=new Cell{random=Hash(x+1,y+1,45,52),size=Hash(x+1,y+1,61,63)*.5};
                SamplePalette((Math.Floor(Hash(x+1,y+1,53,42)*5)+.5)/5,out c.r,out c.g,out c.b);cells[(y+1)*CellWidth+x+1]=c;
            }
        }
        static double Hash(int x,int y,int a,int b){float h=(float)Math.Sin(x*a-y*b)*394;return h-Math.Floor(h);}
        static double Clamp(double n)=>Math.Max(0,Math.Min(1,n));
        static double ByteRound(double n)=>Math.Floor(Clamp(n)*255+.5)/255;
        void SamplePalette(double uv,out double r,out double g,out double b)
        {
            uv-=Math.Floor(uv);double texel=uv*3-.5;int left=(int)Math.Floor(texel);double f=Math.Round((texel-left)*256)/256;
            int a=(left%3+3)%3*4,z=((left+1)%3+3)%3*4;r=(palette[a]*(1-f)+palette[z]*f)/255;g=(palette[a+1]*(1-f)+palette[z+1]*f)/255;b=(palette[a+2]*(1-f)+palette[z+2]*f)/255;
        }
        public void Render(double seconds,byte[] output,int mode=0)
        {
            if(output.Length!=320*180*4)throw new ArgumentException("Soundscan output must be 320x180");
            seconds=Math.Floor(Math.Max(0,seconds)*60)/60;double phase=(seconds*2)%(2*Math.PI);
            for(int y=-1;y<CellHeight-1;y++)for(int x=-1;x<CellWidth-1;x++)
            {
                int at=(y+1)*CellWidth+x+1;var c=cells[at];double angle=(5-10*c.random)*seconds;
                c.vx=Math.Cos(-angle);c.vy=Math.Cos(-angle+1.570796);
                c.x=x+Math.Sin(phase+y+Math.Cos(x*.78-y*.11))*.7+.5;
                c.y=y+Math.Sin(phase+x+Math.Cos(x*.07+y*.89))*.7+.5;cells[at]=c;
            }
            double edge=1/.664/6,a=StripeAlpha;
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {
                double px=(x+.5)/6,py=(y+.5)/6,r=1,g=1,b=1;int cx=(int)Math.Floor(px),cy=(int)Math.Floor(py);
                for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                {
                    var c=cells[(cy+dy+1)*CellWidth+cx+dx+1];double xx=px-c.x,yy=py-c.y;
                    double sx=Math.Max(Math.Abs(xx*c.vx+yy*c.vy)-c.size-edge,0),sy=Math.Max(Math.Abs(-xx*c.vy+yy*c.vx)-c.size-edge,0);
                    double opacity=Clamp(1-Math.Sqrt(sx*sx+sy*sy)*6*.664);r+=(c.r-r)*opacity;g+=(c.g-g)*opacity;b+=(c.b-b)*opacity;
                }
                r=ByteRound(r);g=ByteRound(g);b=ByteRound(b);
                double p=positions[y*320+x],w=Math.Sin(p+phase+.6*Math.Cos(p*.91-phase))*.5,next=p+1.0/9,w1=Math.Sin(next+phase+.6*Math.Cos(next*.91-phase))*.5;
                double q=p+w,sharp=2/Math.Abs(w-w1-1.0/9),colour=Math.Floor(q)+Clamp((q-Math.Floor(q)-.5)*sharp+.5)+.5;
                SamplePalette(colour/5,out double sr,out double sg,out double sb);
                r=Clamp(ByteRound(a*(1-a)+sr*a)+r*(1-a));g=Clamp(ByteRound(a*(1-a)+sg*a)+g*(1-a));b=Clamp(ByteRound(a*(1-a)+sb*a)+b*(1-a));
                if(mode>0)
                {
                    double luma=r*.299+g*.587+b*.114;
                    if(mode==1)r=g=b=luma;
                    else {double t=luma<.299?luma/.299:(luma-.299)/.701;r=luma<.299?t:1;g=b=luma<.299?0:t;}
                    r=Clamp(r-.6);g=Clamp(g-.6);b=Clamp(b-.6);
                }
                int dst=(y*320+x)*4;output[dst]=(byte)Math.Floor(r*255+.5);output[dst+1]=(byte)Math.Floor(g*255+.5);output[dst+2]=(byte)Math.Floor(b*255+.5);output[dst+3]=255;
            }
        }
    }
}
