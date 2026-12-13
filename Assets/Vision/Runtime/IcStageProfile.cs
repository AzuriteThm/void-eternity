using System;
using System.Globalization;
using System.IO;
using InfinityCreating;
using InfinityCreating.Play;
using UnityEngine;

namespace VisionStarchasers
{
    [Serializable] public sealed class IcStageCatalog
    {
        public IcStageProfile[] objects;public IcStageMod[] initialMods=Array.Empty<IcStageMod>();
        public void Seed(ModValueStore mods){foreach(var value in initialMods)mods.Seed(value.name,value.value);}
    }
    [Serializable] public sealed class IcStageMod {public string name;public double value;}
    [Serializable] public sealed class IcStageProfile
    {
        public string name;
        public bool comboInGui=true,judgementInGui=true,earlyLateInGui=true;
        public bool fadeInTrack;
        public IcStageMod[] initialMods=Array.Empty<IcStageMod>();
        public static IcStageProfile Find(IcStageCatalog catalog,string objectName)
            =>Array.Find(catalog?.objects??Array.Empty<IcStageProfile>(),s=>s.name==objectName)??new IcStageProfile{name=objectName};
        public void Seed(ModValueStore mods)
        {foreach(var value in initialMods)mods.Seed(value.name,value.value);}
    }
    public readonly struct IcComboDisplay
    {
        public readonly string Text,Label;
        public readonly bool Visible;
        public IcComboDisplay(string text,string label,bool visible){Text=text;Label=label;Visible=visible;}
        public static IcComboDisplay Sample(VsmTimeline timeline,ModValueStore mods,double timeMs,string ordinaryText,bool ordinaryVisible)
        {
            string text=ordinaryText,label="";bool visible=ordinaryVisible;
            double countdown=ModRead.At(mods,timeline,"df_countdown",timeMs,0);
            if(countdown>0){text=countdown.ToString("F2",CultureInfo.InvariantCulture);label="COUNTDOWN";visible=true;}
            double cycle=ModRead.At(mods,timeline,"sm_cyclecount",timeMs,0);
            if(timeline?.ObjectName=="obj_stopmotion_gimmick" && cycle!=0)
            {text=Math.Round(cycle,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture);label="CYCLE COUNT";visible=true;}
            if(ModRead.At(mods,timeline,"hide_combo",timeMs,0)!=0)visible=false;
            return new IcComboDisplay(text,label,visible);
        }
    }
}
