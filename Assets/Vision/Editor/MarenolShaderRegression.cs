using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    [Serializable] sealed class MarenolShaderCases {public MarenolShaderCase[] cases;}
    [Serializable] sealed class MarenolShaderCase
    {public float time,offset,glitch,fish;public float[] move,sine,cosine,tangent;public MarenolShaderTwist[] twists;}
    [Serializable] sealed class MarenolShaderTwist {public float[] value;}
    public static class MarenolShaderRegression
    {
        public static void Run()
        {
            string root=Directory.GetParent(Application.dataPath).FullName,folder=Path.Combine(root,"Validation/Marenol");
            var shader=Shader.Find("InfinityCreatingPlayer/Marenol");var source=new Texture2D(2,2,TextureFormat.RGBA32,false);var noise=new Texture2D(2,2,TextureFormat.RGBA32,false);Material material=null;RenderTexture target=null;
            try
            {
                if(shader==null||!shader.isSupported)throw new Exception("MARENOL shader is missing or unsupported");
                foreach(var message in ShaderUtil.GetShaderMessages(shader))
                    if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)throw new Exception("MARENOL shader compile: "+message.message+" line "+message.line);
                source.LoadImage(File.ReadAllBytes(Path.Combine(folder,"input.png")));source.filterMode=FilterMode.Point;source.wrapMode=TextureWrapMode.Clamp;
                noise.LoadImage(File.ReadAllBytes(Path.Combine(folder,"original-noise-page.png")));noise.filterMode=FilterMode.Point;noise.wrapMode=TextureWrapMode.Repeat;
                material=new Material(shader);material.SetTexture("_NoiseTex",noise);
                var cases=JsonUtility.FromJson<MarenolShaderCases>(File.ReadAllText(Path.Combine(folder,"cases.json"))).cases;
                string report="";bool pass=true;
                var chart=InfinityCreatingPlayer.VsmTimeline.Parse("!obj:obj_marenol_gimmick",InfinityCreatingPlayer.VscParser.Parse(""),140);
                var mods=new InfinityCreatingPlayer.Play.ModValueStore();mods.Write("glitchamp",3);mods.Write("tana",2);mods.Write("fish",1);mods.Write("twa1",2);
                foreach(var difficulty in new[]{"OPENING","MIDDLE","FINALE"})
                {
                    var state=InfinityCreatingPlayer.Play.ProxyPostProcessSettings.Sample(chart,0,mods,difficulty);
                    double glitch=difficulty=="OPENING"?.6:difficulty=="MIDDLE"?.75:.999,tangent=difficulty=="OPENING"?.6:difficulty=="MIDDLE"?.9:1;
                    if(Math.Abs(state.Glitch-glitch)>1e-6||Math.Abs(state.Tan.x-tangent)>1e-6||Math.Abs(state.FishEye-.8)>1e-6||Math.Abs(state.Twist[0].z-1.2)>1e-6)throw new Exception("Incorrect source difficulty multipliers: "+difficulty);
                    report+="Source difficulty multipliers: "+difficulty+" PASS\n";
                }
                foreach(int scale in new[]{1,6})
                {
                int width=320*scale,height=180*scale;
                string output=scale==1?folder:Path.Combine(folder,"FullResolution");
                if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                target=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
                for(int index=0;index<cases.Length;index++)
                {
                    var c=cases[index];material.SetFloat("_ShaderTime",c.time);material.SetFloat("_GlitchOffset",c.offset);material.SetFloat("_Glitch",c.glitch);material.SetFloat("_FishEye",c.fish);
                    Vector4 V(float[] a)=>new Vector4(a[0],a[1],a.Length>2?a[2]:0,a.Length>3?a[3]:0);
                    material.SetVector("_Move",V(c.move));material.SetVector("_Sin",V(c.sine));material.SetVector("_Cos",V(c.cosine));material.SetVector("_Tan",V(c.tangent));
                    for(int t=0;t<4;t++)material.SetVector("_Twist"+(t+1),V(c.twists[t].value));
                    var old=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,Color.black);RenderTexture.active=old;
                    Graphics.Blit(source,target,material);
                    var image=new Texture2D(width,height,TextureFormat.RGBA32,false);RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();RenderTexture.active=old;
                    var pixels=image.GetPixels32();byte[] expected=File.ReadAllBytes(Path.Combine(output,"reference"+index+".rgba"));long total=0;int large=0,max=0;
                    for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                    {
                        var actual=pixels[(height-1-y)*width+x];int at=(y*width+x)*4;
                        void Channel(int value,int reference){int error=Math.Abs(value-reference);total+=error;max=Math.Max(max,error);if(error>4)large++;}
                        Channel(actual.r,expected[at]);Channel(actual.g,expected[at+1]);Channel(actual.b,expected[at+2]);
                    }
                    double mean=total/((double)width*height*3),fraction=large/((double)width*height*3);report+=$"{width}x{height} case {index}: mean={mean:F6}/255 max={max}/255 channels>4={fraction:P4}\n";
                    File.WriteAllBytes(Path.Combine(output,"unity"+index+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
                    if(mean>1||fraction>.01)pass=false;
                }
                }
                File.WriteAllText(Path.Combine(folder,"unity-shader-result.txt"),(pass?"PASS":"FAIL")+" original DXBC vs production Unity MARENOL shader\n"+report);
            }
            catch(Exception e){File.WriteAllText(Path.Combine(folder,"unity-shader-result.txt"),"FAIL "+e);}
            finally{if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}if(material!=null)UnityEngine.Object.DestroyImmediate(material);UnityEngine.Object.DestroyImmediate(source);UnityEngine.Object.DestroyImmediate(noise);}
        }
    }
}
