using System;
using System.Collections.Generic;
using UnityEngine;

namespace VisionStarchasers
{
    // One shared 320x180 logical grid, with a full-resolution output surface.
    // Pixel-art fragments evaluate coverage and UV at logical pixel centers.
    // Explicit high-resolution artwork bypasses that quantization in-place,
    // preserving draw order, clipping and later transition overlays.
    public static class PixelCanvas
    {
        public struct Quad
        {public Texture texture;public Vector2 a,b,c,d;public Rect uv,clip;public Color color;public bool highResolution,alphaOnly,subtractive;}
        static readonly List<Quad> quads=new List<Quad>(4096);
        static readonly Stack<Rect> clips=new Stack<Rect>();
        static readonly Stack<Matrix4x4> groupMatrices=new Stack<Matrix4x4>();
        static readonly HashSet<Font> warmedFonts=new HashSet<Font>();
        static TextGenerator generator;
        static readonly Dictionary<Color,Color> linearColors=new Dictionary<Color,Color>();
        static RenderTexture surface;
        static Material material;
        static Mesh mesh;
        struct Batch{public Texture texture;public Rect clip;public int start,count;public bool subtractive;}
        static readonly List<Batch> batches=new List<Batch>();
        static readonly List<Vector3> positions=new List<Vector3>(16384);
        static readonly List<Color> colors=new List<Color>(16384);
        static readonly List<Vector2>[] coordinates={new List<Vector2>(16384),new List<Vector2>(16384),new List<Vector2>(16384),new List<Vector2>(16384),new List<Vector2>(16384),new List<Vector2>(16384)};
        static readonly List<int> indices=new List<int>(24576);
        static Vector2 origin,unit;
        static bool recording;
        static bool transparentPresentation;
        static int recordingTag;
        public static int LastCompletedFrameTag{get;private set;}=-1;
        public static bool Active=>recording;
        public static RenderTexture Surface=>surface;
        public static IReadOnlyList<Quad> RecordedQuads=>quads;
        public static void FadeRecordedRange(int start,float alpha)
        {
            alpha=Mathf.Clamp01(alpha);if(alpha>=1)return;
            for(int i=start;i<quads.Count;i++){var q=quads[i];q.color.a*=alpha;quads[i]=q;}
        }
        static Vector2 Native(Vector2 point)
        {
            var screen=GUIUtility.GUIToScreenPoint(point);
            return new Vector2((screen.x-origin.x)/unit.x,(screen.y-origin.y)/unit.y);
        }
        static Rect Intersection(Rect a,Rect b)
        {float l=Math.Max(a.xMin,b.xMin),t=Math.Max(a.yMin,b.yMin),r=Math.Min(a.xMax,b.xMax),d=Math.Min(a.yMax,b.yMax);return new Rect(l,t,Math.Max(0,r-l),Math.Max(0,d-t));}
        public static void BeginFrame(int frameTag=0,bool transparent=false)
        {
            transparentPresentation=transparent;
            recording=false;groupMatrices.Clear();if(Event.current.type!=EventType.Repaint)return;
            recordingTag=frameTag;
            if(material==null)
            {
                var shader=Resources.Load<Shader>("VoidEternity/PixelCanvas");
                if(shader==null || !shader.isSupported)throw new InvalidOperationException("Pixel canvas shader unavailable");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            int scale=(int)GuiViewport.Gameplay(Screen.width,Screen.height).m00;
            if(surface!=null && (surface.width!=320*scale || surface.height!=180*scale))
            {surface.Release();UnityEngine.Object.Destroy(surface);surface=null;}
            if(surface==null)
            {
                surface=new RenderTexture(320*scale,180*scale,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {name="void/eternity pixel UI + high-resolution artwork",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,antiAliasing=1,useMipMap=false};
                if(!surface.Create())throw new InvalidOperationException("Could not create native pixel canvas");
            }
            var matrix=GUI.matrix;GUI.matrix=GuiViewport.Gameplay(Screen.width,Screen.height);
            origin=GUIUtility.GUIToScreenPoint(Vector2.zero);
            var right=GUIUtility.GUIToScreenPoint(Vector2.right);var down=GUIUtility.GUIToScreenPoint(Vector2.up);
            unit=new Vector2(right.x-origin.x,down.y-origin.y);GUI.matrix=matrix;
            quads.Clear();clips.Clear();clips.Push(new Rect(0,0,320,180));recording=true;
        }
        public static void BeginGroup(Rect position)
        {
            var before=GUI.matrix;
            if(recording)
            {
                var nativeStart=Native(new Vector2(position.xMin,position.yMin));var nativeEnd=Native(new Vector2(position.xMax,position.yMax));
                clips.Push(Intersection(clips.Peek(),Rect.MinMaxRect(Math.Min(nativeStart.x,nativeEnd.x),Math.Min(nativeStart.y,nativeEnd.y),Math.Max(nativeStart.x,nativeEnd.x),Math.Max(nativeStart.y,nativeEnd.y))));
            }
            // GUIClip offsets are not transformed like ordinary vertices by
            // GUI.matrix. Create the actual group in parent pixel coordinates,
            // then retain only the local transform inside it. This keeps Unity
            // input clipping and recorded geometry in the same coordinate space.
            var a=before.MultiplyPoint3x4(new Vector3(position.xMin,position.yMin,0));
            var b=before.MultiplyPoint3x4(new Vector3(position.xMax,position.yMin,0));
            var c=before.MultiplyPoint3x4(new Vector3(position.xMax,position.yMax,0));
            var d=before.MultiplyPoint3x4(new Vector3(position.xMin,position.yMax,0));
            var physical=Rect.MinMaxRect(Math.Min(Math.Min(a.x,b.x),Math.Min(c.x,d.x)),Math.Min(Math.Min(a.y,b.y),Math.Min(c.y,d.y)),
                Math.Max(Math.Max(a.x,b.x),Math.Max(c.x,d.x)),Math.Max(Math.Max(a.y,b.y),Math.Max(c.y,d.y)));
            groupMatrices.Push(before);GUI.matrix=Matrix4x4.identity;GUI.BeginGroup(physical);
            GUI.matrix=Matrix4x4.Translate(new Vector3(-physical.x,-physical.y,0))*before*Matrix4x4.Translate(new Vector3(position.x,position.y,0));
        }
        public static void EndGroup()
        {
            GUI.matrix=Matrix4x4.identity;GUI.EndGroup();GUI.matrix=groupMatrices.Pop();
            if(recording && clips.Count>1)clips.Pop();
        }
        public static void DrawTexture(Rect rect,Texture texture,ScaleMode mode=ScaleMode.StretchToFill)
        {
            if(texture==null)return;
            Rect uv=new Rect(0,0,1,1);
            if(mode!=ScaleMode.StretchToFill)
            {
                float ratio=(float)texture.width/texture.height,current=rect.width/rect.height;
                if(mode==ScaleMode.ScaleToFit)
                {if(current>ratio){float w=rect.height*ratio;rect.x+=(rect.width-w)/2;rect.width=w;}else{float h=rect.width/ratio;rect.y+=(rect.height-h)/2;rect.height=h;}}
                else if(current>ratio){uv.height=ratio/current;uv.y=(1-uv.height)/2;}
                else{uv.width=current/ratio;uv.x=(1-uv.width)/2;}
            }
            DrawTextureWithTexCoords(rect,texture,uv);
        }
        public static void DrawTextureWithTexCoords(Rect rect,Texture texture,Rect uv)
        {RecordTexture(rect,texture,uv,false);}
        public static void DrawHighResolutionTexture(Rect rect,Texture texture)
        {RecordTexture(rect,texture,new Rect(0,0,1,1),true);}
        public static void DrawSubtractiveTexture(Rect rect,Texture texture)
        {RecordTexture(rect,texture,new Rect(0,0,1,1),false,true);}
        static void RecordTexture(Rect rect,Texture texture,Rect uv,bool highResolution,bool subtractive=false)
        {
            if(!recording){if(Event.current.type==EventType.Repaint)GUI.DrawTextureWithTexCoords(rect,texture,uv);return;}
            if(texture==null || rect.width<=0 || rect.height<=0)return;
            AddQuad(texture,Native(new Vector2(rect.xMin,rect.yMin)),Native(new Vector2(rect.xMax,rect.yMin)),
                Native(new Vector2(rect.xMax,rect.yMax)),Native(new Vector2(rect.xMin,rect.yMax)),uv,GUI.color,highResolution,subtractive:subtractive);
        }
        static void AddQuad(Texture texture,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Rect uv,Color color,bool highResolution=false,bool alphaOnly=false,bool subtractive=false)
        {
            Rect clip=clips.Peek();if(clip.width<=0 || clip.height<=0 || color.a<=0)return;
            quads.Add(new Quad{texture=texture,a=a,b=b,c=c,d=d,uv=uv,clip=clip,color=color,highResolution=highResolution,alphaOnly=alphaOnly,subtractive=subtractive});
        }
        public static void Label(Rect rect,string value,GUIStyle style)
        {
            if(!recording){GUI.Label(rect,value,style);return;}
            // Preserve IMGUI's control ID sequence on every event; visuals are queued below.
            GUI.Label(rect,value,GUIStyle.none);
            var font=style.font??GUI.skin.font;
            if(font==null)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if(warmedFonts.Add(font))
            {
                string ascii="";for(int c=32;c<127;c++)ascii+=(char)c;
                foreach(int size in new[]{15,17,19,20,21,22,24,25,26,28,30,32,34,38,40,68,80})font.RequestCharactersInTexture(ascii,size,FontStyle.Normal);
            }
            var settings=new TextGenerationSettings{font=font,fontSize=style.fontSize,fontStyle=style.fontStyle,
                color=style.normal.textColor*GUI.color,lineSpacing=1,scaleFactor=1,textAnchor=style.alignment,
                generationExtents=new Vector2(rect.width,rect.height),pivot=new Vector2(0,1),richText=style.richText,
                horizontalOverflow=style.wordWrap?HorizontalWrapMode.Wrap:HorizontalWrapMode.Overflow,verticalOverflow=VerticalWrapMode.Truncate};
            if(generator==null)generator=new TextGenerator();
            generator.Populate(value,settings);var vertices=generator.verts;var texture=font.material.mainTexture;
            for(int i=0;i+3<vertices.Count;i+=4)
            {
                var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];var d=vertices[i+3];
                float left=Math.Min(Math.Min(a.uv0.x,b.uv0.x),Math.Min(c.uv0.x,d.uv0.x)),right=Math.Max(Math.Max(a.uv0.x,b.uv0.x),Math.Max(c.uv0.x,d.uv0.x));
                float bottom=Math.Min(Math.Min(a.uv0.y,b.uv0.y),Math.Min(c.uv0.y,d.uv0.y)),top=Math.Max(Math.Max(a.uv0.y,b.uv0.y),Math.Max(c.uv0.y,d.uv0.y));
                if(right-left<.000001f || top-bottom<.000001f)continue;
                // Atlas packing and TextGenerator vertex order are independent.
                // Match geometry to UV corners instead of assuming a winding.
                var tl=GlyphCorner(a,b,c,d,left,top);var tr=GlyphCorner(a,b,c,d,right,top);
                var br=GlyphCorner(a,b,c,d,right,bottom);var bl=GlyphCorner(a,b,c,d,left,bottom);
                AddQuad(texture,Native(new Vector2(rect.x+tl.position.x,rect.y-tl.position.y)),Native(new Vector2(rect.x+tr.position.x,rect.y-tr.position.y)),
                    Native(new Vector2(rect.x+br.position.x,rect.y-br.position.y)),Native(new Vector2(rect.x+bl.position.x,rect.y-bl.position.y)),Rect.MinMaxRect(left,bottom,right,top),a.color,true,true);
            }
        }
        static UIVertex GlyphCorner(UIVertex a,UIVertex b,UIVertex c,UIVertex d,float x,float y)
        {
            var uv=new Vector2(x,y);var nearest=a;float distance=((Vector2)a.uv0-uv).sqrMagnitude;
            float candidate=((Vector2)b.uv0-uv).sqrMagnitude;if(candidate<distance){nearest=b;distance=candidate;}
            candidate=((Vector2)c.uv0-uv).sqrMagnitude;if(candidate<distance){nearest=c;distance=candidate;}
            if(((Vector2)d.uv0-uv).sqrMagnitude<distance)nearest=d;return nearest;
        }
        public static float HorizontalSlider(Rect rect,float value,float minimum,float maximum)
        {
            float result=GUI.HorizontalSlider(rect,value,minimum,maximum,GUIStyle.none,GUIStyle.none);
            var old=GUI.color;GUI.color=Color.gray;DrawTexture(new Rect(rect.x,rect.y+rect.height/2-2,rect.width,4),Texture2D.whiteTexture);
            GUI.color=Color.white;float f=(result-minimum)/(maximum-minimum);
            DrawTexture(new Rect(rect.x+f*(rect.width-12),rect.y,12,rect.height),Texture2D.whiteTexture);GUI.color=old;return result;
        }
        public static void EndFrame()
        {
            if(!recording)return;recording=false;
            var matrix=GUI.matrix;var color=GUI.color;
            RenderQuads(quads,surface,transparentPresentation);
            LastCompletedFrameTag=recordingTag;
            GUI.matrix=Matrix4x4.identity;GUI.color=Color.white;
            if(!transparentPresentation)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.blackTexture);
            var viewport=GuiViewport.Gameplay(Screen.width,Screen.height);
            GUI.DrawTexture(new Rect(viewport.m03,viewport.m13,320*viewport.m00,180*viewport.m11),surface,ScaleMode.StretchToFill);
            GUI.matrix=matrix;GUI.color=color;
        }
        // Used by both the live frame and Editor GPU regression capture.
        public static void RenderQuads(IReadOnlyList<Quad> commands,RenderTexture destination,bool transparent=false)
        {
            if(material==null)
            {
                var shader=Resources.Load<Shader>("VoidEternity/PixelCanvas");
                if(shader==null || !shader.isSupported)throw new InvalidOperationException("Pixel canvas shader unavailable");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            }
            var target=RenderTexture.active;bool srgb=GL.sRGBWrite;
            BuildMesh(commands);
            GL.PushMatrix();
            try
            {
                RenderTexture.active=destination;GL.Viewport(new Rect(0,0,destination.width,destination.height));
                GL.Clear(false,true,transparent?Color.clear:Color.black);GL.LoadPixelMatrix(0,320,180,0);
                // IMGUI/camera matrices can override DrawMeshNow's built-in
                // MVP. Keep this offscreen canvas projection independent of
                // the current camera and GUI group.
                material.SetMatrix("_CanvasProjection",GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0,320,180,0,-1,1),true));
                GL.sRGBWrite=QualitySettings.activeColorSpace==ColorSpace.Linear;
                for(int i=0;i<batches.Count;i++)
                {
                    var batch=batches[i];var texture=batch.texture;
                    material.SetTexture("_MainTex",texture);
                    material.SetVector("_MainTex_TexelSize",new Vector4(1f/texture.width,1f/texture.height,texture.width,texture.height));
                    material.SetVector("_ClipRect",new Vector4(batch.clip.xMin,batch.clip.yMin,batch.clip.xMax,batch.clip.yMax));
                    // GameMaker bm_subtract: destination * (1 - source RGB).
                    material.SetInt("_SrcBlend",(int)(batch.subtractive?UnityEngine.Rendering.BlendMode.Zero:UnityEngine.Rendering.BlendMode.SrcAlpha));
                    material.SetInt("_DstBlend",(int)(batch.subtractive?UnityEngine.Rendering.BlendMode.OneMinusSrcColor:UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                    if(!material.SetPass(0))throw new InvalidOperationException("Pixel canvas pass unavailable");
                    Graphics.DrawMeshNow(mesh,Matrix4x4.identity,i);
                }
            }
            finally
            {
                GL.PopMatrix();RenderTexture.active=target;GL.sRGBWrite=srgb;
                GL.Viewport(new Rect(0,0,target==null?Screen.width:target.width,target==null?Screen.height:target.height));
            }
        }
        static void BuildMesh(IReadOnlyList<Quad> commands)
        {
            positions.Clear();colors.Clear();indices.Clear();batches.Clear();linearColors.Clear();foreach(var channel in coordinates)channel.Clear();
            bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
            foreach(var q in commands)
            {
                if(q.texture==null)continue;
                var u=q.b-q.a;var v=q.d-q.a;float determinant=u.x*v.y-u.y*v.x;
                if(Math.Abs(determinant)<.000001f)continue;
                var inverse=new Vector4(v.y/determinant,-v.x/determinant,-u.y/determinant,u.x/determinant);
                Color tint=q.color;
                if(linear)
                {
                    var rgb=new Color(tint.r,tint.g,tint.b,1);
                    if(!linearColors.TryGetValue(rgb,out var converted)){converted=rgb.linear;linearColors[rgb]=converted;}
                    converted.a=tint.a;tint=converted;
                }
                if(batches.Count==0 || batches[batches.Count-1].texture!=q.texture || batches[batches.Count-1].clip!=q.clip || batches[batches.Count-1].subtractive!=q.subtractive)
                    batches.Add(new Batch{texture=q.texture,clip=q.clip,start=indices.Count,subtractive=q.subtractive});
                int start=positions.Count;
                float left=(float)Math.Floor(Math.Min(Math.Min(q.a.x,q.b.x),Math.Min(q.c.x,q.d.x)));
                float right=(float)Math.Ceiling(Math.Max(Math.Max(q.a.x,q.b.x),Math.Max(q.c.x,q.d.x)));
                float top=(float)Math.Floor(Math.Min(Math.Min(q.a.y,q.b.y),Math.Min(q.c.y,q.d.y)));
                float bottom=(float)Math.Ceiling(Math.Max(Math.Max(q.a.y,q.b.y),Math.Max(q.c.y,q.d.y)));
                AddVertex(left,top,q,inverse,tint);AddVertex(right,top,q,inverse,tint);
                AddVertex(right,bottom,q,inverse,tint);AddVertex(left,bottom,q,inverse,tint);
                indices.Add(start);indices.Add(start+1);indices.Add(start+2);indices.Add(start);indices.Add(start+2);indices.Add(start+3);
                var batch=batches[batches.Count-1];batch.count+=6;batches[batches.Count-1]=batch;
            }
            if(mesh==null){mesh=new Mesh{name="void/eternity explicit pixel/HD vertex streams",hideFlags=HideFlags.HideAndDontSave,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.MarkDynamic();}
            mesh.Clear();mesh.SetVertices(positions);mesh.SetColors(colors);
            // These six channels are explicit Mesh attributes. Legacy GL's
            // immediate vertex format does not deliver this layout on D3D12.
            for(int i=0;i<coordinates.Length;i++)mesh.SetUVs(i,coordinates[i]);
            mesh.subMeshCount=batches.Count;
            for(int i=0;i<batches.Count;i++)mesh.SetIndices(indices,batches[i].start,batches[i].count,MeshTopology.Triangles,i,false);
            mesh.bounds=new Bounds(new Vector3(160,90,0),new Vector3(640,360,2));
        }
        static void AddVertex(float x,float y,Quad q,Vector4 inverse,Color tint)
        {
            positions.Add(new Vector3(x,y,0));colors.Add(tint);
            coordinates[0].Add(q.a);coordinates[1].Add(new Vector2(inverse.x,inverse.y));coordinates[2].Add(new Vector2(inverse.z,inverse.w));
            coordinates[3].Add(new Vector2(q.uv.xMin,q.uv.yMax));coordinates[4].Add(new Vector2(q.uv.width,-q.uv.height));
            coordinates[5].Add(new Vector2(q.highResolution?1:0,q.alphaOnly?1:0));
        }
        public static void Dispose()
        {
            LastCompletedFrameTag=-1;
            if(surface!=null){surface.Release();UnityEngine.Object.Destroy(surface);surface=null;}
            if(material!=null){UnityEngine.Object.Destroy(material);material=null;}
            if(mesh!=null){UnityEngine.Object.Destroy(mesh);mesh=null;}
            quads.Clear();clips.Clear();groupMatrices.Clear();warmedFonts.Clear();positions.Clear();colors.Clear();indices.Clear();batches.Clear();foreach(var channel in coordinates)channel.Clear();
            // Keep one reusable TextGenerator; Unity owns its native finalizer.
        }
    }
}
