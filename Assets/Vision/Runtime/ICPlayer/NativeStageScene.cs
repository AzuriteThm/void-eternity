using System;
using System.IO;
using System.Collections.Generic;
using InfinityCreatingPlayer.Play;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    [Serializable] sealed class NativeSceneLayer
    {
        public string name,sprite,alphaMod,visibleMod;
        public int depth;
        public long color;
        public bool visible,stretch,tileX,tileY;
        public float x,y,vx,vy,frame,fps;
        public NativeFilterLayer effect;
    }
    [Serializable] sealed class NativeSceneDefinition {public string stage,room;public NativeSceneLayer[] layers;}
    [Serializable] sealed class NativeActorDefinition {public string name,sprite;}
    [Serializable] sealed class NativeDialogueCue {public double time;public string speaker,text,rawText;public bool clear,modOnly;public NativeMod[] mods;}
    [Serializable] sealed class NativeDialogueScript {public string name;public NativeDialogueCue[] cues;}
    [Serializable] sealed class NativeDialogue {public string speaker,text;}
    [Serializable] sealed class NativeSceneTable
    {public NativeSceneDefinition[] scenes;public NativeActorDefinition[] actors;public NativeDialogueScript[] scripts;public string[] stopmotionBackgrounds,commands,picturedSpeech;public NativeDialogue[] dialogues;}

    // Original room layers and callback actors. All ages use chart time, so a
    // frozen frame, a seek and uninterrupted playback reconstruct the same scene.
    public sealed partial class NativeStageScene : IDisposable
    {
        static NativeSceneTable definitions;
        readonly Transform root;
        readonly SkinProvider skin;
        readonly List<SpriteRenderer> pool=new List<SpriteRenderer>();
        readonly List<Star> movingStars=new List<Star>();
        VsmTimeline timeline;
        NativeSceneDefinition definition;
        ModValueStore mods;
        int used;
        double ms,beat,simulatedMs;
        float starTimer;
        RenderTexture backdrop,mask,masked;
        Material multiply,quadMaterial,paint,plainSprite,inverseSprite,multiplySprite,xorSprite;
        Mesh quad;
        MeshRenderer quadRenderer;
        Sprite pixel;
        bool visible;
        struct Star {public float x,y,speed,angle;public double born;}
        public int ActiveIntroStars {get;private set;}
        public int ActiveMovingStars=>movingStars.Count;
        public int DrawnLayers {get;private set;}
        public int Density=1;

        public NativeStageScene(Transform parent,SkinProvider provider)
        {
            root=new GameObject("Native stage scene").transform;root.SetParent(parent,false);skin=provider;
            pixel=UnityEngine.Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),new Vector2(0,1),1);
            paint=new Material(Resources.Load<Shader>("ICPlayer/NativeScenePaint"));
            plainSprite=new Material(Shader.Find("Sprites/Default"));
            definitions??=JsonUtility.FromJson<NativeSceneTable>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Vivid/native-stage-scenes.json")));
        }
        public void SetVisible(bool value)
        {
            visible=value;root.gameObject.SetActive(value);
        }
        float V(string name,double fallback=0)=>string.IsNullOrEmpty(name)?(float)fallback:sceneCueMods.TryGetValue(name,out var cue)?(float)cue:(float)ModRead.At(mods,timeline,name,ms,fallback);
        static uint Hash(int seed)
        {uint x=unchecked((uint)seed)+0x9e3779b9u;x=(x^(x>>16))*0x85ebca6bu;x=(x^(x>>13))*0xc2b2ae35u;return x^(x>>16);}
        static float R(int seed,float min,float max)=>min+(Hash(seed)&0xffffff)/16777216f*(max-min);
        static Color C(long value,float alpha=-1)=>new Color((value&255)/255f,((value>>8)&255)/255f,((value>>16)&255)/255f,alpha<0?((value>>24)&255)/255f:alpha);
        SpriteRenderer Next(Sprite sprite,float x,float y,float sx,float sy,float angle,Color color,int depth)
        {
            if(sprite==null||color.a<=0||Mathf.Abs(sx)<.000001f||Mathf.Abs(sy)<.000001f)return null;
            if(guiDrawing){GuiSprite(sprite,x,y,sx,sy,angle,color);return null;}
            if(used==pool.Count)
            {var sr=new GameObject("Native scene sprite "+used).AddComponent<SpriteRenderer>();sr.transform.SetParent(root,false);pool.Add(sr);}
            var draw=pool[used++];draw.sprite=sprite;draw.color=color;draw.sortingOrder=-depth;draw.sharedMaterial=plainSprite;
            draw.transform.localPosition=new Vector3(x,180-y,0);draw.transform.localScale=new Vector3(sx,sy,1);
            draw.transform.localRotation=Quaternion.Euler(0,0,angle);draw.enabled=true;return draw;
        }
        void Sprite(string name,int frame,float x,float y,float sx,float sy,float angle,Color color,int depth)
        {Next(skin.NativeSprite(name+"_"+skin.NativeFrame(name,frame)),x,y,sx,sy,angle,color,depth);}
        void Box(float x,float y,float width,float height,Color color,int depth)=>Next(pixel,x,y,width,height,0,color,depth);

        public void Render(VsmTimeline chart,double time,ModValueStore store)
        {
            if(!visible)return;
            if(chart!=timeline)
            {
                timeline=chart;definition=Array.Find(definitions.scenes,s=>s.stage==chart?.ObjectName);
                if((chart?.ObjectName=="obj_self_gimmick"||chart?.ObjectName=="obj_stopmotion_gimmick")&&Native?.Entry==NativePlayEntry.Normal)definition=null;
                movingStars.Clear();simulatedMs=0;starTimer=0;
            }
            ms=time;beat=chart?.BeatAtTime(time)??0;mods=store;used=0;DrawnLayers=0;ActiveIntroStars=0;
            PrepareTimedSceneMods();
            foreach(var sr in pool)sr.enabled=false;
            HideFilteredLayers();
            if(quadRenderer!=null)quadRenderer.enabled=false;
            if(chart==null||chart.ObjectName=="obj_custom_gimmick")return;
            bool starcrashers=chart.ObjectName=="obj_starcrashers_gimmick";
            if(definition!=null)
            {
                if(starcrashers)DrawStarcrashers();
                else foreach(var layer in definition.layers)DrawLayer(layer,false);
            }
            switch(chart.ObjectName)
            {
                case "obj_self_gimmick" when Native?.Entry!=NativePlayEntry.Normal:DrawSelf();break;
                case "obj_stopmotion_gimmick" when Native?.Entry!=NativePlayEntry.Normal:DrawOperationBar();break;
                case "obj_sekaisen_gimmick":DrawSekaisen();break;
            }
            DrawActorsWorld();
            DrawNativeStageVideo();
        }
        float LayerAlpha(NativeSceneLayer layer)
        {
            bool show=string.IsNullOrEmpty(layer.visibleMod)?layer.visible:V(layer.visibleMod)!=0;
            if(!show)return 0;
            return Mathf.Clamp01(string.IsNullOrEmpty(layer.alphaMod)?C(layer.color).a:V(layer.alphaMod));
        }
        void DrawLayer(NativeSceneLayer layer,bool immediate)
        {
            float alpha=LayerAlpha(layer);if(alpha<=0)return;
            if(!immediate&&!string.IsNullOrEmpty(layer.effect?.shader)){DrawFilteredLayer(layer);return;}
            // FinalHit starts hidden and is enabled by the ending callback.
            if(layer.name=="FinalHit"&&!HasEvent("plaudite_ending_event"))return;
            Color tint=C(layer.color,alpha);DrawnLayers++;
            if(string.IsNullOrEmpty(layer.sprite))
            {if(immediate)Paint(Texture2D.whiteTexture,new Rect(0,0,320,180),tint);else Box(0,0,320,180,tint,layer.depth);return;}
            string spriteName=layer.sprite;
            if(timeline.ObjectName=="obj_stopmotion_gimmick"&&(layer.name=="sm_left_bg"||layer.name=="sm_right_bg"))
            {var change=LastEvent(layer.name=="sm_left_bg"?"sm_leftbg_frameset":"sm_rightbg_frameset");if(change!=null)spriteName=definitions.stopmotionBackgrounds[(int)(Hash(change.Order)%definitions.stopmotionBackgrounds.Length)];}
            int frame=skin.NativeFrame(spriteName,(int)(layer.frame+Math.Max(0,ms)*layer.fps/1000));
            var sprite=skin.NativeSprite(spriteName+"_"+frame);if(sprite==null)return;
            float width=sprite.rect.width,height=sprite.rect.height;
            float sx=layer.stretch?320/width:1,sy=layer.stretch?180/height:1;
            float x=layer.x+layer.vx*(float)(ms*.06),y=layer.y+layer.vy*(float)(ms*.06);
            if(layer.tileX)x=((x%width)+width)%width-width;
            if(layer.tileY)y=((y%height)+height)%height-height;
            for(float px=x;px<320;px+=layer.tileX?width:100000)
            for(float py=y;py<180;py+=layer.tileY?height:100000)
            {
                if(immediate)Paint(sprite.texture,new Rect(px,py,width*sx,height*sy),tint);
                else Next(sprite,px+sprite.pivot.x*sx,py+(height-sprite.pivot.y)*sy,sx,sy,0,tint,layer.depth);
            }
        }
        static RenderTexture Surface(string name)
        {var rt=new RenderTexture(320,180,0,RenderTextureFormat.ARGB32){name=name,filterMode=FilterMode.Point};rt.Create();return rt;}
        void EnsureMask()
        {
            if(backdrop!=null)return;
            backdrop=Surface("Native stage backdrop");mask=Surface("Native stage mask");masked=Surface("Native stage masked backdrop");
            multiply=new Material(Resources.Load<Shader>("ICPlayer/NativeSceneMask"));
            quadMaterial=new Material(Shader.Find("Unlit/Texture")){mainTexture=masked};
            var go=new GameObject("Native mask composite");go.transform.SetParent(root,false);
            quad=new Mesh{name="Native mask quad"};quad.vertices=new[]{new Vector3(0,0,0),new Vector3(320,0,0),new Vector3(320,180,0),new Vector3(0,180,0)};
            quad.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)};quad.triangles=new[]{0,2,1,0,3,2};
            go.AddComponent<MeshFilter>().sharedMesh=quad;quadRenderer=go.AddComponent<MeshRenderer>();quadRenderer.sharedMaterial=quadMaterial;quadRenderer.sortingOrder=-900;
        }
        void Paint(Texture texture,Rect rect,Color color)
        {Graphics.DrawTexture(rect,texture,new Rect(0,0,1,1),0,0,0,0,color,paint);}
        void MaskSprite(string name,int frame,float x,float y,float sx=1,float sy=1,float alpha=1,float angle=0)
        {
            if(alpha<=0||sx<=0||sy<=0)return;
            var sprite=skin.NativeSprite(name+"_"+skin.NativeFrame(name,frame));if(sprite==null)return;
            GL.PushMatrix();
            try
            {GL.MultMatrix(Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.Euler(0,0,-angle),new Vector3(sx,sy,1)));Paint(sprite.texture,new Rect(-sprite.pivot.x,-(sprite.rect.height-sprite.pivot.y),sprite.rect.width,sprite.rect.height),new Color(1,1,1,Mathf.Clamp01(alpha)));}
            finally{GL.PopMatrix();}
        }
        void DrawStarcrashers()
        {
            EnsureMask();var old=RenderTexture.active;bool srgb=GL.sRGBWrite;GL.PushMatrix();
            try
            {
                Graphics.SetRenderTarget(backdrop);GL.Clear(false,true,Color.black);GL.LoadPixelMatrix(0,320,180,0);
                for(int i=definition.layers.Length-1;i>=0;i--)
                    if(definition.layers[i].depth>900)DrawLayer(definition.layers[i],true);
                DrawLastHoursChecker();DrawCenterRects();DrawChorusDust();
                Graphics.SetRenderTarget(mask);GL.Clear(false,true,Color.black);GL.LoadPixelMatrix(0,320,180,0);
                MaskSprite("sp_scmask_town",0,0,0,1,1,V("chorus_town_alpha"));
                MaskSprite("sp_scmask_buildup",(int)V("buildup_cutin_frame"),0,0,1,1,V("buildup_cutin_alpha"));
                MaskSprite("sp_scmask_alli",0,50,102,1,1,V("chorus_satalli_alpha"));
                MaskSprite("sp_scmask_sat",0,213,97,1,1,V("chorus_satalli_alpha"));
                MaskSprite("sp_self_stargazing",1,0,0,1,1,V("stargaze_mask_sat_alpha"));
                MaskSprite("sp_self_stargazing_tsuki",1,160,0,1,1,V("stargaze_mask_tsuki_alpha"));
                foreach(var e in timeline.Events)
                {
                    double age=(ms-e.StartMs)/1000;if(age<0)continue;
                    if(e.Name=="spawn_star_mask"&&age<3)
                    {
                        float size=1.5f-(float)age*.5f,alpha=2-(float)age*.5f;
                        for(int side=0;side<2;side++)
                        {int seed=e.Order*23+side*101;MaskSprite("sp_sc_firework_star",0,Mathf.Floor(R(seed,5,106))+210*side,Mathf.Floor(R(seed+1,5,161)),size,size,alpha);ActiveIntroStars++;}
                    }
                    if(e.Name=="laser_spawn"&&age<1)
                    {
                        int seed=e.Order*41;float side=R(seed,0,1)>.5?207:0,x1=R(seed+1,0,110)+side,x2=R(seed+2,0,110)+side;
                        float width=12*(1-(float)age)*(1-(float)age);
                        // Draw a parallelogram; GML's line has independent top/bottom X.
                        
                        for(int y=0;y<180;y++)Paint(Texture2D.whiteTexture,new Rect(Mathf.Lerp(x1,x2,(y+10)/200f)-width/2,y,width,1),Color.white);
                    }
                }
                SimulateStars();
                foreach(var s in movingStars)
                {float age=(float)((ms-s.born)/1000);MaskSprite("sp_sc_firework_star",0,s.x,s.y,1,1,2-age*.5f,s.angle);}
                DrawChorusFireworks();
                multiply.SetTexture("_MaskTex",mask);Graphics.Blit(backdrop,masked,multiply);
            }
            finally{GL.PopMatrix();RenderTexture.active=old;GL.sRGBWrite=srgb;if(old!=null)GL.Viewport(new Rect(0,0,old.width,old.height));}
            quadRenderer.enabled=true;
            foreach(var layer in definition.layers)if(layer.depth<900)DrawLayer(layer,false);
        }
        void SimulateStars()
        {
            // Fixed chart-clock steps also reconstruct native timer emissions on seek.
            if(ms<simulatedMs){movingStars.Clear();simulatedMs=0;starTimer=0;}
            const double step=1000.0/120;
            while(simulatedMs+step<=ms)
            {
                simulatedMs+=step;float dt=(float)(step/1000),speed=(float)Historical("starspd_multiplier",simulatedMs,1);
                for(int i=movingStars.Count-1;i>=0;i--)
                {var s=movingStars[i];s.y+=s.speed*speed*dt*240;s.angle+=s.speed*speed*dt*240;movingStars[i]=s;if(s.y>185||simulatedMs-s.born>4000)movingStars.RemoveAt(i);}
                float interval=(float)Historical("starspawner_timer",simulatedMs,0);
                if(interval<=0)continue;starTimer-=dt*120;
                while(starTimer<=0)
                {
                    int seed=(int)Math.Round(simulatedMs*12)+movingStars.Count;float side=R(seed,0,1)>.5?210:0;
                    movingStars.Add(new Star{x=Mathf.Floor(R(seed+1,0,111))+side,y=-5,born=simulatedMs,speed=R(seed+2,(float)Historical("starspd_low",simulatedMs,3),(float)Historical("starspd_high",simulatedMs,5))});
                    starTimer+=Math.Max(.24f,interval);
                }
            }
        }
        void DrawCenterRects()
        {
            foreach(var e in timeline.Events)
            {
                float age=(float)((ms-e.StartMs)/1000);if(age<0||age>=1)continue;
                string name=e.Name=="spawn_centerrect_red"?"sp_sc_centerrect_red":e.Name=="spawn_centerrect_black"?"sp_sc_centerrect_black":null;
                if(name==null)continue;float t=1-Mathf.Pow(2,-10*age),width=161*t,height=91*t;
                var texture=skin.NativeTexture(name+"_"+skin.NativeFrame(name,Mathf.RoundToInt(5-4*t)));
                if(texture!=null)Paint(texture,new Rect(160-width,90-height,width*2,height*2),Color.white);
            }
        }
        bool HasEvent(string name)=>LastEvent(name)!=null;
        VsmEvent LastEvent(string name)
        {VsmEvent found=null;foreach(var e in timeline.Events)if(e.Name==name&&e.StartMs<=ms)found=e;return found;}
        void DrawLastWish()
        {
            var e=LastEvent("lwtext");if(e==null)return;float alpha=1,age=(float)(ms-e.StartMs);
            int frame=(int)e.To-1;
            if(frame==5)
            {alpha=Mathf.Clamp01(1-age/1000);VsmEvent previous=null;foreach(var row in timeline.Events)if(row.Name=="lwtext"&&row.StartMs<e.StartMs)previous=row;frame=(int)(previous?.To??1)-1;}
            float scaleY=1+.25f*Mathf.Pow(2,-10*age/333.333f);
            Sprite("sp_lastwish_text",frame,160,90,1,scaleY,0,new Color(1,1,1,alpha),-2000);
        }
        void DrawSelf()
        {
            Color Tint(float hue,float alpha)=>Color.HSVToRGB(Mathf.Repeat(hue*.708f,255)/255,.7f,.9f)*new Color(1,1,1,alpha);
            if(!HasEvent("self_destsg"))
            {
                Sprite("sp_self_stargazing",(int)V("self_satframe"),0,0,1,1,0,Tint(V("self_satcolor"),V("self_satalpha")),600);
                Sprite("sp_self_stargazing_tsuki",(int)V("self_tsukiframe"),160,0,1,1,0,Tint(V("self_tsukicolor"),V("self_tsukialpha")),600);
            }
            var grave=LastEvent("self_gravefg");
            if(grave!=null)Sprite("sp_self_grave",0,0,90,.25f,.25f*(1+.2f*Mathf.Pow(2,-10*Mathf.Clamp01((float)(ms-grave.StartMs)/8000))),0,Color.white,600);
            DrawOperationBar();
        }
        void DrawOperationBar()
        {
            int show=(int)V("sm_bar_show");if(show<=0||show>4)return;
            long[] colors=timeline.ObjectName=="obj_self_gimmick"?new long[]{14195968,1245069,6762751,3168255}:new long[]{14195968,1245069,3168255,6029567};
            var color=C(colors[show-1],1);
            Sprite("sp_stopmotion_opbar",0,98,65,1,1,0,color,201);
            Sprite("sp_stopmotion_opbar",1,98,65,1,V("sm_bar_progress"),0,color,201);
            string[] labels=timeline.ObjectName=="obj_self_gimmick"?new[]{"ANALYZING MEMORY DATA","COMPARING WAVELENGTH BYTEPOINTS","MATCHING WAVELENGTH ROUTES","PERFORMING MERGE OPERATIONS"}:new[]{"ANALYZING MEMORY DATA","COMPARING WAVELENGTH BYTEPOINTS","PERFORMING MERGE OPERATIONS","FINALIZING MERGE OPERATION"};
            Text(labels[show-1],210,136,color,201,40,10,"fnt_stopmotion");
            string percent=(V("sm_bar_progress")*100).ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+"%";
            Text(percent,97-Font("fnt_stopmotion").Measure(percent),158,color,201,0,10,"fnt_stopmotion");
        }
        void DrawSekaisen()
        {
            float alpha=V("track_alpha");Sprite("sp_sekaisen_track",0,107,1,1,1,0,new Color(1,1,1,alpha),-1100);
            Sprite("sp_sekaisen_point",0,100,1+V("sekaisen_arrow_point")*1.53f,1,1,0,new Color(1,1,1,alpha),-1101);
            Sprite("sp_sekaisen_point",0,100,1+V("sekaisen_target_point")*1.53f,1,1,0,new Color(1,1,1,alpha),-1101);
            Text("YOU",99-Font().Measure("YOU"),2+V("sekaisen_arrow_point")*1.53f,new Color(1,1,1,alpha),-1101);
            Text("TARGET",99-Font().Measure("TARGET"),2+V("sekaisen_target_point")*1.53f,new Color(1,1,1,alpha),-1101);
            float cg=V("eo_endcg");var tex=skin.NativeTexture("sp_cg_train_0");if(cg>0&&tex!=null)Sprite("sp_cg_train",0,0,0,320f/tex.width,180f/tex.height,0,new Color(1,1,1,cg),-1102);
        }
        public void Dispose()
        {
            DisposeActors();
            foreach(var rt in new[]{backdrop,mask,masked})if(rt!=null){rt.Release();UnityEngine.Object.Destroy(rt);}
            DisposeNativeDetails();
            DisposeNativeStageVideo();
            foreach(var value in new UnityEngine.Object[]{multiply,quadMaterial,paint,plainSprite,inverseSprite,multiplySprite,xorSprite,quad,pixel})if(value!=null)UnityEngine.Object.Destroy(value);
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}

namespace InfinityCreatingPlayer
{
    public sealed partial class Game
    {
        View.NativeStageScene nativeScene;
        void RenderNativeScene(bool inPlay)
        {
            nativeScene??=new View.NativeStageScene(transform,skin);nativeScene.SetVisible(inPlay);
            nativeScene.Native=app.Native;
            nativeScene.Density=settings.BackgroundParticleDensity;
            if(inPlay)nativeScene.Render(app.Vsm,app.GimmickTimeMs,app.Mods);
            if(inPlay&&app.Vsm?.ObjectName=="obj_starcrashers_gimmick")backgroundParticles.SetVisible(false);
        }
    }
}
