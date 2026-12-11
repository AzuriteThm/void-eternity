using System;
using System.Collections.Generic;
using UnityEngine;

namespace VisionStarchasers
{
    // Compose each complete native card once over the current GPU backdrop.
    // Fading its sprite and its text separately changes both opacity and colour.
    sealed class SoundscanCardRenderer:IDisposable
    {
        sealed class Card {public string key;public Texture2D image;public RenderTexture output;}
        readonly Dictionary<int,Card> cards=new Dictionary<int,Card>();
        readonly Material material;
        RenderTexture snapshot;
        public SoundscanCardRenderer()
        {var shader=Resources.Load<Shader>("Vision/SoundscanCard");if(shader==null || !shader.isSupported)throw new InvalidOperationException("Soundscan card compositor unavailable");material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};}
        public Texture Capture(IReadOnlyList<PixelCanvas.Quad> commands)
        {
            if(snapshot==null)snapshot=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            if(!snapshot.IsCreated() && !snapshot.Create())throw new InvalidOperationException("Soundscan confirmation backdrop failed");
            PixelCanvas.RenderQuads(commands,snapshot);return snapshot;
        }
        public Texture Render(int id,string key,int width,int height,Func<Color32[]> bake,Texture backdrop,Rect region,Color tint,float opacity)
        {
            if(!cards.TryGetValue(id,out var card))cards[id]=card=new Card();
            if(card.key!=key)
            {
                card.key=key;if(card.image!=null)UnityEngine.Object.Destroy(card.image);
                card.image=new Texture2D(width,height,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                var topDown=bake();var pixels=new Color32[topDown.Length];for(int y=0;y<height;y++)Array.Copy(topDown,y*width,pixels,(height-1-y)*width,width);
                card.image.SetPixels32(pixels);card.image.Apply(false);
            }
            return Composite(card,card.image,backdrop,region,tint,opacity);
        }
        public Texture Composite(int id,Texture foreground,Texture backdrop,Rect region,Color tint,float opacity)
        {
            if(!cards.TryGetValue(id,out var card))cards[id]=card=new Card();
            return Composite(card,foreground,backdrop,region,tint,opacity);
        }
        Texture Composite(Card card,Texture foreground,Texture backdrop,Rect region,Color tint,float opacity)
        {
            int width=foreground.width,height=foreground.height;
            if(card.output==null || card.output.width!=width || card.output.height!=height)
            {
                if(card.output!=null){card.output.Release();UnityEngine.Object.Destroy(card.output);}
                card.output=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            }
            if(!card.output.IsCreated() && !card.output.Create())throw new InvalidOperationException("Soundscan card surface failed");
            var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
            try
            {
                material.SetTexture("_Backdrop",backdrop);material.SetVector("_Region",new Vector4(region.x,region.y,region.width,region.height));material.SetVector("_Tint",tint);
                material.SetFloat("_Opacity",opacity);GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                Graphics.Blit(foreground,card.output,material);return card.output;
            }
            finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;GL.Viewport(new Rect(0,0,previous!=null?previous.width:Screen.width,previous!=null?previous.height:Screen.height));}
        }
        public void Dispose()
        {foreach(var c in cards.Values){if(c.image!=null)UnityEngine.Object.Destroy(c.image);if(c.output!=null){c.output.Release();UnityEngine.Object.Destroy(c.output);}}cards.Clear();if(snapshot!=null){snapshot.Release();UnityEngine.Object.Destroy(snapshot);}UnityEngine.Object.Destroy(material);}
    }
}
