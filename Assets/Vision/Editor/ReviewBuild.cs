using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    public static class ReviewBuild
    {
        public const string ReleaseVersion="0.1.0-alpha.3";
        [MenuItem("Void Eternity/Build Publish Release/Windows")]
        public static void BuildReleaseWindows()=>BuildReview(BuildTarget.StandaloneWindows64,"Windows","void-eternity.exe","Release-"+ReleaseVersion);
        [MenuItem("Void Eternity/Build Publish Release/Linux")]
        public static void BuildReleaseLinux()=>BuildReview(BuildTarget.StandaloneLinux64,"Linux","void-eternity.x86_64","Release-"+ReleaseVersion);
        [MenuItem("Void Eternity/Build Linux Review")]
        public static void BuildLinux()=>BuildReview(BuildTarget.StandaloneLinux64,"Linux","void-eternity.x86_64");
        [MenuItem("Void Eternity/Build Windows Review")]
        public static void BuildWindows()=>BuildReview(BuildTarget.StandaloneWindows64,"Windows","void-eternity.exe");
        [MenuItem("Void Eternity/Build Shop Review/Linux")]
        public static void BuildShopLinux()=>BuildReview(BuildTarget.StandaloneLinux64,"Linux","void-eternity.x86_64","Phase03A");
        [MenuItem("Void Eternity/Build Shop Review/Windows")]
        public static void BuildShopWindows()=>BuildReview(BuildTarget.StandaloneWindows64,"Windows","void-eternity.exe","Phase03A");
        static void BuildReview(BuildTarget target,string platform,string executable,string stage="Phase02J")
        {
            PlayerSettings.bundleVersion=ReleaseVersion;
            const string shaderPath="Assets/Resources/Vision/NativeBackgroundGlow.shader";
            AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var backgroundShader=AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            ValidateShader(backgroundShader);
            const string pixelPath="Assets/Resources/VoidEternity/PixelCanvas.shader";
            AssetDatabase.ImportAsset(pixelPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var pixelShader=AssetDatabase.LoadAssetAtPath<Shader>(pixelPath);ValidateShader(pixelShader);
            const string scanPath="Assets/Resources/Vision/SoundscanBackdrop.shader";
            AssetDatabase.ImportAsset(scanPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var scanShader=AssetDatabase.LoadAssetAtPath<Shader>(scanPath);ValidateShader(scanShader);
            const string scanCardPath="Assets/Resources/Vision/SoundscanCard.shader";
            AssetDatabase.ImportAsset(scanCardPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var scanCardShader=AssetDatabase.LoadAssetAtPath<Shader>(scanCardPath);ValidateShader(scanCardShader);
            ValidateBasicBackground();
            ValidateICShaders();
            string project=Directory.GetParent(Application.dataPath).FullName;
            string output=Path.Combine(project,"Builds",stage+"-"+platform,executable);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{"Assets/Scenes/SampleScene.unity"},
                locationPathName=output,
                target=target,
                options=BuildOptions.None
            });
            if(report.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException(platform+" build failed: "+report.summary.result);
            ValidateShader(pixelShader);
            ValidateShader(scanShader);
            ValidateShader(scanCardShader);
            // Unity may report a succeeded player build with broken shader
            // subprograms. Never advertise such a player as a successful build.
            ValidateShader(backgroundShader);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"README.txt"),
                "void/eternity "+ReleaseVersion+" ("+platform+")\nRun "+executable+"\n"+
                "Startup: Enter skips directly to the title after resource readiness.\n"+
                "Enter confirm/play; E/F/J/I lanes; Escape pause; F11 fullscreen.\n"+
                "W packs (including Boundary Shatter); E favorite; tap S sort / hold S filter; D reverse.\n"+
                "Tab / Shift+Tab: slide song details; 1-4: detail page.\n"+
                "Shop: Left/Right or Tab for Songs/Outfits/Daily; Up/Down select; Enter buy/play; Escape return.\n"+
                "Shop songs use saved purchases for all profiles; Soundscan unlocks use map progress.\n"+
                "System Options > Developer Options: optional Soundscan Tab shortcut adds 500 EP and refreshes rewards. Off by default.\n"+
                "Soundscan: Up/Down maps/difficulty; Left/Right route; Enter select/start; Shift reroll/bypass; Escape back.\n"+
                "Soundscan tickets and medals persist; Arcade: H heal, Shift reroll. Shatter long titles scroll when selected.\n"+
                "Confirm speed: Left/Right +/-1, Shift +/-0.1; hold for repeat; F8 review autoplay.\n"+
                "Pixel UI uses a common logical grid; large GUI jackets retain high-resolution source detail.\n"+
                "724 imported charts; tutorial excluded from normal selection.\n"+
                "Infinity Creating gameplay core, timeline and particles: Bingshuang412, MIT.\n"+
                "Notice: StreamingAssets/Notices/InfinityCreating-LICENSE.txt.\n"+
                "Native VSM coverage and remaining parity checks: Docs/NATIVE_VSM_COVERAGE.md in the source project.\n"+
                "See Docs/"+(stage.StartsWith("Release-")?"RELEASE_"+ReleaseVersion:stage=="Phase03A"?"PHASE_03A":"PHASE_02J")+".md in the source project for validation and remaining differences.\n");
            ValidateICShaders();
            Debug.Log("REVIEW_BUILD_SUCCESS: "+output);
        }
        static void ValidateShader(Shader shader)
        {
            if(shader==null)throw new InvalidOperationException("Required shader asset is missing.");
            if(ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Required shader compilation failed. See the Shader error lines in the build log.");
        }
        static void ValidateICShaders()
        {
            foreach(string guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/Resources/ICPlayer"}))
                ValidateShader(AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid)));
        }
        static void ValidateBasicBackground()
        {
            var frames=new Texture2D[4];Texture2D jacket=null;
            try
            {
                for(int i=0;i<4;i++){frames[i]=new Texture2D(9,9,TextureFormat.RGBA32,false);frames[i].SetPixels32(new Color32[81]);frames[i].Apply();}
                jacket=new Texture2D(2,2,TextureFormat.RGBA32,false);jacket.SetPixels32(new Color32[4]);jacket.Apply();
                Debug.Log("REVIEW_BASIC_BACKGROUND_FALLBACK_TEST: intentionally loading without a glow shader.");
                using(var renderer=new NativeBackgroundRenderer(frames,()=>null))
                {
                    if(renderer.GlowAvailable)throw new InvalidOperationException("Missing-shader fallback did not activate.");
                    renderer.Reset(jacket,0,1);
                    var display=renderer.Render(0,0,true) as Texture2D;
                    if(display==null || display.width!=320 || display.height!=180 || display.GetPixel(0,0).a!=1)
                        throw new InvalidOperationException("Basic background failed without the glow shader.");
                }
                Debug.Log("REVIEW_BASIC_BACKGROUND_FALLBACK_PASSED");
            }
            finally
            {
                foreach(var frame in frames)if(frame!=null)UnityEngine.Object.DestroyImmediate(frame);
                if(jacket!=null)UnityEngine.Object.DestroyImmediate(jacket);
            }
        }
    }
}
