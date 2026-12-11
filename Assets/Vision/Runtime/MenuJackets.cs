using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        // Card strips never read/decode HD PNGs in OnGUI. Their whole catalogue
        // occupies 2.52 MiB; the original full-size images remain separate.
        readonly Dictionary<string,Texture2D> cardArt=new Dictionary<string,Texture2D>();
        readonly LinkedList<string> jacketCache=new LinkedList<string>();
        const long JacketBudget=64L*1024*1024;
        long jacketBytes;
        string requestedJacket="",displayedJacket="";
        UnityWebRequest jacketRequest;
        int jacketTicket;
        void LoadMenuCards()
        {
            LoadAnimatedJacketMetadata();
            foreach(string path in Directory.GetFiles(Path.Combine(Root,"CardArt"),"*.png"))
            {
                var image=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                if(!image.LoadImage(File.ReadAllBytes(path),true)){Destroy(image);throw new InvalidDataException(path);}
                cardArt.Add(Path.GetFileNameWithoutExtension(path),image);
            }
        }
        void TouchJacket(string name)
        {if(jacketCache.Last?.Value==name)return;jacketCache.Remove(name);jacketCache.AddLast(name);}
        void CacheJacket(string name,Texture2D image)
        {
            art.Add(name,image);jacketBytes+=(long)image.width*image.height*8;TouchJacket(name);TrimJackets();
        }
        void TrimJackets()
        {
            var node=jacketCache.First;
            while(jacketBytes>JacketBudget && node!=null)
            {
                var next=node.Next;string name=node.Value;
                if(name!=requestedJacket && name!=displayedJacket)
                {
                    var image=art[name];jacketBytes-=(long)image.width*image.height*8;
                    jacketCache.Remove(node);art.Remove(name);Destroy(image);
                }
                node=next;
            }
        }
        void RequestMenuJacket()
        {
            if(menuEntries.Count==0)return;
            string name="song_"+JacketKey+"_0";
            if(requestedJacket==name)return;
            requestedJacket=name;int ticket=++jacketTicket;jacketRequest?.Abort();
            if(art.ContainsKey(name)){displayedJacket=name;TouchJacket(name);TrimJackets();return;}
            StartCoroutine(new GuardedEnumerator(LoadMenuJacket(name,ticket),()=>ticket==jacketTicket,Fail));
        }
        IEnumerator LoadMenuJacket(string name,int ticket)
        {
            // Unity's texture download handler decodes on its worker thread.
            // Keep the last ready poster while this one arrives, never stall GUI.
            using(var request=UnityWebRequestTexture.GetTexture(new Uri(Path.Combine(Root,"Art",name+".png")).AbsoluteUri,false))
            {
                jacketRequest=request;request.timeout=30;
                try
                {
                    yield return request.SendWebRequest();
                    if(ticket!=jacketTicket)yield break;
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    var image=DownloadHandlerTexture.GetContent(request);
                    image.filterMode=image.width>100?FilterMode.Bilinear:FilterMode.Point;image.wrapMode=TextureWrapMode.Clamp;
                    displayedJacket=name;
                    // A non-menu draw may have synchronously requested this in
                    // the meantime; do not retain two copies of the same image.
                    if(art.ContainsKey(name)){Destroy(image);TouchJacket(name);TrimJackets();}
                    else CacheJacket(name,image);
                }
                finally{if(jacketRequest==request)jacketRequest=null;}
            }
        }
        Texture2D MenuJacket()=>AnimatedMenuJacket(art.TryGetValue(displayedJacket,out var image)?image:Texture2D.blackTexture);
        void DisposeMenuJackets()
        {
            ReleaseAnimatedJacket();jacketTicket++;jacketRequest?.Abort();
            foreach(var image in cardArt.Values)Destroy(image);cardArt.Clear();
        }
    }
}
