using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class NativeStageScene
    {
        readonly Dictionary<string,BitmapFont> fonts=new Dictionary<string,BitmapFont>();
        readonly Dictionary<(string,char),Sprite> letters=new Dictionary<(string,char),Sprite>();
        bool guiDrawing;
        float guiGrid,guiOrigin;
        double sgSimulation;
        float sgTimer,checkerY;
        VsmTimeline sgTimeline;
        int sgNextEvent;
        readonly List<GuiStar> sgStars=new List<GuiStar>();
        struct GuiStar {public float x,y,speed,rotation;public int frame;public double born;}

        BitmapFont Font(string name="fnt_monacovs")
        {
            if(fonts.TryGetValue(name,out var font))return font;
            string folder=Path.Combine(skin.NativeContentRoot,"Fonts");
            fonts[name]=font=BitmapFont.Load(Path.Combine(folder,name+".png"),Path.Combine(folder,name+".txt"));return font;
        }
        void Text(string text,float x,float y,Color color,int depth,float wrap=0,float lineHeight=10,string fontName="fnt_monacovs")
        {
            if(color.a<=0||string.IsNullOrEmpty(text))return;var font=Font(fontName);
            float pen=x,top=y;
            foreach(string line in text.Replace("\r","").Split('\n'))
            {
                foreach(string word in line.Split(' '))
                {
                    if(wrap>0&&pen>x&&pen+font.Measure(word)>x+wrap){pen=x;top+=lineHeight;}
                    foreach(char c in word+" ")
                    {
                        if(!font.TryGetGlyph(c,out var rect,out float advance,out _))continue;
                        if(!letters.TryGetValue((fontName,c),out var sprite))
                        {letters[(fontName,c)]=sprite=UnityEngine.Sprite.Create(font.Sheet,rect,new Vector2(0,1),1);}
                        Next(sprite,pen,top,1,1,0,color,depth);pen+=advance;
                    }
                }
                pen=x;top+=lineHeight;
            }
        }
        string Actor(string name)=>Array.Find(definitions.actors,a=>a.name==name)?.sprite;
        void ActorSprite(string name,int frame,float x,float y,float sx,float sy,Color color,int depth)
        {string sprite=Actor(name);if(!string.IsNullOrEmpty(sprite))Sprite(sprite,frame,x,y,sx,sy,0,color,depth);}
        void GuiSprite(Sprite sprite,float x,float y,float sx,float sy,float rotation,Color color)
        {
            var previous=GUI.matrix;var previousColor=GUI.color;
            try
            {
                var position=new Vector2(guiOrigin+x*guiGrid,y*guiGrid);
                GUI.matrix=previous*Matrix4x4.TRS(position,Quaternion.Euler(0,0,-rotation),new Vector3(sx,sy,1));
                GUI.color=color;
                var rect=new Rect(-sprite.pivot.x*guiGrid,-(sprite.rect.height-sprite.pivot.y)*guiGrid,sprite.rect.width*guiGrid,sprite.rect.height*guiGrid);
                var uv=new Rect(sprite.rect.x/sprite.texture.width,sprite.rect.y/sprite.texture.height,sprite.rect.width/sprite.texture.width,sprite.rect.height/sprite.texture.height);
                GUI.DrawTextureWithTexCoords(rect,sprite.texture,uv,true);
            }
            finally{GUI.matrix=previous;GUI.color=previousColor;}
        }
        void Line(float x1,float y1,float x2,float y2,float width,Color color,int depth,bool inverse=false)
        {
            if(width<=0)return;float angle=Mathf.Atan2(y2-y1,x2-x1);
            var renderer=Next(pixel,x1+Mathf.Sin(angle)*width/2,y1-Mathf.Cos(angle)*width/2,Vector2.Distance(new Vector2(x1,y1),new Vector2(x2,y2)),width,-angle*Mathf.Rad2Deg,color,depth);
            if(inverse&&renderer!=null)renderer.sharedMaterial=InverseSprite;
        }
        void DrawActorsWorld()
        {
            switch(timeline.ObjectName)
            {
                case "obj_astellion_gimmick":
                    foreach(var e in timeline.Events)if(e.Name=="astbars"&&ms>=e.StartMs&&ms-e.StartMs<100)
                        ActorSprite("o_astellion_bar",0,0,155-30*(int)e.To,1,1,new Color(1,1,1,.5f*(1-(float)(ms-e.StartMs)/100)),260);
                    break;
                case "obj_distortedfate_gimmick":Sprite("sp_lorelei_mountain",0,0,0,1,1,0,new Color(1,1,1,V("lr_mountain_bg")),250);break;
                case "obj_stopmotion_gimmick" when Native?.Entry!=NativePlayEntry.Normal:DrawCommands();break;
                case "obj_multigrode_gimmick":DrawMultiDialogue();break;
                case "obj_pictured_gimmick":DrawPictured();break;
                case "obj_stargazers_gimmick":DrawStargazersBackground();break;
                case "obj_sekaisen_gimmick":DrawSekaisenJacket();break;
                case "obj_extendnova_gimmick":
                    float hpAlpha=V("en_evildawn_hpbar_alpha");
                    Sprite("sp_extnova_hpbar",0,0,165,1,1,0,new Color(1,1,1,hpAlpha),-1000);
                    Sprite("sp_extnova_hpbar_fill",0,56,169,V("en_evildawn_hpbar_amount")/100,1,0,new Color(1,1,1,hpAlpha),-1000);break;
            }
            if(timeline.ObjectName=="obj_plaudite_gimmick"||timeline.ObjectName=="obj_extendnova_gimmick")DrawSlashes();
            DrawNativeRoomOverlay();
        }
        void DrawCommands()
        {
            var kill=LastEvent("sm_killcommand");var commands=new List<VsmEvent>();int serial=0;
            foreach(var e in timeline.Events)
            {
                if(e.StartMs>ms)break;if(e.Name!="sm_pushcommand")continue;
                if(kill==null||e.StartMs>kill.StartMs)commands.Add(e);serial++;
            }
            int count=commands.Count;
            for(int i=0;i<count;i++)
            {
                float y=3+10*(count-1-i);if(y>180)continue;
                int number=serial-count+i;string text=definitions.commands[number%definitions.commands.Length].ToUpperInvariant();
                Text(text,3,y,Color.green,201,0,10,"fnt_stopmotion");
            }
        }
        void DrawMultiDialogue()
        {
            Sprite("sp_af2024_multi_dialogue",0,160,78,1,V("dialogue_size"),0,Color.white,-1000);
            int id=(int)V("dialogue_id");if(id<0||id>=definitions.dialogues.Length)return;
            var dialogue=definitions.dialogues[id];var color=new Color(1,1,1,V("text_alpha"));
            Text(dialogue.speaker+" says:",35,50,color,-1001);
            if(HasEvent("refreshdialogue"))Text(dialogue.text,35,63,color,-1001,250,10);
        }
        void DrawPictured()
        {
            ActorSprite("o_pictured_flash",0,0,0,1,1,new Color(1,1,1,V("c_flash")),-1500);
            ActorSprite("o_pictured_1_speech",(int)V("1_speech"),160,90,1,1,Color.white,-1301);
            if(V("2_bg_pics",-1)>=0)
            {var change=LastEvent("2_bg_pics");ActorSprite("o_pictured_2_pics",(int)(Hash(change?.Order??0)%27),0,0,1,1,Color.white,750);}
            float size=V("2_dialbox_size");Sprite("sp_pictured_2_dialbox",0,160,170,size,size,0,Color.white,-1100);
            int circles=(int)V("2_dialbox_circles",-1);
            if(circles>=0)for(int i=0;i<12;i++)Sprite("sp_pictured_2_circ",i<circles?1:0,89+12*i,170,size,size,0,Color.white,-1101);
            int speech=(int)V("2_dialbox_speech");
            if(speech>0&&speech<=definitions.picturedSpeech.Length)
            {string txt=definitions.picturedSpeech[speech-1];PicturedText(txt,186,167,-1102);}
            foreach(var e in timeline.Events)
            {
                float age=(float)(ms-e.StartMs)/1000;if(e.Name!="2_dialbox_pulsar"||age<0||age>1/3f)continue;
                for(int side=0;side<2;side++)ActorSprite("o_pictured_2_pulsar",0,side==0?80-age*240:228+age*240,166,1,1,new Color(1,1,1,1-age*7.2f),-1101);
            }
            ActorSprite("o_pictured_3_holdguard",0,0,144,1,1,new Color(1,1,1,V("3_pinkbg_alph")),-600);
            DrawPicturedPixels();
        }
        void DrawSlashes()
        {
            foreach(var e in timeline.Events)
            {
                float age=(float)((ms-e.StartMs)/1000);if(age<0||age>=1)continue;
                bool plaudite=e.Name=="plaudite_slash_neutral"||e.Name=="plaudite_slash_saturday"||e.Name=="plaudite_slash_dawn";
                bool nova=e.Name=="en_slash_sat"||e.Name=="en_gun_dawn";if(!plaudite&&!nova)continue;
                Color color=C(e.Name=="plaudite_slash_neutral"?0:e.Name=="en_gun_dawn"?16711752:e.Name=="plaudite_slash_dawn"?16711731:14418175,1);
                int seed=e.Order*29;float width=12*(1-age)*(1-age);
                int copies=e.Name=="en_slash_sat"?Math.Max(1,(int)Math.Round(1+e.DurationMs/10,MidpointRounding.AwayFromZero)):1;
                for(int copy=0;copy<copies;copy++)
                {
                    int s=seed+copy*101;
                    if(nova&&(Hash(s)&1)==0)Line(R(s+1,0,320),-6,R(s+2,0,320),186,width,color,100,true);
                    else Line(-6,R(s+1,0,180),326,R(s+2,0,180),width,color,100,color.r+color.g+color.b>0);
                }
            }
        }
        void DrawStargazersBackground()
        {
            SimulateStargazers();
            float offset=((checkerY%180)+180)%180;
            for(int i=-1;i<2;i++)Sprite("sp_stargazers_checkers",0,0,offset+i*180,1,1,0,new Color(1,1,1,.5f),650);
            Sprite("sp_stargazers_bg",0,0,0,1,1,0,new Color(1,1,1,V("sg_bg_alpha")*.5f),651);
        }
        void SimulateStargazers()
        {
            if(sgTimeline!=timeline||ms<sgSimulation)
            {sgStars.Clear();sgSimulation=0;sgTimer=0;checkerY=0;sgNextEvent=0;sgTimeline=timeline;}
            const double step=1000.0/120;
            void Spawn(int seed,bool burst,int side)
            {
                float x=R(seed,side==0?0:211,side==0?110:321);
                sgStars.Add(new GuiStar{x=x,y=R(seed+1,burst?-10:-100,burst?90:80),speed=R(seed+2,(float)Historical("starspd_low",sgSimulation,1),(float)Historical("starspd_high",sgSimulation,2)),born=sgSimulation,frame=(int)(Hash(seed+3)%4)});
            }
            while(sgSimulation+step<=ms)
            {
                sgSimulation+=step;float dt=(float)(step/1000),pause=(float)Historical("star_pause",sgSimulation,1);
                checkerY-=(float)Historical("sg_bg_speed",sgSimulation,0)*dt*60;
                for(int i=sgStars.Count-1;i>=0;i--)
                {var star=sgStars[i];star.y+=star.speed*pause*dt*60;star.rotation+=star.speed*pause*dt*240;sgStars[i]=star;if(star.y>190)sgStars.RemoveAt(i);}
                while(sgNextEvent<timeline.Events.Count&&timeline.Events[sgNextEvent].StartMs<=sgSimulation)
                {
                    var e=timeline.Events[sgNextEvent++];
                    if(e.Name=="sides")sgStars.Clear();
                    if(e.Name=="starspawn")for(int i=0;i<Math.Min(200,e.To);i++){Spawn(e.Order*97+i*11,true,0);Spawn(e.Order*97+i*11+5,true,1);}
                }
                float interval=(float)Historical("sg_starspawner",sgSimulation,0);
                if(pause==0||interval<=0)continue;sgTimer-=dt*60;
                while(sgTimer<=0){int seed=(int)Math.Round(sgSimulation*12);Spawn(seed,false,(int)(Hash(seed)&1));sgTimer+=Math.Max(.001f,interval);}
            }
        }
        public void DrawGui(string playerName)
        {
            if(!visible||timeline==null||Event.current.type!=EventType.Repaint)return;
            guiGrid=Mathf.Min(Screen.width/320f,Screen.height/180f);guiOrigin=(Screen.width-320*guiGrid)/2;guiDrawing=true;
            try
            {
                switch(timeline.ObjectName)
                {
                    case "obj_lastwish_gimmick":DrawLastWish();break;
                    case "obj_stargazers_gimmick":
                        foreach(var s in sgStars)
                        {var color=Color.HSVToRGB(((s.x*.6f+180)*.7f)/255,128/255f,1);color.a=Mathf.Clamp01((float)(ms-s.born)/1000);Sprite("sp_sg_star",s.frame,s.x,s.y,1,1,s.rotation,color,0);}break;
                    case "obj_scarletdeath_gimmick":DrawHeartAttacks();break;
                    case "obj_tutorial_gimmick":Sprite("sp_tutorial_texts",(int)V("tutorialIndex"),V("tutorialX"),52,1,1,0,new Color(1,1,1,V("tutorialA")),0);break;
                    case "obj_starcrashers_gimmick":
                        Sprite("sp_sc_blackfade",0,0,0,1,1,0,new Color(1,1,1,V("blackfade_alpha")),0);
                        Sprite("sp_sc_grave1",0,0,0,.25f,.25f,0,new Color(1,1,1,V("end_gravescene1_alpha")),0);
                        Sprite("sp_sc_grave2",0,0,0,.25f,.25f,0,new Color(1,1,1,V("end_gravescene2_alpha")),0);break;
                    case "obj_multigrode_gimmick":Sprite("sp_af2024_fruitmemory",0,V("fruitmemoryx",-90),35,1,1,0,Color.white,0);break;
                    case "obj_extendnova_gimmick":case "obj_plaudite_gimmick":
                        Sprite("sp_extnova_cg",(int)V("supernova_cg_frame"),160,0,V("supernova_cg_xscale",1)/4,.25f,0,new Color(1,1,1,V("supernova_cg_alpha")),0);break;
                }
                DrawTimedDialogue(playerName);
            }
            finally{guiDrawing=false;}
        }
        void DrawHeartAttacks()
        {
            float[] xs={31,72,127,172,210,274},ys={94,92,92,92,90,91};
            for(int i=0;i<6;i++)
            {
                var e=LastEvent("heartattack"+(i+1));if(e==null)continue;float age=(float)(ms-e.StartMs);
                float alpha=Mathf.Clamp01(1-(age-400)/500),scale=1+.25f*Mathf.Pow(2,-10*age/333.333f);
                Sprite("sp_sd_heartattack"+(i+1),0,xs[i],ys[i],1,scale,0,new Color(1,1,1,alpha),0);
            }
        }
        NativeDialogueScript TimedScript()
        {
            if(timeline==null)return null;
            string scriptName=null;
            foreach(var e in timeline.Events)
            {
                if(e.StartMs>ms)break;
                if(e.Name.StartsWith("setup_co_en_s",StringComparison.Ordinal))scriptName="ss_en_story"+e.Name.Substring("setup_co_en_s".Length);
                if(e.Name.StartsWith("setup_co_sect",StringComparison.Ordinal))scriptName="ss_plaudite_sect"+e.Name.Substring("setup_co_sect".Length);
                if(e.Name=="setup_co"&&timeline.ObjectName=="obj_memories_gimmick")scriptName="ss_memories";
                if(e.Name=="ending_coroutine"&&timeline.ObjectName=="obj_starcrashers_gimmick")scriptName="ss_starcrashers";
                if(e.Name=="setup_co_end")scriptName=null;
            }
            return scriptName==null?null:Array.Find(definitions.scripts,s=>s.name==scriptName);
        }
        readonly Dictionary<string,double> sceneCueMods=new Dictionary<string,double>();
        void PrepareTimedSceneMods()
        {
            sceneCueMods.Clear();if(Native?.Entry==NativePlayEntry.Normal)return;
            var script=TimedScript();if(script==null)return;
            foreach(var cue in script.cues)
            {
                double time=cue.time*1000;if(time>ms||cue.mods==null)continue;
                foreach(var mod in cue.mods)
                {
                    bool reclaimed=false;
                    foreach(var e in timeline.Events)if(e.Name==mod.name&&e.StartMs<=ms&&e.StartMs+e.DurationMs>time){reclaimed=true;break;}
                    if(!reclaimed)sceneCueMods[mod.name]=mod.value;
                }
            }
        }
        void DrawTimedDialogue(string playerName)=>DrawTimedNativeDialogue(playerName);
        void DisposeActors()
        {
            foreach(var sprite in letters.Values)UnityEngine.Object.Destroy(sprite);
            foreach(var sprite in picturedLetters.Values)UnityEngine.Object.Destroy(sprite);
            foreach(var font in fonts.Values)if(font.Sheet!=null)UnityEngine.Object.Destroy(font.Sheet);
            DisposeLayerEffects();
            letters.Clear();fonts.Clear();picturedLetters.Clear();picturedAdvances.Clear();
        }
    }
}
