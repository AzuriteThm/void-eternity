using System;
using InfinityCreatingPlayer.Play;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public sealed partial class BackgroundParticleView
    {
        double nativeParticleMs;
        void NativeParticleFrame(double time)=>nativeParticleMs=time;
        double NativeInterval(double time)=>timeline?.ObjectName=="obj_astellion_gimmick"?
            Math.Max(.001,ModRead.At(Mods,timeline,"parttimer",time,2))*BackgroundParticleField.TickMs:BackgroundParticleField.EmissionIntervalMs;
        long NativeFirstEmission(double start,double time)=>(long)Math.Max(0,Math.Ceiling((time-BackgroundParticleField.LifetimeMs-start)/NativeInterval(time)));
        long NativeLastEmission(double start,double time)
        {
            if(timeline?.ObjectName=="obj_plaudite_gimmick")foreach(var e in timeline.Events)
                if(e.Name=="plaudite_ending_event"&&e.StartMs<=time){time=e.StartMs;break;}
            return (long)Math.Floor((time-start)/NativeInterval(time));
        }
        double NativeEmissionOrigin(double start,double time,long emission)=>start+emission*(NativeInterval(time)-BackgroundParticleField.EmissionIntervalMs);
        Color NativeParticleTint(in BackgroundParticleSample sample,Color tint)
        {
            if(timeline?.ObjectName!="obj_plaudite_gimmick")return tint;
            double birth=nativeParticleMs-sample.AgeTicks*BackgroundParticleField.TickMs;
            bool red=timeline.ValueAt("plaudite_red_particle",birth,0)!=0||ModRead.At(Mods,timeline,"plaudite_red_particle",nativeParticleMs,0)!=0;
            if(!red)foreach(var e in timeline.Events)if(e.Name=="plaudite_red_particle"&&e.StartMs>=birth&&e.StartMs<=nativeParticleMs&&e.To>0){red=true;break;}
            return red?new Color(1,0,0,tint.a):tint;
        }
        int NativeParticlePriority()=>timeline?.ObjectName=="obj_plaudite_gimmick"&&
            ModRead.At(Mods,timeline,"plaudite_red_particle",nativeParticleMs,0)!=0&&ModRead.At(Mods,timeline,"plaudite_sect7bg",nativeParticleMs,0)>.5?-450:RenderPriority.BackgroundParticle;
    }
}
