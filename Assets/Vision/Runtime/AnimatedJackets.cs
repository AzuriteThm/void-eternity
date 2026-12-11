using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace VisionStarchasers
{
    [Serializable] public sealed class AnimatedJacketCatalog {public AnimatedJacketInfo[] jackets;}
    [Serializable] public sealed class AnimatedJacketInfo {public string key;public int frames,width,height;public double selectionFps;}
    public static class JacketAnimationClock
    {
        public static int Frame(double seconds,int frames,double fps)=>frames<2 || seconds<=0?0:(int)(Math.Floor(seconds*fps+1e-7)%frames);
    }
    public sealed partial class PhaseOneGame
    {
        readonly Dictionary<string,AnimatedJacketInfo> animatedJackets=new Dictionary<string,AnimatedJacketInfo>();
        string animatedJacketKey="",animatedSelection="";
        Texture2D[] animatedJacketFrames;
        AnimatedJacketInfo animatedJacketInfo;
        UnityWebRequest animatedJacketRequest;
        int animatedJacketTicket;
        bool animatedJacketReady,animatedJacketLoading;
        double animatedJacketEpoch;
        void LoadAnimatedJacketMetadata()
        {
            var data=JsonUtility.FromJson<AnimatedJacketCatalog>(File.ReadAllText(Path.Combine(Root,"animated-jackets.json")));
            foreach(var info in data.jackets)
            {
                if(info.frames<2 || info.width<1 || info.height<1 || info.selectionFps<=0 ||
                   (long)info.frames*info.width*info.height*4>40L*1024*1024)throw new InvalidDataException("Unsupported animated jacket "+info.key);
                animatedJackets.Add(info.key,info);
            }
        }
        void UpdateAnimatedJacket()
        {
            string key=JacketKey,selection=Song.key+"/"+Chart.difficulty;
            if(key!=animatedJacketKey){ReleaseAnimatedJacket();animatedJacketKey=key;animatedJackets.TryGetValue(key,out animatedJacketInfo);}
            if(selection!=animatedSelection){animatedSelection=selection;animatedJacketEpoch=Now;}
            if(animatedJacketInfo==null)return;
            if(MenuRapidScrolling){ReleaseAnimatedJacket();return;}
            if(!animatedJacketLoading && !animatedJacketReady && art.ContainsKey("song_"+key+"_0"))
            {
                int ticket=++animatedJacketTicket;animatedJacketLoading=true;
                StartCoroutine(new GuardedEnumerator(LoadAnimatedJacket(animatedJacketInfo,ticket),()=>ticket==animatedJacketTicket,
                    e=>{ReleaseAnimatedJacket();Debug.LogWarning("Animated jacket unavailable: "+e.Message);}));
            }
        }
        IEnumerator LoadAnimatedJacket(AnimatedJacketInfo info,int ticket)
        {
            animatedJacketFrames=new Texture2D[info.frames];
            // Frame zero belongs to the existing still-poster LRU. Only the
            // selected sequence's remaining frames are retained, GPU-only.
            for(int i=1;i<info.frames;i++)
            {
                using(var request=UnityWebRequestTexture.GetTexture(new Uri(Path.Combine(Root,"Art","song_"+info.key+"_"+i+".png")).AbsoluteUri,true))
                {
                    animatedJacketRequest=request;request.timeout=30;
                    yield return request.SendWebRequest();if(ticket!=animatedJacketTicket)yield break;
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    var image=DownloadHandlerTexture.GetContent(request);
                    image.filterMode=image.width>100?FilterMode.Bilinear:FilterMode.Point;image.wrapMode=TextureWrapMode.Clamp;
                    animatedJacketFrames[i]=image;animatedJacketRequest=null;
                }
            }
            animatedJacketReady=true;animatedJacketLoading=false;animatedJacketEpoch=Now;
        }
        Texture2D AnimatedMenuJacket(Texture2D still)
        {
            if(!animatedJacketReady || displayedJacket!="song_"+animatedJacketKey+"_0")return still;
            int frame=JacketAnimationClock.Frame(Now-animatedJacketEpoch,animatedJacketFrames.Length,animatedJacketInfo.selectionFps);
            return frame==0?still:animatedJacketFrames[frame];
        }
        void ReleaseAnimatedJacket()
        {
            animatedJacketTicket++;animatedJacketRequest?.Abort();animatedJacketRequest=null;
            if(animatedJacketFrames!=null)foreach(var image in animatedJacketFrames)if(image!=null)Destroy(image);
            animatedJacketFrames=null;animatedJacketReady=animatedJacketLoading=false;animatedJacketKey="";animatedSelection="";animatedJacketInfo=null;
        }
    }
}
