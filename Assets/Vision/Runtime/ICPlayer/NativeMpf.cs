using System;
using InfinityCreatingPlayer;
using InfinityCreatingPlayer.Play;

namespace InfinityCreatingPlayer
{
    public static class NativeMpf
    {
        public static bool Handles(string name)=>name=="aberControl" || name=="spinVibrate" || name=="spinDizzy" || name=="dracular";
        public static bool Handles(string objectName,string name)
        {
            if(string.Equals(name,"aberControl",StringComparison.OrdinalIgnoreCase))
                return objectName=="obj_pictured_gimmick"||objectName=="obj_unraveling_gimmick";
            return objectName=="obj_times_gimmick"&&string.Equals(name,"spinVibrate",StringComparison.OrdinalIgnoreCase)||
                objectName=="obj_marenol_gimmick"&&string.Equals(name,"spinDizzy",StringComparison.OrdinalIgnoreCase)||
                objectName=="obj_dracula_gimmick"&&string.Equals(name,"dracular",StringComparison.OrdinalIgnoreCase);
        }
        public static void Sample(VsmTimeline timeline,double timeMs,ModValueStore mods)
        {
            if(timeline==null || mods==null)return;
            double beat=timeline.BeatAtTime(timeMs);
            double V(string name)=>ModRead.At(mods,timeline,name,timeMs,0);
            foreach(var entry in timeline.PerFrameEvents)
            {
                if(beat<=entry.StartBeat || beat>=entry.EndBeat || !Handles(timeline.ObjectName,entry.Name))continue;
                string name=entry.Name.ToLowerInvariant();
                var random=new Random(unchecked((int)Math.Floor(beat*(name=="spinvibrate"?8:32))));
                double Shake(double amount)=>(random.NextDouble()*amount*2-amount);
                switch(name)
                {
                    case "abercontrol":mods.Write("abx",V("aberamp")*.2*Math.Sin(beat*.25*Math.PI));mods.Write("aby",V("aberamp")*-.4*Math.Cos(beat*.25*Math.PI));break;
                    case "spinvibrate":
                        mods.Write("tx2",V("spinrad")*Math.Cos(V("spinang")*Math.PI/180));
                        mods.Write("ty2",V("spinrad")*.5625*Math.Sin(V("spinang")*Math.PI/180)+V("siny")*Math.Sin(beat*Math.PI*.5));
                        mods.Write("tx3",Shake(V("vib")));mods.Write("ty3",Shake(V("vib")));break;
                    case "dracular":mods.Write("posx",Shake(V("vib"))*.02);mods.Write("posy",Shake(V("vib"))*.02);break;
                    case "spindizzy":
                        mods.Write("posx",Shake(V("vibx"))*.02);mods.Write("posy",Shake(V("viby"))*.02);
                        if(beat>80 && beat<100)
                        {mods.Write("twx1",.5+.2*Math.Sin(beat*.25));mods.Write("twy1",.6+.25*Math.Cos(beat*.25));mods.Write("twx2",.5-.2*Math.Sin(beat*.25));mods.Write("twy2",.6-.25*Math.Cos(beat*.25));}
                        if(beat>92 && beat<99.9){mods.Write("sina",.15*V("flicker")+.15*Math.Cos(beat*1.5));mods.Write("flicker",-V("flicker"));}
                        if(beat>282 && beat<332){mods.Write("twx1",.7);mods.Write("twy1",.6+.3*Math.Cos(beat*.125));mods.Write("twx2",.3);mods.Write("twy2",.6-.3*Math.Cos(beat*.125));}
                        break;
                }
            }
        }
    }
}
