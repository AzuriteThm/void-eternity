using System;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class ReleaseBuildRequest
    {
        static ReleaseBuildRequest(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
            string root=Directory.GetParent(Application.dataPath).FullName;
            string request=Path.Combine(root,"Validation","release-build-request.txt");
            if(!File.Exists(request))return;
            if(EditorApplication.isPlayingOrWillChangePlaymode){EditorApplication.ExitPlaymode();return;}
            File.Delete(request);
            string result=Path.Combine(root,"Validation","release-build-result.txt");
            try
            {
                File.WriteAllText(result,"Building Windows "+ReviewBuild.ReleaseVersion+"\n");
                ReviewBuild.BuildReleaseWindows();
                File.AppendAllText(result,"Windows PASS; building Linux\n");
                ReviewBuild.BuildReleaseLinux();
                File.AppendAllText(result,"Linux PASS; both builds completed\n");
            }
            catch(Exception error){File.AppendAllText(result,"FAILED: "+error);Debug.LogException(error);}
        }
    }
}
