using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VisionStarchasers
{
    public sealed partial class PhaseOneGame
    {
        Color32[][] packCardPixels;
        PackSummary[] packSummaries;
        Texture2D packPageTexture;
        readonly Color32[] packPagePixels=new Color32[320*180];
        double packPageEpoch,packMoveEpoch;
        float packOffset,packFromOffset;
        bool packClosing;
        float PackFade=>packClosing?1-Mathf.Sin(Mathf.Clamp01((float)((Now-packPageEpoch)/.5))*Mathf.PI*.5f):Mathf.Sin(Mathf.Clamp01((float)((Now-packPageEpoch)/.5))*Mathf.PI*.5f);
        float PackBackdropBrightness=>menuPopup==1?(menuShatter?.6f*PackFade:1-.4f*PackFade):(menuShatter?0:1);
        void OpenPackSelect()
        {
            menuPopup=1;popupRow=profile.pack;popupRepeat.Reset();CancelOriginLink();
            packClosing=false;packPageEpoch=packMoveEpoch=Now;packOffset=packFromOffset=-70*popupRow;
            BakePackCards();MenuSound("sfx_songsel_cursor");
        }
        void BakePackCards()
        {
            packCardPixels=new Color32[nativePacks.Length][];packSummaries=new PackSummary[nativePacks.Length];
            var frame=art["sp_pack_object_0"].GetPixels32();var mask=art["sp_pack_gradient_0"].GetPixels32();
            for(int i=0;i<nativePacks.Length;i++)
            {
                var pack=nativePacks[i];var card=new Color32[260*60];packCardPixels[i]=card;
                for(int y=0;y<60;y++)Array.Copy(frame,(59-y)*260,card,y*260,260);
                Color32 top=MenuColor(pack.color1),bottom=MenuColor(pack.color2);
                for(int y=0;y<54;y++)for(int x=0;x<254;x++)
                {
                    float t=(y+.5f)/54;float opacity=1-mask[(53-y)*254+x].a/255f;
                    // GameMaker's surface uses SrcAlpha for its alpha channel
                    // too: overlaying the gradient leaves A = 1-a+a*a. The
                    // resulting surface is then alpha-blended over the room.
                    byte alpha=(byte)Mathf.RoundToInt((opacity+(1-opacity)*(1-opacity))*255);
                    card[(y+3)*260+x+3]=new Color32((byte)Mathf.RoundToInt(Mathf.Lerp(top.r,bottom.r,t)*opacity),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(top.g,bottom.g,t)*opacity),(byte)Mathf.RoundToInt(Mathf.Lerp(top.b,bottom.b,t)*opacity),alpha);
                }
                var summary=PackSelectLogic.Summarize(catalog,profile,pack,difficultySelection.Primary,difficultySelection.Secondary);packSummaries[i]=summary;
                scoreFont.RasterText(card,260,60,pack.name,130,3,1);
                MenuFont.RasterText(card,260,60,pack.description,130,20,1);
                MenuFont.RasterText(card,260,60,"FC",60,34,1);MenuFont.RasterText(card,260,60,"AC",130,34,1);
                MenuFont.RasterText(card,260,60,"Total Score",200,34,1);
                MenuFont.RasterText(card,260,60,summary.fullCombos+"/"+summary.charts,60,44,1);
                MenuFont.RasterText(card,260,60,summary.allCriticals+"/"+summary.charts,130,44,1);
                MenuFont.RasterText(card,260,60,summary.score.ToString(System.Globalization.CultureInfo.InvariantCulture),200,44,1);
            }
        }
        void MovePack(int step,bool wrap=true)
        {
            if(packClosing || step==0)return;
            int next=wrap?SongMenuLogic.Wrap(popupRow+step,nativePacks.Length):Mathf.Clamp(popupRow+step,0,nativePacks.Length-1);
            if(next==popupRow)return;
            packFromOffset=packOffset;packMoveEpoch=Now;popupRow=next;MenuSound("sfx_songsel_cursor");
        }
        void ClosePackSelect(bool apply)
        {
            if(packClosing)return;
            // Empty Favorites/locked collections remain selectable for review,
            // but Enter follows the source's nonempty-pack confirmation rule.
            if(apply && packSummaries[popupRow].charts==0){BootSound("buzzer");return;}
            if(apply)
            {profile.pack=popupRow;animatedSelection="";RebuildMenuEntries();StopPreview();Save();MenuSound("sfx_songsel_select");}
            packClosing=true;packPageEpoch=Now;popupRepeat.Reset();sortPressed=-1;
        }
        void UpdatePackSelect()
        {
            if(packClosing){if(Now-packPageEpoch>=.5)menuPopup=0;return;}
            int d=popupRepeat.Poll(KeyboardHeld(Key.DownArrow)?1:KeyboardHeld(Key.UpArrow)?-1:0,Now);
            MovePack(d);
            if(Mouse.current!=null)
            {
                float scroll=Mouse.current.scroll.ReadValue().y;if(Math.Abs(scroll)>.01)MovePack(scroll<0?1:-1,false);
                if(Mouse.current.leftButton.wasPressedThisFrame)
                {
                    var p=MainMousePosition();
                    if(p.x>=30 && p.x<290)
                        for(int i=0;i<nativePacks.Length;i++)if(p.y>=60+i*70+packOffset && p.y<120+i*70+packOffset)
                        {if(i==popupRow)ClosePackSelect(true);else MovePack(i-popupRow,false);return;}
                }
            }
            if(Down(Key.Enter))ClosePackSelect(true);
            if(Down(Key.Escape) || Down(Key.W))ClosePackSelect(false);
        }
        void DrawPackSelect()
        {
            if(Event.current.type!=EventType.Repaint)return;
            double time=Math.Clamp((Now-packMoveEpoch)/.25,0,1);packOffset=Mathf.Lerp(packFromOffset,-70*popupRow,(float)(1-(1-time)*(1-time)));
            if(packPageTexture==null)packPageTexture=new Texture2D(320,180,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            float brightness=PackBackdropBrightness;
            for(int y=0;y<180;y++)for(int x=0;x<320;x++)
            {int at=(y*320+x)*4;packPagePixels[(179-y)*320+x]=new Color32((byte)Mathf.RoundToInt(menuBackdropPixels[at]*brightness),
                (byte)Mathf.RoundToInt(menuBackdropPixels[at+1]*brightness),(byte)Mathf.RoundToInt(menuBackdropPixels[at+2]*brightness),255);}
            for(int i=0;i<nativePacks.Length;i++)
            {
                int top=Mathf.RoundToInt(60+70*i+packOffset);if(top+60<0 || top>=180)continue;
                float alpha=i==popupRow?1:.6f;var card=packCardPixels[i];
                for(int y=Math.Max(0,-top);y<60 && top+y<180;y++)for(int x=0;x<260;x++)
                {
                    int at=(179-top-y)*320+30+x;var bg=packPagePixels[at];var ink=card[y*260+x];float coverage=alpha*ink.a/255f;
                    packPagePixels[at]=new Color32((byte)Mathf.RoundToInt(bg.r+(ink.r-bg.r)*coverage),
                        (byte)Mathf.RoundToInt(bg.g+(ink.g-bg.g)*coverage),(byte)Mathf.RoundToInt(bg.b+(ink.b-bg.b)*coverage),255);
                }
            }
            packPageTexture.SetPixels32(packPagePixels);packPageTexture.Apply(false);
            GUI.color=new Color(1,1,1,PackFade);PixelCanvas.DrawTexture(new Rect(0,0,320,180),packPageTexture);GUI.color=Color.white;
        }
        void DisposePackSelect(){if(packPageTexture!=null)Destroy(packPageTexture);packCardPixels=null;packSummaries=null;}
    }
}
