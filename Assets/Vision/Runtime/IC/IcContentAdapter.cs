using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace InfinityCreating
{
    // The IC asset readers share the native chart's source directory and jacket.
    // The game's own catalog remains authoritative for selection and unlocks.
    public sealed class SongEntry
    {
        public string Root,FolderRel,JacketPath;
        public readonly List<string> Folders=new List<string>();
    }
    public static class ChartLibrary
    {
        public static string ReadJsonString(string path,string key)
        {
            if(!File.Exists(path))return null;
            var match=Regex.Match(File.ReadAllText(path),"\""+Regex.Escape(key)+"\"\\s*:\\s*\"((?:\\\\.|[^\"])*)\"");
            return match.Success?Regex.Unescape(match.Groups[1].Value):null;
        }
        public static bool ReadGimmickFlag(string path,string difficulty,string key,bool fallback)
        {
            string directory=Path.GetDirectoryName(path),specific=Path.Combine(directory,(difficulty??"")+"_cgmk_config.json"),global=Path.Combine(directory,"cgmk_config.json");
            string config=File.Exists(specific)?specific:global;if(!File.Exists(config))return fallback;
            var value=Regex.Match(File.ReadAllText(config),"\""+Regex.Escape(key)+"\"\\s*:\\s*\"?(true|false)\"?",RegexOptions.IgnoreCase);
            return value.Success?bool.Parse(value.Groups[1].Value):fallback;
        }
    }
}
