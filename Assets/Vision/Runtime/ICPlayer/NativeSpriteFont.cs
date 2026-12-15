using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeStageScene
    {
        readonly Dictionary<char,Sprite> picturedLetters=new Dictionary<char,Sprite>();
        readonly Dictionary<char,float> picturedAdvances=new Dictionary<char,float>();
        float PicturedAdvance(char c)
        {
            if(picturedAdvances.TryGetValue(c,out float advance))return advance;
            var texture=skin.NativeTexture("sp_pictured_font_"+Mathf.Clamp(c-32,0,94));
            var colors=texture.GetPixels32();int left=texture.width,right=-1,bottom=texture.height,top=-1;
            for(int y=0;y<texture.height;y++)for(int x=0;x<texture.width;x++)
                if(colors[y*texture.width+x].a>0){left=Mathf.Min(left,x);right=Mathf.Max(right,x);bottom=Mathf.Min(bottom,y);top=Mathf.Max(top,y);}
            if(right>=left)
                picturedLetters[c]=UnityEngine.Sprite.Create(texture,new Rect(left,bottom,right-left+1,top-bottom+1),new Vector2(0,1),1);
            advance=right>=left?right-left+3:4;picturedAdvances[c]=advance;return advance;
        }
        void PicturedText(string text,float center,float y,int depth)
        {
            float width=0;foreach(char c in text)width+=PicturedAdvance(c);
            float x=center-width/2;
            foreach(char c in text)
            {if(picturedLetters.TryGetValue(c,out var glyph))Next(glyph,x,y,1,1,0,Color.white,depth);x+=PicturedAdvance(c);}
        }
    }
}
