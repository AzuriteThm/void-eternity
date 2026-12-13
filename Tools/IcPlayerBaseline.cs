using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using InfinityCreating;
using InfinityCreating.App;

// Lives only in the isolated baseline project; never compiled into the game.
public static class IcPlayerBaseline
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Original IC baseline");
        var game = go.AddComponent<Game>();
        game.customSongsRoot = Path.GetFullPath("Content/Charts");
        game.startSong = "0106_3";
        game.startDifficulty = "ENCORE";
        game.autoplay = true;
        go.AddComponent<IcBaselineCapture>();
        SessionState.SetBool("ICBaseline.Running",true);
        EditorApplication.EnterPlaymode();
    }
}

public sealed class IcBaselineCapture : MonoBehaviour
{
    static object Field(object obj,string name)=>obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj);
    IEnumerator Start()
    {
        if(!Application.isPlaying || !SessionState.GetBool("ICBaseline.Running",false))yield break;
        string output=Path.GetFullPath("../ICBaselineEvidence");Directory.CreateDirectory(output);
        yield return null;
        var game=GetComponent<Game>();var app=(AppController)Field(game,"app");
        if(app.State!=AppState.Play)app.StartPlay();
        double timeout=EditorApplication.timeSinceStartup+90;
        while((bool)Field(game,"audioLoading") && EditorApplication.timeSinceStartup<timeout)yield return null;
        if((bool)Field(game,"audioLoading")){File.WriteAllText(Path.Combine(output,"result.txt"),"FAIL audio timeout");EditorApplication.Exit(1);yield break;}
        Time.timeScale=0;
        ((AudioClock)Field(game,"audioClock")).AudioDriven=false;
        ((InfinityCreating.Audio.TrackPlayer)Field(game,"track")).Stop();
        var report=new System.Text.StringBuilder();
        report.AppendLine("Original IC Game + AppController + PlaySession + PlayfieldView + proxy; unchanged source.");
        report.AppendLine(Application.unityVersion+" / "+SystemInfo.graphicsDeviceType+" / "+QualitySettings.activeColorSpace);
        foreach(double ms in new[]{15000d,85000d,96250d,96500d})
        {
            app.JumpToSeconds(ms,false);
            yield return null;yield return null;
            string capturePath=Path.Combine(output,"stargazers-"+ms+".png");
            ScreenCapture.CaptureScreenshot(capturePath);
            for(int frame=0;frame<12;frame++)yield return null;
            // The batch editor has no presented Game view. Save the actual
            // original camera surface as separate, explicitly labelled evidence.
            var camera=(Camera)Field(game,"cam");var oldTarget=camera.targetTexture;
            var target=new RenderTexture(1280,720,24);target.Create();camera.targetTexture=target;camera.Render();
            var previous=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(output,"stargazers-"+ms+"-camera.png"),image.EncodeToPNG());
            Destroy(image);RenderTexture.active=previous;camera.targetTexture=oldTarget;target.Release();Destroy(target);
            report.AppendLine("Camera surface before OnGUI proxy: "+app.NowMs+" ms, "+app.Session.NoteCount+" units, "+app.Vsm.ObjectName);
        }
        File.WriteAllText(Path.Combine(output,"result.txt"),report.ToString());
        SessionState.SetBool("ICBaseline.Running",false);
        EditorApplication.Exit(0);
    }
}
