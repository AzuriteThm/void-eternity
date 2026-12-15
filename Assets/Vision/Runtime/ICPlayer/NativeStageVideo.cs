using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    [Serializable] sealed class NativeMovieInfo {public int frames;public double fps;}
    public sealed partial class NativeStageScene
    {
        readonly Dictionary<int,Texture2D> movieFrames=new Dictionary<int,Texture2D>();
        readonly Queue<int> movieFrameOrder=new Queue<int>();
        NativeMovieInfo movieInfo;
        Material movieMaterial;
        int movieFrame=-1;
        public bool VideoPrepared=>movieFrame>=0;
        public string VideoState=>"native movie frame="+movieFrame+"; alpha="+V("video")+"; chart ms="+ms;
        void DrawNativeStageVideo()
        {
            if(timeline.ObjectName!="obj_unraveling_gimmick"||V("video")<=0)return;
            string folder=Path.Combine(Application.streamingAssetsPath,"Vivid/Video/UnravelingFrames");
            movieInfo??=JsonUtility.FromJson<NativeMovieInfo>(File.ReadAllText(Path.Combine(folder,"movie.json")));
            double start=0;foreach(var e in timeline.Events)if(e.Name=="video"&&e.To>0){start=e.StartMs;break;}
            movieFrame=(int)Math.Floor(Math.Max(0,ms-start)/1000*movieInfo.fps)%movieInfo.frames;
            if(!movieFrames.TryGetValue(movieFrame,out var texture))
            {
                texture=new Texture2D(2,2,TextureFormat.RGBA32,false){name="Native movie "+movieFrame,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                if(!texture.LoadImage(File.ReadAllBytes(Path.Combine(folder,movieFrame.ToString("D4")+".png"))))throw new IOException("Native movie frame decode failed: "+movieFrame);
                movieFrames[movieFrame]=texture;movieFrameOrder.Enqueue(movieFrame);
                while(movieFrameOrder.Count>8){int old=movieFrameOrder.Dequeue();UnityEngine.Object.Destroy(movieFrames[old]);movieFrames.Remove(old);}
            }
            DisplaySceneTexture("@unraveling-video",texture,500);
            var renderer=layerOutputs["@unraveling-video"];
            if(movieMaterial==null){UnityEngine.Object.Destroy(renderer.sharedMaterial);renderer.sharedMaterial=movieMaterial=new Material(paint);}
            movieMaterial.mainTexture=texture;movieMaterial.color=new Color(1,1,1,V("video"));
        }
        void DisposeNativeStageVideo()
        {foreach(var texture in movieFrames.Values)UnityEngine.Object.Destroy(texture);movieFrames.Clear();movieFrameOrder.Clear();}
    }
}
