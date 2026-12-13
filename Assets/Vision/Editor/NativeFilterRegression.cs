using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    public static class NativeFilterRegression
    {
        [Serializable] sealed class Catalog {public Entry[] shaders;}
        [Serializable] sealed class Entry {public string name;public Uniform[] uniforms;}
        [Serializable] sealed class Uniform {public string name,type;}
        [Serializable] sealed class Fixtures {public ShaderFixture[] shaders;}
        [Serializable] sealed class ShaderFixture {public string name,sampler;public bool point;public FrameFixture[] cases;}
        [Serializable] sealed class FrameFixture {public Value[] uniforms;}
        [Serializable] sealed class Value {public string name;public float[] values;}
        public static void Compile()
        {
            string root=Directory.GetParent(Application.dataPath).FullName,folder=Path.Combine(root,"Validation/NativeFilters");Directory.CreateDirectory(folder);
            var report=new List<string>();var target=new RenderTexture(32,18,0);target.Create();
            try
            {
                var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Vivid/native-filter-shaders.json")));
                foreach(var entry in catalog.shaders)
                {
                    var shader=Shader.Find("InfinityCreatingPlayer/Native/"+entry.name);
                    if(shader==null||!shader.isSupported)throw new Exception("Native shader unavailable: "+entry.name);
                    var material=new Material(shader);
                    try
                    {
                        foreach(var u in entry.uniforms)
                        {
                            if(u.type=="sampler2D")material.SetTexture(u.name,Texture2D.whiteTexture);
                            else if(u.type.StartsWith("vec",StringComparison.Ordinal))material.SetVector(u.name,Vector4.one);
                            else material.SetFloat(u.name,1);
                        }
                        Graphics.Blit(Texture2D.whiteTexture,target,material);
                        foreach(var message in ShaderUtil.GetShaderMessages(shader))
                            if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)throw new Exception(entry.name+": "+message.message+" line "+message.line);
                        report.Add(entry.name+" compiled and executed");
                    }
                    finally{UnityEngine.Object.DestroyImmediate(material);}
                }
                File.WriteAllText(Path.Combine(folder,"compile.txt"),"PASS "+report.Count+" original native shaders\n"+string.Join("\n",report));
                if(File.Exists(Path.Combine(folder,"cases.json")))Compare(folder);
            }
            catch(Exception e){File.WriteAllText(Path.Combine(folder,"compile.txt"),"FAIL "+e+"\n"+string.Join("\n",report));}
            finally{target.Release();UnityEngine.Object.DestroyImmediate(target);}
        }
        static void Compare(string folder)
        {
            var report=new List<string>();bool pass=true;
            var input=new Texture2D(2,2,TextureFormat.RGBA32,false);input.LoadImage(File.ReadAllBytes(Path.Combine(folder,"input.png")));input.filterMode=FilterMode.Point;input.wrapMode=TextureWrapMode.Clamp;
            var target=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);target.Create();
            try
            {
                var fixtures=JsonUtility.FromJson<Fixtures>(File.ReadAllText(Path.Combine(folder,"cases.json")));
                foreach(var fixture in fixtures.shaders)
                {
                    string root=Path.Combine(folder,fixture.name);var material=new Material(Shader.Find("InfinityCreatingPlayer/Native/"+fixture.name));
                    var noise=new Texture2D(2,2,TextureFormat.RGBA32,false);noise.LoadImage(File.ReadAllBytes(Path.Combine(root,"noise.png")));noise.filterMode=fixture.point?FilterMode.Point:FilterMode.Bilinear;noise.wrapMode=fixture.point?TextureWrapMode.Clamp:TextureWrapMode.Repeat;
                    try
                    {
                        material.SetFloat("_MainTex_Point",1);
                        if(fixture.sampler!="none"){material.SetTexture(fixture.sampler,noise);material.SetFloat(fixture.sampler+"_Point",fixture.point?1:0);}
                        for(int index=0;index<fixture.cases.Length;index++)
                        {
                            foreach(var u in fixture.cases[index].uniforms)
                            {
                                if(u.values.Length==1)material.SetFloat(u.name,u.values[0]);
                                else {var v=Vector4.zero;for(int c=0;c<u.values.Length;c++)v[c]=u.values[c];material.SetVector(u.name,v);}
                            }
                            var old=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,Color.black);RenderTexture.active=old;Graphics.Blit(input,target,material);
                            var image=new Texture2D(320,180,TextureFormat.RGBA32,false);RenderTexture.active=target;image.ReadPixels(new Rect(0,0,320,180),0,0);image.Apply();RenderTexture.active=old;
                            var pixels=image.GetPixels32();byte[] expected=File.ReadAllBytes(Path.Combine(root,"reference"+index+".rgba"));long total=0;int large=0,max=0;
                            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
                            {
                                var p=pixels[(179-y)*320+x];int at=(y*320+x)*4;
                                void C(int a,int b){int e=Math.Abs(a-b);total+=e;max=Math.Max(max,e);if(e>4)large++;}
                                C(p.r,expected[at]);C(p.g,expected[at+1]);C(p.b,expected[at+2]);
                            }
                            double mean=total/(320d*180*3),fraction=large/(320d*180*3);bool good=mean<1&&fraction<.01;pass&=good;
                            report.Add($"{fixture.name} {index}: {(good?"PASS":"FAIL")} mean={mean:F6}/255 max={max} channels>4={fraction:P4}");
                            File.WriteAllBytes(Path.Combine(root,"unity"+index+".png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);
                        }
                    }
                    finally{UnityEngine.Object.DestroyImmediate(noise);UnityEngine.Object.DestroyImmediate(material);}
                }
                File.WriteAllText(Path.Combine(folder,"comparison.txt"),(pass?"PASS":"FAIL")+" original DXBC vs production Unity native shaders\n"+string.Join("\n",report));
            }
            finally{target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(input);}
        }
    }
}
