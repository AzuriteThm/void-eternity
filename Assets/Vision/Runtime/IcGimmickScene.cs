using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InfinityCreating;
using InfinityCreating.Play;
using InfinityCreating.View;
using UnityEngine;
using UnityEngine.Rendering;

namespace VisionStarchasers
{
    sealed partial class IcGimmickScene:IDisposable
    {
        readonly GameObject root;
        readonly SkinProvider skin;
        public SkinProvider Skin=>skin;
        public bool NewTrapezoidCalculation;
        readonly GimmickCheckerLayer checker;
        readonly GimmickDfLayer df;
        readonly GimmickFireworkLayer fireworks;
        readonly GimmickImageView images;
        readonly GimmickPlauditeBurstLayer bursts;
        readonly GimmickSideThingLayer sides;
        readonly GimmickSlashLayer slashes;
        readonly GimmickStarLayer stars;
        readonly TextLayer text;
        readonly CommandBuffer commands=new CommandBuffer{name="IC native gimmick layers"};
        readonly Dictionary<int,RenderTexture> layers=new Dictionary<int,RenderTexture>();
        readonly Dictionary<Sprite,Mesh> spriteMeshes=new Dictionary<Sprite,Mesh>();
        readonly MaterialPropertyBlock properties=new MaterialPropertyBlock();
        readonly Material spriteMaterial;
        readonly Camera lineCamera;
        readonly Dictionary<LineRenderer,Mesh> lineMeshes=new Dictionary<LineRenderer,Mesh>();
        Renderer[] renderers=Array.Empty<Renderer>();
        VsmTimeline timeline;VspCatalog vsp;
        public readonly ProxyCompositeView Proxy;
        public readonly GimmickNativeOverlayView Overlay;
        public bool Active=>timeline!=null && (timeline.Events.Count>0 || timeline.PerFrameEvents.Count>0);
        public IcGimmickScene(string contentRoot)
        {
            root=new GameObject("IC gimmick offscreen scene"){hideFlags=HideFlags.HideAndDontSave};
            skin=new SkinProvider(SkinProvider.Mode.Dev,contentRoot);var parent=root.transform;
            checker=new GimmickCheckerLayer(parent,skin);df=new GimmickDfLayer(parent,skin);fireworks=new GimmickFireworkLayer(parent,skin);
            images=new GimmickImageView(parent,skin);bursts=new GimmickPlauditeBurstLayer(parent,skin);sides=new GimmickSideThingLayer(parent,skin);
            slashes=new GimmickSlashLayer(parent);stars=new GimmickStarLayer(parent,skin);text=new TextLayer(parent,contentRoot);
            Proxy=new ProxyCompositeView(skin);Overlay=new GimmickNativeOverlayView(skin);
            spriteMaterial=new Material(Resources.Load<Shader>("IC/WorldSprite")){hideFlags=HideFlags.HideAndDontSave};
            InitializeBackground();
            lineCamera=new GameObject("IC line mesh camera").AddComponent<Camera>();lineCamera.transform.SetParent(root.transform,false);lineCamera.transform.localPosition=new Vector3(160,90,-10);lineCamera.orthographic=true;lineCamera.orthographicSize=90;lineCamera.enabled=false;
        }
        public void SetMods(ModValueStore mods){particles.Mods=mods;bursts.Mods=mods;slashes.Mods=mods;Proxy.Mods=mods;}
        public double? ModDefault(string name)=>vsp!=null && vsp.TryResolveImageTrack(name,out double value)?value:(double?)null;
        public void SetChart(VsmTimeline value,string sourceChart,string jacketPath)
        {
            timeline=value;Proxy.Clear();Overlay.ResetScriptTriggers();vsp=VspCatalog.LoadForChart(sourceChart);images.SetCatalog(vsp);
            checker.SetChart(value);df.SetChart(value);bursts.SetChart(value);sides.SetChart(value);slashes.SetChart(value);stars.SetChart(value);
            fireworks.ResetScriptTriggers();sides.ResetScriptTriggers();
            var song=new SongEntry{JacketPath=jacketPath,Root=Path.GetDirectoryName(sourceChart),FolderRel=""};
            var jackets=BackgroundJacketCatalog.Load(song,Path.GetFileNameWithoutExtension(sourceChart));
            stars.ConfigureJacket(jackets,value);bursts.ConfigureJacket(jackets,value);
            particles.ConfigureJacket(jackets,value,ChartStartMs);
            text.SetCatalog(TextCatalog.Load(sourceChart,Path.GetFileNameWithoutExtension(sourceChart)));
        }
        public void Sample(double timeMs,NoteMotionSnapshot motion,ModValueStore mods,bool anyColorSlash)
        {
            if(!Active)return;
            particles.Mods=mods;particles.SetVisible(BackgroundComposed);particles.SetDensity(Density);particles.Render(timeMs,ChartStartMs);
            checker.Render(timeline,timeMs,mods);df.Render(timeline,timeMs,mods);fireworks.Render(timeline,timeMs);
            images.Render(timeline,vsp,motion,timeMs,mods);bursts.Render(timeline,timeMs);sides.Render(timeline,timeMs);
            slashes.Render(timeline,timeMs,anyColorSlash);stars.Render(timeline,timeMs,mods);text.Render(timeline,timeMs,mods);
            renderers=root.GetComponentsInChildren<Renderer>(false).Where(r=>r.enabled && r.gameObject.activeInHierarchy).OrderBy(r=>r.sortingOrder).ToArray();
            // No object may render through the user's main camera. We issue the
            // draw commands ourselves so each IC priority fits the existing HUD.
            foreach(var r in renderers)r.forceRenderingOff=true;
            Proxy.Mods=mods;Proxy.SetResolutionScale(GimmickResolution.Normalize(ModRead.At(mods,timeline,"set_resolution",timeMs,GimmickResolution.DefaultScale)));
            Proxy.BeginFrame(timeline,timeMs,timeline.ObjectName=="obj_custom_gimmick",true,NewTrapezoidCalculation);
        }
        public Texture Layer(int from,int until,bool particleOnly=false)
        {
            if(!Active)return null;
            var selected=renderers.Where(r=>r.sortingOrder>=from && r.sortingOrder<until && (!particleOnly || r.gameObject.name.StartsWith("bgp",StringComparison.Ordinal))).ToArray();if(selected.Length==0)return null;
            int key=particleOnly?int.MaxValue:from;
            if(!layers.TryGetValue(key,out var target))layers[key]=target=new RenderTexture(1280,720,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){filterMode=FilterMode.Point,name="IC layer "+from};
            if(!target.IsCreated())target.Create();commands.Clear();commands.SetRenderTarget(target);commands.SetViewport(new Rect(0,0,target.width,target.height));commands.ClearRenderTarget(false,true,Color.clear);
            var projection=Matrix4x4.Ortho(0,320,0,180,-100,100);
            if(SystemInfo.graphicsUVStartsAtTop){projection.m11=-projection.m11;projection.m13=-projection.m13;}
            projection.m22=0;projection.m23=.5f;
            commands.SetViewProjectionMatrices(Matrix4x4.identity,projection);
            foreach(var renderer in selected)
            {
                if(renderer is SpriteRenderer sprite && sprite.sprite!=null)
                {
                    var art=sprite.sprite;
                    if(!spriteMeshes.TryGetValue(art,out var mesh))
                    {
                        mesh=new Mesh{name="IC sprite geometry "+art.name,hideFlags=HideFlags.HideAndDontSave};var vertices=art.vertices;
                        mesh.vertices=Array.ConvertAll(vertices,v=>new Vector3(v.x,v.y));mesh.uv=art.uv;mesh.triangles=Array.ConvertAll(art.triangles,v=>(int)v);mesh.colors=Enumerable.Repeat(Color.white,vertices.Length).ToArray();spriteMeshes[art]=mesh;
                    }
                    properties.Clear();sprite.GetPropertyBlock(properties);properties.SetTexture("_MainTex",art.texture);
                    properties.SetColor("_RendererColor",QualitySettings.activeColorSpace==ColorSpace.Linear?sprite.color.linear:sprite.color);
                    var world=sprite.localToWorldMatrix*Matrix4x4.Scale(new Vector3(sprite.flipX?-1:1,sprite.flipY?-1:1,1));
                    properties.SetMatrix("_IcLocalToClip",projection*world);properties.SetMatrix("_IcLocalToWorld",world);
                    properties.SetColor("_IcSpriteColor",QualitySettings.activeColorSpace==ColorSpace.Linear?sprite.color.linear:sprite.color);
                    properties.SetVector("_Flip",new Vector4(sprite.flipX?-1:1,sprite.flipY?-1:1,0,0));
                    var mat=sprite.sharedMaterial;
                    if(mat!=null)commands.DrawMesh(mesh,world,mat.shader.name.StartsWith("InfinityCreating/",StringComparison.Ordinal)?mat:spriteMaterial,0,0,properties);
                }
                else
                {
                    Mesh geometry;
                    if(renderer is LineRenderer line)
                    {
                        if(!lineMeshes.TryGetValue(line,out geometry))lineMeshes[line]=geometry=new Mesh{name="IC line geometry",hideFlags=HideFlags.HideAndDontSave};
                        line.BakeMesh(geometry,lineCamera,false);
                    }
                    else {var filter=renderer.GetComponent<MeshFilter>();if(filter==null || filter.sharedMesh==null)continue;geometry=filter.sharedMesh;}
                    properties.Clear();renderer.GetPropertyBlock(properties);properties.SetMatrix("_IcLocalToClip",projection*renderer.localToWorldMatrix);properties.SetMatrix("_IcLocalToWorld",renderer.localToWorldMatrix);properties.SetColor("_IcSpriteColor",Color.white);
                    var material=renderer.sharedMaterial;if(material==null)continue;
                    if(!material.shader.name.StartsWith("InfinityCreating/",StringComparison.Ordinal))
                    {properties.SetTexture("_MainTex",material.mainTexture??Texture2D.whiteTexture);properties.SetColor("_Color",material.color);material=spriteMaterial;}
                    commands.DrawMesh(geometry,renderer.localToWorldMatrix,material,0,0,properties);
                }
            }
            var previous=RenderTexture.active;bool srgb=GL.sRGBWrite;
            try{GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;Graphics.ExecuteCommandBuffer(commands);}
            finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;if(previous!=null)GL.Viewport(new Rect(0,0,previous.width,previous.height));}
            return target;
        }
        public Texture Compose(IReadOnlyList<PixelCanvas.Quad> quads,Texture background)
        {
            if(!Active || !Proxy.Active)return null;
            var previous=RenderTexture.active;var matrix=GUI.matrix;var color=GUI.color;
            try
            {
                PixelCanvas.RenderQuads(quads,Proxy.CaptureTexture);
                if(Proxy.BackgroundTexture!=null)Graphics.Blit(background,Proxy.BackgroundTexture);
                Proxy.Draw();return Proxy.OutputTexture;
            }
            finally{RenderTexture.active=previous;GUI.matrix=matrix;GUI.color=color;if(previous!=null)GL.Viewport(new Rect(0,0,previous.width,previous.height));}
        }
        public void DrawFixed(double timeMs,ModValueStore mods)
        {
            if(!Active)return;
            Overlay.Draw(timeline,timeMs,timeline.BeatAtTime(timeMs),mods);df.DrawFixed(timeline,timeMs);Overlay.DrawEndBlip(timeline,timeMs);
        }
        public bool Trigger(string name,double timeMs,double a,double b)
        {
            switch(name)
            {
                case "df_sideline2":return df.TriggerSideLine2(timeMs);
                case "angelstar_checker_set":return checker.TriggerRefresh();
                case "unraveling_sidething":case "astellion_sidething":case "apocalypse_sidething":
                case "lr_sides_blue":case "lr_sides_red":case "lr_sides_rev_blue":case "lr_sides_rev_red":return sides.TriggerSideThing(name,timeMs);
                case "slash_anycol":case "slash_anycol_new":case "lr_slash":return slashes.TriggerSlash(name,timeMs,timeMs,a,b);
                case "plaudite_pburst":return bursts.TriggerBurst(timeMs,a,b);
                case "sc_firework":return fireworks.TriggerFirework(timeline,timeMs,a,b);
                case "sc_firework_color":fireworks.SetScriptColors(a,b);return true;
                case "sg_endblip":Overlay.TriggerEndBlip(timeMs);return true;
                case "sg_endblip_destroy":Overlay.TriggerEndBlipDestroy(timeMs);return true;
                default:return false;
            }
        }
        public void Dispose()
        {
            Proxy.Dispose();text.Dispose();images.Clear();commands.Release();
            foreach(var target in layers.Values){target.Release();UnityEngine.Object.Destroy(target);}layers.Clear();
            foreach(var mesh in spriteMeshes.Values)UnityEngine.Object.Destroy(mesh);spriteMeshes.Clear();
            foreach(var mesh in lineMeshes.Values)UnityEngine.Object.Destroy(mesh);lineMeshes.Clear();
            UnityEngine.Object.Destroy(spriteMaterial);
            DisposeBackground();
            if(root!=null)UnityEngine.Object.Destroy(root);
        }
    }
}
