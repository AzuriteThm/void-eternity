using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public struct NativeHitMarker {public double TimeMs,ErrorMs;public int Judge;}
    public sealed partial class NoteSkinView
    {
        internal void SampleNativeSkin(VsmTimeline chart,double ms)
        {
            if(chart==null||chart.ObjectName=="obj_custom_gimmick")return;
            if(chart.ObjectName=="obj_stargazers_gimmick")Skin=ms>=76128&&ms<=96758?3:0;
            if(chart.ObjectName=="obj_stopmotion_gimmick")Skin=Play.ModRead.At(Mods,chart,"stopmotionnoteskin",ms,0)!=0?1:0;
            if(chart.ObjectName=="obj_extendnova_gimmick"||chart.ObjectName=="obj_sekaisen_gimmick")Skin=Play.ModRead.At(Mods,chart,"en_whiteoverlay",ms,0)!=0?2:0;
        }
        public int SkinForNativeNote(double ms,bool holding)
        {
            // Pending-note Draw and pressed-hold Draw have different source
            // clocks. Preserve the incoming old/new notes during the transition.
            float seconds=(float)(ms/1000);
            if(!custom&&timeline?.ObjectName=="obj_stargazers_gimmick"&&!holding&&seconds>=76.128f)return seconds>96.758f?0:3;
            return Skin;
        }
    }
    public sealed partial class PlayfieldView
    {
        public double NativeAlignmentOffset=3;
        public int NativeSpawnThreshold;
        public bool NativeStoryRoom;
        int nativeNoteSkin;
        bool nativeStargazers;
        readonly List<SpriteRenderer> nativeGuides=new List<SpriteRenderer>();
        bool nativeStoryOverlay,nativeStoryOverlayHidden;
        public void RenderNativeGuides(VsmTimeline timeline,Play.ModValueStore store,double effectTime,double songTime)
        {
            nativeStargazers=timeline?.ObjectName=="obj_stargazers_gimmick";
            nativeStoryOverlay=NativeStoryRoom&&(timeline?.ObjectName=="obj_self_gimmick"||timeline?.ObjectName=="obj_stopmotion_gimmick");
            nativeStoryOverlayHidden=false;
            if(nativeStoryOverlay)foreach(var e in timeline.Events)
            {
                if(e.StartMs>effectTime)break;
                if(e.Name=="storycheck1")nativeStoryOverlayHidden=true;
                if(e.Name=="storycheck2"&&effectTime>e.StartMs)nativeStoryOverlayHidden=false;
            }
            noteSkins.SampleNativeSkin(timeline,songTime);
            foreach(var sr in nativeGuides)sr.enabled=false;
            if(!nativeStargazers)return;
            if(nativeGuides.Count==0)
            {
                for(int i=0;i<6;i++)
                {
                    var sr=new GameObject("Native Stargazers guide "+i).AddComponent<SpriteRenderer>();sr.transform.SetParent(root,false);
                    sr.sprite=skin.NativeSprite(i<5?"sp_stargazers_lanelines_0":"sp_stargazers_judgeline_0");
                    sr.sortingOrder=RenderPriority.DrivenLine;nativeGuides.Add(sr);
                }
            }
            for(int i=0;i<6;i++)
            {
                var sr=nativeGuides[i];sr.enabled=true;
                float value=(float)Play.ModRead.At(store,timeline,i<5?"sg_lanelines"+Math.Abs(i-2):"sg_judgeline",effectTime,0);
                sr.transform.position=new Vector3(i<5?114+23*i:160,36,0);
                sr.transform.localScale=i<5?new Vector3(1,value,1):new Vector3(value,1,1);
            }
            if(holdOverlayRenderer!=null){holdOverlayRenderer.sprite=skin.NativeSprite("sp_holdnote_overlay_stargazers_0");holdOverlayRenderer.transform.position=new Vector3(0,180,0);}
        }
        void UpdateNativeGuideVisibility()
        {
            if(nativeStoryOverlay&&holdOverlayRenderer!=null)holdOverlayRenderer.enabled=!nativeStoryOverlayHidden;
            if(!nativeStargazers)return;
            if(judgeLineRenderer!=null)judgeLineRenderer.enabled=false;
        }
    }
    public sealed partial class HitParticles {public bool Reduced;}
    public sealed partial class HudSpriteView
    {
        void DrawNativeTopLabel(in HudState state,bool includeFixed)
        {
            if(includeFixed&&!state.HideCombo&&state.JudgementGraph&&state.TopText==null)
            {
                var graph=skin.NativeTexture("sp_hit_display_0");
                if(graph!=null)DrawTexture(graph,120,24,graph.width,graph.height,new Color(1,1,1,state.ComboAlpha));
                if(state.GraphMarkers!=null)foreach(var hit in state.GraphMarkers)
                {
                    var marker=skin.NativeTexture("sp_hitdisplay_note_"+hit.Judge);if(marker==null)continue;
                    float alpha=Mathf.Clamp01((float)((1167-(state.NowMs-hit.TimeMs))/500))*state.ComboAlpha;
                    float x=160-(float)(hit.ErrorMs/35*7);
                    DrawTexture(marker,x,24,marker.width,marker.height,new Color(1,1,1,alpha));
                }
            }
            if(includeFixed&&state.LegacyJudgements&&state.Judge>=0&&!state.HideCombo)
            {
                string text=new[]{"A.CRITICAL","CRITICAL","GREAT","GOOD","FAILED"}[state.Judge];
                float alpha=Mathf.Clamp01((float)(13-state.JudgeAgeMs/1000*60));
                DrawText(body,text,160-body.Measure(text)/2,157,new Color(1,1,1,alpha));
            }
            if(includeFixed&&!string.IsNullOrEmpty(state.TopLabel)&&!state.HideCombo)
            {float width=body.Measure(state.TopLabel);DrawText(body,state.TopLabel,160-width/2,23,new Color(1,1,1,state.ComboAlpha));}
            if(includeFixed&&!state.HideCombo&&state.EarlyLateAlpha>0)
            {
                var color=state.EarlyLateEarly?new Color(1,0,110f/255,state.EarlyLateAlpha):new Color(1,140f/255,0,state.EarlyLateAlpha);
                DrawText(body,state.EarlyLateText,160-body.Measure(state.EarlyLateText)/2,155,color);
            }
            if(state.Mirror)DrawText(body,"MIRROR",3,18,new Color(1,0,.6f,1));
            if(state.GaugeFrame>=0)
            {
                var tint=new Color(1,1,1,state.UiAlpha);
                var outer=skin.NativeTexture("sp_challengegauge_outer_1");var inner=skin.NativeTexture("sp_challengegauge_inner_1");var label=skin.NativeTexture("sp_challengegauge_types_"+state.GaugeFrame);
                if(outer!=null)DrawTexture(outer,209,58,outer.width,outer.height,tint);
                float health=(float)Math.Max(0,Math.Min(1,state.GaugeHealth/100));
                if(inner!=null)DrawTexture(inner,211,160-inner.height*health,inner.width,inner.height*health,tint);
                if(label!=null)DrawTexture(label,225,93,label.width,label.height,tint);
                string text=Math.Ceiling(state.GaugeHealth).ToString();DrawText(body,text,217-body.Measure(text)/2,48,tint);
            }
        }
        public void DisposeHosted()
        {foreach(var s in ownedSprites)if(s!=null)UnityEngine.Object.Destroy(s);if(credits.Sheet!=null)UnityEngine.Object.Destroy(credits.Sheet);if(body.Sheet!=null)UnityEngine.Object.Destroy(body.Sheet);}
    }
    public sealed partial class HudView
    {
        void DrawNativeFixed(in HudState state)
        {
            EnsureFonts();if(state.HideCombo)return;
            float grid=Mathf.Min(Screen.width/320f,Screen.height/180f),origin=(Screen.width-320*grid)/2;
            if(state.JudgementGraph&&state.TopText==null&&Skin!=null)
            {
                var previousColor=GUI.color;
                void Draw(Texture2D texture,float x,float y,float alpha)
                {
                    if(texture==null)return;GUI.color=new Color(1,1,1,alpha);
                    GUI.DrawTexture(Grid(x,y,texture.width,texture.height,grid,origin),texture,ScaleMode.StretchToFill,true);
                }
                Draw(Skin.NativeTexture("sp_hit_display_0"),120,24,state.ComboAlpha);
                if(state.GraphMarkers!=null)foreach(var hit in state.GraphMarkers)
                {
                    float alpha=Mathf.Clamp01((float)((1167-(state.NowMs-hit.TimeMs))/500))*state.ComboAlpha;
                    Draw(Skin.NativeTexture("sp_hitdisplay_note_"+hit.Judge),160-(float)(hit.ErrorMs/35*7),24,alpha);
                }
                GUI.color=previousColor;
            }
            if(!string.IsNullOrEmpty(state.TopLabel))body.Draw(state.TopLabel,160-body.Measure(state.TopLabel)/2,23,grid,new Color(1,1,1,state.ComboAlpha),origin);
            if(state.EarlyLateAlpha>0)
            {
                var color=state.EarlyLateEarly?new Color(1,0,110f/255,state.EarlyLateAlpha):new Color(1,140f/255,0,state.EarlyLateAlpha);
                body.Draw(state.EarlyLateText,160-body.Measure(state.EarlyLateText)/2,155,grid,color,origin);
            }
        }
        public void DisposeHosted(){if(credits?.Sheet!=null)UnityEngine.Object.Destroy(credits.Sheet);if(body?.Sheet!=null)UnityEngine.Object.Destroy(body.Sheet);}
    }
    public sealed partial class SkinProvider
    {
        [Serializable] sealed class NativeSpriteInfo {public string name;public int width,height,originX,originY,frames;}
        [Serializable] sealed class NativeSpriteTable {public NativeSpriteInfo[] sprites;}
        NativeSpriteTable nativeSpriteInfo;
        public Texture2D NativeTexture(string name)=>InfoTexture("Play/"+name);
        public string NativeContentRoot=>contentRoot;
        public int NativeFrame(string name,int frame)
        {
            nativeSpriteInfo??=JsonUtility.FromJson<NativeSpriteTable>(File.ReadAllText(Path.Combine(contentRoot,"Play/sprites.json")));
            int count=Array.Find(nativeSpriteInfo.sprites,s=>s.name==name)?.frames??1;
            return ((frame%Math.Max(1,count))+Math.Max(1,count))%Math.Max(1,count);
        }
        public Texture2D MarenolNoise()
        {
            // sprite_get_texture returns the entire GameMaker page. MARENOL
            // samples its full UV range without applying sprite_get_uvs.
            var texture=LoadTexture("Play/marenol_noise_page",true,true);
            if(texture==null)throw new InvalidDataException("MARENOL noise texture page missing; run Tools/import_marenol_texture.py");
            texture.wrapMode=TextureWrapMode.Repeat;return texture;
        }
        public Sprite NativeSprite(string name)
        {
            string key="native/"+name;
            if(spriteCache.TryGetValue(key,out var sprite))return sprite;
            var texture=InfoTexture("Play/"+name);if(texture==null)return null;
            nativeSpriteInfo??=JsonUtility.FromJson<NativeSpriteTable>(File.ReadAllText(Path.Combine(contentRoot,"Play/sprites.json")));
            int separator=name.LastIndexOf('_');string baseName=name.Substring(0,separator);
            var metadata=Array.Find(nativeSpriteInfo.sprites,s=>s.name==baseName);
            Vector2 pivot=metadata==null?new Vector2(.5f,.5f):new Vector2((float)metadata.originX/texture.width,1-(float)metadata.originY/texture.height);
            sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),pivot,1,0,SpriteMeshType.FullRect);spriteCache[key]=sprite;return sprite;
        }
        public void DisposeHosted()
        {
            var sprites=new HashSet<Sprite>();foreach(var s in spriteCache.Values)if(s!=null&&sprites.Add(s))DestroyTexture(s);
            var textures=new HashSet<Texture2D>();foreach(var t in textureCache.Values)if(t!=null&&textures.Add(t))DestroyTexture(t);
            foreach(var t in chartImages.Values)if(t!=null&&textures.Add(t))DestroyTexture(t);
            ClearChartJacketCache();spriteCache.Clear();textureCache.Clear();chartImages.Clear();
        }
    }
}
