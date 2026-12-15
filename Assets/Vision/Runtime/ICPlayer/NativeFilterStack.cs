using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using InfinityCreatingPlayer.Play;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    [Serializable] public sealed class NativeFilterProperty {public string name,kind,value;}
    [Serializable] public sealed class NativeFilterLayer {public string name,shader;public int depth;public bool visible;public NativeFilterProperty[] properties;}
    [Serializable] public sealed class NativeFilterRoom {public string name;public NativeFilterLayer[] layers;}
    [Serializable] sealed class NativeFilterRooms {public NativeFilterRoom[] rooms;}

    // The original room FX run before Draw GUI; dedicated stage shaders run
    // after proxy composition. Keep these two steps explicit and ordered.
    public sealed partial class NativeFilterStack : IDisposable
    {
        static NativeFilterRooms rooms;
        readonly SkinProvider skin;
        readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        readonly Dictionary<string,RenderTexture> surfaces=new Dictionary<string,RenderTexture>();
        readonly List<string> applied=new List<string>();
        VsmTimeline timeline;ModValueStore mods;double time;string difficulty,obj,mainShader;
        NativeFilterRoom room;
        public IReadOnlyList<string> Applied=>applied;
        public bool Active{get;private set;}
        public bool StoryRoom;
        public float Glow=>V(obj=="obj_lastwish_gimmick"?"glow":"fx_glow");
        float V(string name,double fallback=0)=> (float)ModRead.At(mods,timeline,name,time,fallback);
        public NativeFilterStack(SkinProvider provider){skin=provider;}

        public bool Sample(VsmTimeline source,ModValueStore values,double ms,string diff)
        {
            timeline=source;mods=values;time=ms;difficulty=diff;obj=source?.ObjectName;applied.Clear();
            // MARENOL retains the independently verified dedicated path. Custom
            // Songs Mod retains the complete supplied IC implementation.
            if(obj==null||obj=="obj_custom_gimmick"||obj=="obj_marenol_gimmick"){Active=false;return false;}
            mainShader=MainShader();
            string roomName=RoomName();
            if(rooms==null)rooms=JsonUtility.FromJson<NativeFilterRooms>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Vivid/native-filter-rooms.json")));
            room=Array.Find(rooms.rooms,r=>r.name==roomName);
            Active=mainShader!=null||NativeTvEnabled()||(room!=null&&Array.Exists(room.layers,Enabled));
            return Active;
        }
        string MainShader()
        {
            switch(obj)
            {
                case "obj_unraveling_gimmick":case "obj_distortedfate_gimmick":case "obj_astellion_gimmick":case "obj_sekaisen_gimmick":return "shader_unraveling_main";
                case "obj_aleph_gimmick":case "obj_extendnova_gimmick":case "obj_plaudite_gimmick":return "shader_supernova_main";
                case "obj_ram_gimmick":return "shader_ram_main";
                case "obj___gimmick":return "shader___main";
                case "obj_times_gimmick":return "shader_times_main";
                case "obj_pictured_gimmick":return V("c_shader")!=0?"shader_times_main":"shader_unraveling_main";
                case "obj_dracula_gimmick":return "sh_dracula_jpeg";
                case "obj_angelstar_gimmick":case "obj_scarletdeath_gimmick":return V("shadermode")==1?"shader_supernova_main":V("shadermode")==2?"shader_ram_main":"shader_unraveling_main";
                default:return null;
            }
        }
        string RoomName()
        {
            switch(obj)
            {
                case "obj_lastwish_gimmick":return "scene_gameplay_lastwish";
                case "obj_angelstar_gimmick":return "scene_gameplay_angelstar";
                case "obj_scarletdeath_gimmick":return "scene_gameplay_scarletdeath";
                case "obj_extendnova_gimmick":return "scene_gameplay_extendnova";
                case "obj_sekaisen_gimmick":return "scene_gameplay_sekaisen";
                case "obj_plaudite_gimmick":return "scene_gameplay_plaudite";
                case "obj_starcrashers_gimmick":return "scene_gameplay_starcrashers";
                case "obj_multigrode_gimmick":return "scene_gameplay_firstbreath";
                default:return "scene_gameplay";
            }
        }
        bool Enabled(NativeFilterLayer layer)
        {
            if(obj=="obj_plaudite_gimmick"&&V("plaudite_disable_jacket")!=0&&(layer.name=="Effect_1"||layer.name=="glow"))return false;
            switch(layer.shader=="@glow"?"@glow":layer.name)
            {
                case "@glow":return Math.Abs(Glow)>.0001f;
                case "FX_film":return V("fx_film")!=0;
                case "FX_contrast":return Math.Abs(1-V("fx_contrast",1))>.0001;
                case "FX_chroma":return V("fx_chroma_distort")!=0;
                case "FX_hue":return V("fx_hue_hue")!=0||V("fx_hue_saturation",1)!=1;
                case "FX_edge":return V("fx_edge")!=0;
                case "FX_posterize":return V(obj=="obj_extendnova_gimmick"?"en_posterize_vis":"fx_posterize_vis")!=0;
                case "FX_twirl":return V("fx_twirl")!=0;
                case "FX_underwater":return V("fx_underwater")!=0;
                case "FX_zoom":return V("fx_zoom")!=0;
                case "FX_red":return V("fx_red")!=0;
                case "Effect_2" when obj=="obj_lastwish_gimmick":return V("film")!=0;
                case "Effect_3" when obj=="obj_lastwish_gimmick":return V("lwchroma")!=0;
                case "Effect_1" when room?.name=="scene_gameplay":return false;
                default:return layer.visible;
            }
        }
        public RenderTexture ApplyRoom(RenderTexture source,int channel,Func<RenderTexture,RenderTexture> glow)
        {
            if(!Active||room==null||source==null)return source;
            foreach(var layer in room.layers)
            {
                if(!Enabled(layer))continue;
                if(channel==0&&layer.depth>0)continue; // already drawn between world depth bands
                string key="room/"+channel+"/"+layer.name;
                var target=Surface(key,source.width,source.height);
                if(layer.shader=="@glow")
                {
                    if(glow==null)continue;
                    Graphics.Blit(glow(source),target);source=target;applied.Add("glow");continue;
                }
                var material=Material(layer.shader);SetRoomProperties(material,layer);SetRoomMods(material,layer);
                Graphics.Blit(source,target,material);source=target;applied.Add(layer.shader+":"+layer.name);
            }
            // o_lastwish_cover (sp_tint) is at -1700, above old film (-1600).
            if(obj=="obj_lastwish_gimmick"&&V("lwcover")>0)
            {
                var m=Material("white_cover");m.SetFloat("_Alpha",V("lwcover"));
                var target=Surface("cover/"+channel,source.width,source.height);Graphics.Blit(source,target,m);source=target;applied.Add("lwcover");
            }
            return source;
        }
        public RenderTexture PrepareRoomSource(Camera camera,RenderTexture source)
        {
            if(camera==null||room==null||!room.layers.Any(l=>l.depth>0&&Enabled(l)))return source;
            // Background effects (e.g. jacket contrast/zoom/blur) occur behind
            // the notes. Render the actual depth bands around each effect instead
            // of blurring/recolouring an already combined playfield.
            var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.gameObject.activeInHierarchy).ToArray();
            var oldTarget=camera.targetTexture;var oldClear=camera.clearFlags;
            var target=Surface("depth-bands",source.width,source.height);Clear(target);int previous=int.MinValue;
            try
            {
                camera.clearFlags=CameraClearFlags.Depth;
                foreach(var layer in room.layers.Where(l=>l.depth>0&&Enabled(l)))
                {
                    int end=-layer.depth;
                    foreach(var r in renderers)r.enabled=r.sortingOrder>=previous&&r.sortingOrder<end;
                    camera.targetTexture=target;camera.Render();
                    var material=Material(layer.shader);SetRoomProperties(material,layer);SetRoomMods(material,layer);
                    var filtered=Surface("depth/"+layer.name,source.width,source.height);Graphics.Blit(target,filtered,material);Graphics.Blit(filtered,target);
                    previous=end;applied.Add(layer.shader+":"+layer.name);
                }
                foreach(var r in renderers)r.enabled=r.sortingOrder>=previous;
                camera.targetTexture=target;camera.Render();return target;
            }
            finally{foreach(var r in renderers)if(r!=null)r.enabled=true;camera.targetTexture=oldTarget;camera.clearFlags=oldClear;}
        }
        public RenderTexture ApplyFinal(RenderTexture source)
        {
            if(!Active)return source;
            float grid=Mathf.Min(Screen.width/320f,Screen.height/180f);
            int width=Mathf.Max(1,Mathf.FloorToInt(320*grid)),height=Mathf.Max(1,Mathf.FloorToInt(180*grid));
            Material material;RenderTexture target;
            if(mainShader!=null)
            {material=Material(mainShader);SetMainProperties(material,mainShader);target=Surface("main",width,height);Clear(target);Graphics.Blit(source,target,material);source=target;applied.Add(mainShader);}
            if(obj=="obj_dracula_gimmick")
            {
                material=Material("sh_dracula_glitch");SetMainProperties(material,"sh_dracula_glitch");
                target=Surface("dracula/glitch",width,height);Clear(target);Graphics.Blit(source,target,material);source=target;applied.Add("sh_dracula_glitch");
            }
            return obj=="obj_times_gimmick"?DrawTimesWindows(source,width,height):ApplyOldTv(source,width,height);
        }
        Material Material(string name)
        {
            if(materials.TryGetValue(name,out var result))return result;
            var shader=Shader.Find("InfinityCreatingPlayer/Native/"+name);
            if(shader==null||!shader.isSupported)throw new InvalidDataException("Native filter missing or unsupported: "+name);
            result=new Material(shader){name="Native "+name};materials.Add(name,result);return result;
        }
        void Common(Material m)
        {
            m.SetFloat("_MainTex_Point",1);m.SetFloat("gm_pTime",(float)(time/1000));
            m.SetFloat("gm_pPreMultiplyAlpha",1);
            m.SetVector("gm_pSurfaceDimensions",new Vector4(320,180,0,0));m.SetVector("gm_pSurfaceTexelSize",new Vector4(1f/320,1f/180,0,0));
            m.SetVector("gm_pCamOffset",Vector4.zero);
        }
        void SetMainProperties(Material m,string name)
        {
            Common(m);float seconds=(float)(time/1000);
            bool combo=obj=="obj_angelstar_gimmick"||obj=="obj_scarletdeath_gimmick";
            bool ramMode=combo&&V("shadermode")==2;
            float glitch=combo?1:difficulty=="OPENING"?.2f:difficulty=="MIDDLE"?.25f:.333f;
            float tangent=combo?1:difficulty=="OPENING"?.3f:difficulty=="MIDDLE"?.45f:difficulty=="FINALE"?.5f:.6f;
            if(name=="shader_ram_main"||name=="shader___main"){glitch=.5f;tangent=.6f;}
            m.SetFloat("time",seconds);m.SetFloat("stime",V("glitchoffset"));
            m.SetFloat("glitchAmp",ramMode?0:V("glitchamp")*glitch);
            m.SetFloat("fish",ramMode?0:V("fish")*.8f);m.SetFloat("howGray",ramMode?0:V("gray")*.8f);m.SetFloat("vig",ramMode?0:V("vig"));m.SetFloat("bloom",V("bloom"));
            m.SetVector("move",ramMode?Vector4.zero:new Vector4(V("posx"),V("posy"),0,0));
            m.SetVector("sinm",new Vector4(ramMode?0:V("sina"),V("sinp",1),V("sino"),0));
            m.SetVector("cosm",new Vector4(ramMode?0:V("cosa"),V("cosp",1),V("coso"),0));
            m.SetVector("tanm",new Vector4(ramMode?0:V("tana")*tangent,V("tanp",1),V("tano"),0));
            // Supernova's native draw events bind these handles but do not
            // upload twist values; RAM/___ explicitly upload all four.
            bool twists=name=="shader_ram_main"||name=="shader___main";
            for(int i=1;i<=4;i++)m.SetVector("twist"+i,new Vector4(V("twx"+i),V("twy"+i),ramMode||!twists?0:V("twa"+i)*.6f,V("twr"+i,.4)));
            m.SetFloat("uHnoise",obj=="obj_aleph_gimmick"?0:V("uhnoise"));
            m.SetFloat("aberrationx",V("abberationxamp")*(float)Math.Sin(Math.PI*seconds));m.SetFloat("aberrationy",V("abberationyamp")*(float)Math.Cos(Math.PI*seconds));
            if(name=="shader_unraveling_main"||name=="shader_angelstar_main")
            {
                m.SetFloat("uGrayAmp",V("gray"));m.SetFloat("uBarrelAmp",V("barrel")+V("barrel2"));m.SetFloat("uHDistortAmp",V("hdistort"));
                m.SetFloat("uFishAmp",V("fish"));m.SetFloat("uVigAmp",V("vig"));m.SetFloat("aberrationx",obj=="obj_pictured_gimmick"?V("5_abber"):V("abx"));m.SetFloat("aberrationy",V("aby"));
            }
            if(name=="shader_times_main"){m.SetFloat("uGlitchAmp",obj=="obj_pictured_gimmick"?V("6_glitch"):V("glitchamp"));m.SetFloat("UHnoise",0);}
            if(name=="sh_dracula_jpeg"){m.SetFloat("artifactSize",V("jart",4));m.SetFloat("desaturate",V("jdesat",.2));}
            if(name=="sh_dracula_glitch")
            {m.SetFloat("segments",32);m.SetFloat("colorSegments",80);m.SetFloat("noSegment",.99f);m.SetFloat("maxShift",.005f);m.SetFloat("coloring",.2f);m.SetFloat("seed",(float)Math.Floor(timeline.BeatAtTime(time)*V("seedspeed",1)));}
            if(name.Contains("supernova")||name.Contains("ram_main")||name.Contains("___main")||name.Contains("times_main"))
            {m.SetTexture("samplerRandom",skin.MarenolNoise());m.SetFloat("samplerRandom_Point",1);}
        }
        void SetRoomProperties(Material material,NativeFilterLayer layer)
        {
            Common(material);
            foreach(var group in layer.properties.GroupBy(p=>p.name))
            {
                var p=group.First();
                if(p.kind=="Sampler")
                {
                    var tex=skin.NativeTexture(p.value+"_0");if(tex==null)throw new InvalidDataException("Native filter texture missing: "+p.value);
                    tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Repeat;
                    material.SetTexture(p.name,tex);material.SetFloat(p.name+"_Point",0);
                    material.SetVector(p.name+"TexelSize",new Vector4(1f/tex.width,1f/tex.height,0,0));
                }
                else if(p.kind=="Color")
                {
                    uint value=uint.Parse(p.value.TrimStart('#'),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                    material.SetVector(p.name,new Vector4((value>>16&255)/255f,(value>>8&255)/255f,(value&255)/255f,(value>>24&255)/255f));
                }
                else
                {
                    var values=group.Select(v=>float.Parse(v.value,CultureInfo.InvariantCulture)).ToArray();
                    if(values.Length==1)material.SetFloat(p.name,values[0]*(p.name.EndsWith("Speed",StringComparison.Ordinal)?(float)(time/1000):1));
                    else {var vector=Vector4.zero;for(int i=0;i<Math.Min(4,values.Length);i++)vector[i]=values[i];material.SetVector(p.name,vector);}
                }
            }
        }
        void SetRoomMods(Material m,NativeFilterLayer layer)
        {
            if(obj=="obj_astellion_gimmick"&&layer.name=="Background")
            {m.SetFloat("g_Distort1Amount",V("fxdist1"));m.SetFloat("g_Distort2Amount",V("fxdist2"));}
            if(obj=="obj_extendnova_gimmick"&&(layer.name=="chorusbg"||layer.name=="enddropbg"))m.SetFloat("g_Distort1Amount",V("sn_bg_fxamp"));
            switch(layer.name)
            {
                case "FX_contrast":m.SetFloat("g_Intensity",1-V("fx_contrast",1));break;
                case "FX_chroma":m.SetFloat("g_Distort2Amount",V("fx_chroma_distort"));break;
                case "FX_hue":m.SetFloat("g_HueShift",V("fx_hue_hue"));m.SetFloat("g_HueSaturation",V("fx_hue_saturation",1));break;
                case "FX_posterize":m.SetFloat("g_ColourLevels",V(obj=="obj_extendnova_gimmick"?"en_posterize":"fx_posterize",32));break;
                case "FX_twirl":m.SetFloat("g_DistortAngle",V("fx_twirl"));break;
                case "FX_underwater":m.SetFloat("g_Distort1Amount",V("fx_underwater"));m.SetFloat("g_Distort2Amount",V("fx_underwater"));break;
                case "FX_zoom":m.SetFloat("g_ZoomBlurIntensity",V("fx_zoom"));break;
                case "FX_red" when obj=="obj_angelstar_gimmick":m.SetVector("g_TintCol",GimmickRecolor.TintColor(GimmickRecolor.HueAt(timeline,time,mods)));break;
            }
            if(obj=="obj_lastwish_gimmick"&&layer.name=="Effect_2")
            {m.SetFloat("g_OldFilmSaturation",V("filmsat"));m.SetFloat("g_OldFilmFlickerSpeed",V("lwflickerspd",8.25)*(float)(time/1000));m.SetFloat("g_OldFilmJitterIntensity",V("lwjitterintensity",3));}
        }
        public RenderTexture ApplyNativeLayer(RenderTexture source,NativeFilterLayer layer,VsmTimeline chart,ModValueStore values,double ms)
        {
            timeline=chart;mods=values;time=ms;obj=chart.ObjectName;
            var material=Material(layer.shader);SetRoomProperties(material,layer);SetRoomMods(material,layer);
            var target=Surface("scene/"+layer.name,source.width,source.height);Clear(target);Graphics.Blit(source,target,material);return target;
        }
        RenderTexture Surface(string key,int width,int height)
        {
            if(surfaces.TryGetValue(key,out var result)&&(result.width!=width||result.height!=height)){result.Release();DestroyOwned(result);surfaces.Remove(key);result=null;}
            if(result!=null)return result;
            result=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){name="Native filter "+key,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,useMipMap=false};
            result.Create();surfaces[key]=result;return result;
        }
        static void Clear(RenderTexture target){var old=RenderTexture.active;RenderTexture.active=target;GL.Clear(true,true,Color.black);RenderTexture.active=old;}
        static void DestroyOwned(UnityEngine.Object value){if(Application.isPlaying)UnityEngine.Object.Destroy(value);else UnityEngine.Object.DestroyImmediate(value);}
        public void Dispose(){DisposeWindows();foreach(var m in materials.Values)DestroyOwned(m);foreach(var s in surfaces.Values){if(RenderTexture.active==s)RenderTexture.active=null;s.Release();DestroyOwned(s);}materials.Clear();surfaces.Clear();}
    }
    public sealed partial class ProxyCompositeView
    {
        NativeFilterStack nativeFilters;
        public Camera NativeCamera {get;set;}
        public bool NativeStoryRoom;
        public IReadOnlyList<string> NativeAppliedFilters=>nativeFilters?.Applied??Array.Empty<string>();
        bool NativeFiltersActive=>PostProcessEnabled&&nativeFilters?.Active==true;
        bool SampleNativeFilters(VsmTimeline timeline,ModValueStore values,double time,string difficulty)
        {
            if(skin==null)return false;
            nativeFilters??=new NativeFilterStack(skin);
            nativeFilters.StoryRoom=NativeStoryRoom;
            return PostProcessEnabled&&nativeFilters.Sample(timeline,values,time,difficulty);
        }
    }
}
