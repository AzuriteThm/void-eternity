using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    public static class ReviewBuild
    {
        [MenuItem("Void Eternity/Build Linux Review")]
        public static void BuildLinux()=>BuildReview(BuildTarget.StandaloneLinux64,"Linux","void-eternity.x86_64");
        [MenuItem("Void Eternity/Build Windows Review")]
        public static void BuildWindows()=>BuildReview(BuildTarget.StandaloneWindows64,"Windows","void-eternity.exe");
        static void BuildReview(BuildTarget target,string platform,string executable)
        {
            PlayerSettings.bundleVersion="0.1.0-alpha.1";
            const string shaderPath="Assets/Resources/Vision/NativeBackgroundGlow.shader";
            AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var backgroundShader=AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            ValidateShader(backgroundShader);
            const string pixelPath="Assets/Resources/VoidEternity/PixelCanvas.shader";
            AssetDatabase.ImportAsset(pixelPath,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var pixelShader=AssetDatabase.LoadAssetAtPath<Shader>(pixelPath);ValidateShader(pixelShader);
            ValidateBasicBackground();
            string project=Directory.GetParent(Application.dataPath).FullName;
            string output=Path.Combine(project,"Builds","Phase02J-"+platform,executable);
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
            // Unity may report a succeeded player build with broken shader
            // subprograms. Never advertise such a player as a successful build.
            ValidateShader(backgroundShader);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"README.txt"),
                "void/eternity 0.1.0-alpha.1 ("+platform+")\nRun "+executable+"\n"+
                "Enter confirm/play; E/F/J/I lanes; Escape pause; F11 fullscreen.\n"+
                "W packs (including Boundary Shatter); E favorite; tap S sort / hold S filter; D reverse.\n"+
                "Tab / Shift+Tab: slide song details; 1-4: detail page.\n"+
                "Confirm speed: Left/Right +/-1, Shift +/-0.1; hold for repeat; F8 review autoplay.\n"+
                "Pixel UI uses a common logical grid; large GUI jackets retain high-resolution source detail.\n"+
                "724 imported charts; tutorial excluded from normal selection.\n"+
                "Infinity Creating gameplay core, timeline and particles: Copyright (c) 2026 Frollsy, MIT.\n"+
                "Notice: StreamingAssets/Notices/InfinityCreating-LICENSE.txt.\n"+
                "Special-stage previews omit the full proxy compositor, scripted callbacks, bosses and video.\n"+
                "See Docs/PHASE_02J.md in the source project for validation and remaining differences.\n");
            Debug.Log("REVIEW_BUILD_SUCCESS: "+output);
        }
        static void ValidateShader(Shader shader)
        {
            if(shader==null)throw new InvalidOperationException("Required shader asset is missing.");
            if(ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Required shader compilation failed. See the Shader error lines in the build log.");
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
