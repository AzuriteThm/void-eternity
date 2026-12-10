using System;
namespace VisionStarchasers
{
    // scene_results_2023: static opaque gradient, moving bg_eventline BEFORE
    // its layer-end heat-haze/chroma filter. The older results overlay is hidden.
    public sealed class ResultBackdrop
    {
        readonly byte[] gradient,pattern,noise;
        readonly int patternWidth,patternHeight,noiseWidth,noiseHeight;
        readonly byte[] room=new byte[320*180*4];
        public ResultBackdrop(byte[] gradient,byte[] pattern,int width,int height,byte[] noise,int noiseWidth,int noiseHeight)
        {
            if(gradient.Length<320*180*4 || pattern.Length!=width*height*4 || noise.Length!=noiseWidth*noiseHeight*4)throw new ArgumentException("Invalid results layer dimensions");
            this.gradient=gradient;this.pattern=pattern;patternWidth=width;patternHeight=height;this.noise=noise;this.noiseWidth=noiseWidth;this.noiseHeight=noiseHeight;
            for(int i=3;i<320*180*4;i+=4)if(gradient[i]!=255)throw new ArgumentException("Results gradient must cover the underlying room");
        }
        static int Wrap(long x,int size)=>(int)((x%size+size)%size);
        public void Compose(double seconds,byte[] output)
        {
            long step=(long)Math.Floor(Math.Max(0,seconds)*60+1e-7);
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {
                int source=(Wrap(y+step,patternHeight)*patternWidth+Wrap(x+step,patternWidth))*4,destination=(y*320+x)*4,alpha=pattern[source+3];
                for(int c=0;c<3;c++)output[destination+c]=(byte)((pattern[source+c]*alpha+gradient[destination+c]*(255-alpha)+127)/255);
                output[destination+3]=255;
            }
        }
        double Noise(double x,double y,int channel)
        {
            int l=(int)Math.Floor(x),t=(int)Math.Floor(y);double fx=Math.Round((x-l)*256)/256,fy=Math.Round((y-t)*256)/256;
            int a=(Wrap(t,noiseHeight)*noiseWidth+Wrap(l,noiseWidth))*4+channel,b=(Wrap(t,noiseHeight)*noiseWidth+Wrap(l+1,noiseWidth))*4+channel;
            int c=(Wrap(t+1,noiseHeight)*noiseWidth+Wrap(l,noiseWidth))*4+channel,d=(Wrap(t+1,noiseHeight)*noiseWidth+Wrap(l+1,noiseWidth))*4+channel;
            return ((noise[a]*(1-fx)+noise[b]*fx)*(1-fy)+(noise[c]*(1-fx)+noise[d]*fx)*fy)/255-.5;
        }
        public void Render(double seconds,byte[] output,int[] sampleX=null,int[] sampleY=null)
        {
            if(output.Length!=320*180*4)throw new ArgumentException("Invalid results output dimensions");
            Compose(seconds,room);double time=Math.Floor(Math.Max(0,seconds)*60+1e-7)/60;
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {
                double nx=(x+.5)/100-.5,ny=(y+.5)/100+noiseHeight*.036*time-.5;
                double dx=Noise(nx,ny,0)*15,dy=Noise(nx,ny,1)*15;
                for(int c=0;c<3;c++)
                {
                    double spread=c==0?11:c==1?6:1;
                    int sx=Math.Max(0,Math.Min(319,(int)Math.Floor(x+.5+dx*spread))),sy=Math.Max(0,Math.Min(179,(int)Math.Floor(y+.5+dy*spread)));
                    if(sampleX!=null)sampleX[(y*320+x)*3+c]=sx;
                    if(sampleY!=null)sampleY[(y*320+x)*3+c]=sy;
                    output[(y*320+x)*4+c]=room[(sy*320+sx)*4+c];
                }
                output[(y*320+x)*4+3]=255;
            }
        }
    }
}
