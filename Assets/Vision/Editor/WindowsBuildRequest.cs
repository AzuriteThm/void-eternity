using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VisionStarchasers.Editor
{
    [InitializeOnLoad] public static class WindowsBuildRequest
    {
        [Serializable] sealed class Request {public string id;}
        [Serializable] sealed class Result {public string id,message,path;public bool success;}
        static WindowsBuildRequest(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||BuildPipeline.isBuildingPlayer)return;
            string root=Directory.GetParent(Application.dataPath).FullName;
            string pending=Path.Combine(root,"Validation/windows-build-request.json");
            if(!File.Exists(pending))return;
            if(EditorApplication.isPlayingOrWillChangePlaymode){EditorApplication.ExitPlaymode();return;}
            var request=JsonUtility.FromJson<Request>(File.ReadAllText(pending).TrimStart('\ufeff'));
            const string refreshKey="VE.WindowsBuild.RefreshId";
            if(SessionState.GetString(refreshKey,"")!=request.id)
            {SessionState.SetString(refreshKey,request.id);AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);return;}
            File.Delete(pending);SessionState.EraseString(refreshKey);
            var result=new Result{id=request.id,path=Path.Combine(root,"Builds/Phase02J-Windows/void-eternity.exe")};
            try
            {ReviewBuild.BuildWindows();result.success=true;result.message="Windows build completed";}
            catch(Exception error){result.message=error.GetBaseException().ToString();Debug.LogException(error);}
            File.WriteAllText(Path.Combine(root,"Validation/windows-build-result.json"),JsonUtility.ToJson(result,true));
        }
    }
}
