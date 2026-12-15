using System;

namespace InfinityCreatingPlayer
{
    public enum NativePlayEntry { Normal,NodeFlowchart,Betweenspace,Validation }
    public static class NativeEntryPolicy
    {
        public static bool StoryDialogue(NativePlayEntry entry)=>entry!=NativePlayEntry.Normal;
        public static bool LoadVsm(string song,NativePlayEntry entry,bool bossEffects=false)
        {
            if(entry!=NativePlayEntry.Normal)return true;
            // cc Create excludes Unraveling without bossfx, and Astellion /
            // Supernova outside their special rooms. Stop-motion's story
            // timeline likewise belongs to its flowchart/betweenspace entry.
            switch(song)
            {
                case "stopmotion":case "astellion":case "supernova":return false;
                case "unraveling":return bossEffects;
                default:return true;
            }
        }
    }
}
