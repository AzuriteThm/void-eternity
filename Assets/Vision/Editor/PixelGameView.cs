using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    // Editor-only: the normal Game view must not fractionally resample our final
    // backbuffer. Match a full-resolution integer-grid target to the panel and
    // preview it at 1:1; high-resolution jackets keep their source detail.
    [InitializeOnLoad]
    public static class PixelGameView
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        static readonly Type GameView=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        static string Preference=>"VoidEternity.IntegerPreview."+Application.dataPath;
        static bool failed;
        static double next;
        static PixelGameView(){EditorApplication.update+=Update;EditorApplication.playModeStateChanged+=s=>{failed=false;};}
        [MenuItem("Void Eternity/Integer Game View Preview")]
        static void Toggle(){EditorPrefs.SetBool(Preference,!EditorPrefs.GetBool(Preference,true));}
        [MenuItem("Void Eternity/Integer Game View Preview",true)]
        static bool ToggleCheck(){Menu.SetChecked("Void Eternity/Integer Game View Preview",EditorPrefs.GetBool(Preference,true));return true;}
        static object Get(object instance,string name)=>instance.GetType().GetProperty(name,Flags).GetValue(instance);
        static void Update()
        {
            if(failed || !EditorPrefs.GetBool(Preference,true) || !EditorApplication.isPlaying || PixelCanvas.Surface==null || EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.2;
            try
            {
                foreach(EditorWindow view in Resources.FindObjectsOfTypeAll(GameView))
                {
                    var zoom=GameView.GetField("m_ZoomArea",Flags).GetValue(view);if(zoom==null)continue;
                    Rect draw=(Rect)Get(zoom,"drawRect");
                    float backing=(float)Get(view,"backingScale");
                    int pixels=Math.Max(1,(int)Math.Floor(Math.Min(draw.width*backing/320,draw.height*backing/180)));
                    var size=(Vector2)Get(view,"targetRenderSize");
                    if(Math.Abs(size.x-320*pixels)>.1 || Math.Abs(size.y-180*pixels)>.1)SelectSize(view,320*pixels,180*pixels);
                    Vector2 scale=(Vector2)Get(zoom,"scale");
                    if(Math.Abs(scale.x-1)>.001 || Math.Abs(scale.y-1)>.001)
                    {
                        Rect shown=(Rect)Get(zoom,"shownAreaInsideMargins");
                        zoom.GetType().GetMethod("SetScaleFocused",Flags,null,new[]{typeof(Vector2),typeof(Vector2)},null)
                            .Invoke(zoom,new object[]{shown.center,Vector2.one});
                        view.Repaint();
                    }
                }
            }
            catch(Exception error)
            {
                failed=true;Debug.LogWarning("Integer Game view preview could not configure this Editor version. Use a fixed multiple of 320x180 at Scale 1x. "+error.GetBaseException().Message);
            }
        }
        static void SelectSize(EditorWindow view,int width,int height)
        {
            var assembly=typeof(EditorWindow).Assembly;
            Type sizesType=assembly.GetType("UnityEditor.GameViewSizes"),sizeType=assembly.GetType("UnityEditor.GameViewSize");
            object sizes=sizesType.GetProperty("instance",BindingFlags.Public|BindingFlags.Static|BindingFlags.FlattenHierarchy).GetValue(null);
            object group=Get(sizes,"currentGroup");
            int count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null),index=-1;
            for(int i=0;i<count;i++)
            {
                var size=group.GetType().GetMethod("GetGameViewSize").Invoke(group,new object[]{i});
                if((int)Get(size,"width")==width && (int)Get(size,"height")==height && Get(size,"sizeType").ToString()=="FixedResolution"){index=i;break;}
            }
            if(index<0)
            {
                object fixedType=Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeType"),"FixedResolution");
                object size=Activator.CreateInstance(sizeType,new[]{fixedType,(object)width,height,"void/eternity "+width+"x"+height});
                group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});index=count;
            }
            GameView.GetProperty("selectedSizeIndex",Flags).SetValue(view,index);
        }
        [MenuItem("Void Eternity/Capture Composed Canvas")]
        static void Capture()
        {
            var surface=PixelCanvas.Surface;if(surface==null)throw new InvalidOperationException("Enter Play mode before capturing the native canvas.");
            string path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Validation","composed-canvas.png");
            var previous=RenderTexture.active;var image=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            try{RenderTexture.active=surface;image.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0);image.Apply();Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllBytes(path,image.EncodeToPNG());Debug.Log("Saved composed canvas: "+path);}
            finally{RenderTexture.active=previous;UnityEngine.Object.DestroyImmediate(image);}
        }
    }
}
