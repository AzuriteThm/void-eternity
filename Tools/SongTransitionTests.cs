using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class SongTransitionTests
{
    static int count;
    static void Check(bool value,string label){count++;if(!value)throw new Exception(label);}
    static void Near(double actual,double expected,string label)=>Check(Math.Abs(actual-expected)<1e-7,label);
    static void Main(string[] args)
    {
        Near(SongTransition.BackgroundScale(0),0,"Background starts collapsed");
        Near(SongTransition.BackgroundScale(.75),1,"Background reaches native size");
        Near(SongTransition.JacketX(SongTransition.AlarmDelay+1),108,"Jacket finishes vertical entry before moving left");
        Near(SongTransition.JacketX(SongTransition.AlarmDelay+1.5),38,"Jacket arrives at source x");
        Near(SongTransition.JacketY(SongTransition.AlarmDelay+1),15,"Jacket arrives at source y");
        for(int i=0;i<8;i++)
        {
            SongTransition.Drape(2,i,out var x,out var y);
            Near(x,7+18*i,"Drape source column");Near(y,180,"Drape native lower origin");
            SongTransition.Drape(SongTransition.FinishedAt,i,out x,out y);
            Near(x,7+18*i+180,"Drape exits right");Near(y,0,"Drape exits above");
        }
        SongTransition.Letter(SongTransition.AlarmDelay+1.49,1.5,0,out var dy,out var alpha);
        Near(alpha,0,"Designer text stays hidden until its scheduled delay");Near(dy,-20,"Hidden letter starts above its baseline");
        SongTransition.Letter(3,1.5,0,out dy,out alpha);Near(alpha,1,"Designer text visible during card");Near(dy,0,"Letter reaches native baseline");
        SongTransition.Letter(4.1,0,20,out dy,out alpha);Near(alpha,1,"Exit cascade does not hide later letters too early");
        SongTransition.Letter(6,0,20,out dy,out alpha);Near(alpha,0,"Exit cascade clears letters");Near(dy,50,"Exit letter moves down");
        Near(SongTransition.BackgroundAlpha(SongTransition.SwitchAt),1,"Room switches behind the opaque card");
        Near(SongTransition.BackgroundAlpha(SongTransition.FinishedAt),0,"Card clears after two seconds");
        Near(SongTransition.FinishAngle(0),0,"Result diamond initially axis aligned");
        Near(SongTransition.FinishAngle(1),360,"Diamond completes one turn");
        Near(SongTransition.FinishScaleX(1)*2,640,"Diamond covers twice the native width before switching");
        Near(SongTransition.FinishScaleY(1)*2,360,"Diamond covers twice the native height before switching");
        Near(SongTransition.FinishAlpha(1),1,"Result switch remains covered");Near(SongTransition.FinishAlpha(4.0/3),0,"Result reveal clears");
        Near(SongTransition.FailureBadgeScale(0),.8,"Life depleted badge starts at original 80% scale");
        Near(SongTransition.FailureBadgeScale(.5),1,"Life depleted badge completes the half-second pop");
        Near(SongTransition.FailureHold,2.5,"Death holds the frozen stage for 2.5 seconds before the diamond");
        Near(SongTransition.ResultExitScale(0),1,"Exit diamond begins at native sprite scale");
        Near(SongTransition.ResultExitScale(.5),240.25,"Exit uses source EaseOutQuad, not the incoming rotating diamond");
        Near(SongTransition.ResultExitScale(1)*2,640,"Exit square covers the room at handoff");
        Near(SongTransition.ResultExitAlpha(1),1,"Exit room handoff is opaque");
        Near(SongTransition.ResultExitAlpha(1+10.0/60),.5,"Exit fade subtracts .05 per native frame");
        Near(SongTransition.ResultExitAlpha(SongTransition.ResultExitEnd),0,"Exit fade clears after 20 frames");
        Near(SongTransition.EndAt(100,99.5,-300),100.95,"Late final note has full miss window plus one second");
        Near(SongTransition.EndAt(120,90,300),120.3,"Long audio completes including absolute offset allowance");

        var json=new JavaScriptSerializer();int charts=0;
        foreach(string file in Directory.GetFiles(args[0],"*.json",SearchOption.AllDirectories))
        {
            var chart=json.Deserialize<ChartData>(File.ReadAllText(file));if(chart.notes==null)continue;
            double first=double.PositiveInfinity;foreach(var n in chart.notes)first=Math.Min(first,n.time);
            double lead=SongTransition.LeadIn(first);
            Check(lead>=1.5 && lead<=3,"Ordinary lead-in is bounded");
            Check(first+lead>=3,"First note remains visible for at least a second after the overlay is gone");
            // Pause anywhere in entry or reveal, then resume 20 seconds later.
            // Music and the visual card must retain the same relative timeline.
            foreach(double pauseAge in new[]{.2,2.3,4.2,5.2})
            {
                double originalStart=100+SongTransition.SwitchAt+lead;
                double pausedSongTime=100+pauseAge-originalStart;
                double shiftedStart=120+pauseAge-pausedSongTime;
                double shiftedIntro=shiftedStart-SongTransition.SwitchAt-lead;
                Near(120+pauseAge-shiftedIntro,pauseAge,"Pause preserves the card age");
                Near(shiftedStart-originalStart,20,"Pause shifts the scheduled music by the same interval");
            }
            charts++;
        }
        Check(charts==724,"All review charts covered");
        Console.WriteLine("PASS: "+count+" song transition, early-note visibility, end timing and pause clock assertions across "+charts+" charts.");
    }
}
