using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class SongMenuTests
{
    static int count;
    static void Check(bool value,string message){count++;if(!value)throw new Exception(message);}
    static void Near(double a,double b,string message)=>Check(Math.Abs(a-b)<1e-7,message);
    public sealed class Catalog {public Song[] songs{get;set;}}
    public sealed class Song {public string key{get;set;} public Chart[] charts{get;set;}}
    public sealed class Chart {public string difficulty{get;set;} public string level{get;set;} public string title{get;set;} public string audioKey{get;set;} public int menuSlot{get;set;}}
    static void Main(string[] args)
    {
        var catalog=new JavaScriptSerializer().Deserialize<Catalog>(File.ReadAllText(Path.Combine(args[0],"catalog.json")));
        int charts=0;
        foreach(var song in catalog.songs)
        {
            var slots=new List<int>();foreach(var c in song.charts){slots.Add(c.menuSlot);charts++;}
            for(int preferred=0;preferred<4;preferred++)
            {
                int selected=SongMenuLogic.ChartForSlot(slots,preferred);
                Check(selected>=0 && selected<song.charts.Length,"Preferred difficulty stays inside the real song's available charts");
                for(int i=0;i<slots.Count;i++)
                    Check(Math.Abs(slots[selected]-preferred)<=Math.Abs(slots[i]-preferred),"A missing difficulty selects the nearest available chart");
                if(slots.Contains(preferred))Check(slots[selected]==preferred,"Exact available difficulty is retained");
            }
            foreach(var chart in song.charts)
                Check(SongMenuLogic.LevelFrame(chart.level)>=0 && SongMenuLogic.LevelFrame(chart.level)<28,"Each real chart maps inside its original menu sprite sheet");
        }
        int allRows=0,singleRows=0;
        foreach(var song in catalog.songs)
        {
            var slots=new List<int>();foreach(var c in song.charts)slots.Add(c.menuSlot);
            allRows+=SongMenuLogic.ChartsForRange(slots,0,3).Length;
            singleRows+=SongMenuLogic.ChartsForRange(slots,3,3).Length;
            foreach(int c in SongMenuLogic.ChartsForRange(slots,2,0))
                Check(slots[c]>=0 && slots[c]<=2,"Reverse Shift range only creates rows inside the selected difficulty range");
        }
        Check(allRows==724 && singleRows==117,"Range contains all imported rows; exact fourth slot omits missing charts");
        Check(SongMenuLogic.ChartsForRange(new[]{0,2},1,2).Length==1,"Range mode never invents missing chart rows");
        Check(SongMenuLogic.ChartsForRange(new[]{2,3},0,1).Length==0,"Unavailable difficulty ranges omit that song rather than duplicating a fallback");
        Check(charts==724,"All current charts covered");
        var there=Array.Find(catalog.songs,s=>s.key=="there");
        Check(there!=null && there.charts.Length==4,"There has all four source difficulties in the actual menu catalog");
        var thereSlots=new List<int>();foreach(var c in there.charts)thereSlots.Add(c.menuSlot);
        int encore=SongMenuLogic.ChartForSlot(thereSlots,3);
        Check(there.charts[encore].difficulty=="BACKSTAGE" && there.charts[encore].title=="00" && there.charts[encore].audioKey=="00" && there.charts[encore].level=="12+","There ENCORE 12+ is selectable without falling back to Finale");
        var gengaozo=Array.Find(catalog.songs,s=>s.key=="gengaozo");
        Check(Array.Exists(gengaozo.charts,c=>c.difficulty=="BACKSTAGE" && c.title=="Aci-L" && c.audioKey=="acil"),"Gengaozo BACKSTAGE resolves to the original Aci-L identity and audio");
        Check(catalog.songs.Length==224,"All main catalog songs and 21 source-defined shatter entries are selectable");
        var selection=new SongMenuSelection();
        selection.Change(1,true);Check(selection.Primary==0 && selection.Low==0 && selection.High==1,"Shift Right expands Opening through Middle");
        selection.Change(1,true);selection.Change(1,true);selection.Change(1,true);
        Check(selection.Primary==0 && selection.Secondary==3,"Shift range endpoint clamps instead of wrapping");
        selection.Change(-1,false);Check(selection.Primary==0 && selection.Secondary==0,"Ordinary arrow first collapses a range to the primary difficulty");
        selection.Change(-1,false);Check(selection.Primary==3 && selection.Secondary==3,"Next ordinary arrow wraps all four difficulties");
        selection.Update(1.0/60,false);
        Near(selection.Start,158.4,"Selector follows source 0.2 easing instead of jumping to Encore");
        Near(selection.End,170.4,"Right selector edge eases independently");
        Check(selection.Alpha(3)<1 && selection.Alpha(3)>.6,"Selected digit opacity also eases");
        for(int i=0;i<120;i++)selection.Update(1.0/60,false);
        Near(selection.Start,192,"Left edge snaps at source threshold");Near(selection.End,204,"Right edge settles at source coordinate");
        selection.Select(0);selection.Change(1,true);selection.Change(1,true);selection.Change(1,true);
        for(int i=0;i<120;i++)selection.Update(1.0/60,false);
        Check(selection.Background(0,0,1)>100 && selection.Background(54,0,2)>100,"Range strip carries different difficulty colors at its two ends");
        Check(SongMenuLogic.Slot("BACKSTAGE")==SongMenuLogic.Slot("ENCORE"),"Backstage occupies the fourth source slot");
        Check(SongMenuLogic.ChartForSlot(new[]{0,2},1)==0,"Equal-distance fallback prefers the lower available difficulty");
        Check(SongMenuLogic.ChartForSlot(new[]{2,3},0)==0,"Songs without Opening still select a valid chart");
        try{SongMenuLogic.Slot("UNKNOWN");throw new Exception("Unknown difficulty silently accepted");}catch(ArgumentException){count++;}
        try{SongMenuLogic.ChartForSlot(new int[0],0);throw new Exception("Empty chart set accepted");}catch(ArgumentException){count++;}
        for(int n=1;n<=13;n++)for(int i=-100;i<=100;i++)
            Check(SongMenuLogic.Wrap(i,n)>=0 && SongMenuLogic.Wrap(i,n)<n,"Wheel and held-arrow navigation wraps safely");
        Near(SongMenuLogic.ConfirmPanelX(0),-110,"Confirmation panel starts outside the native screen");
        Near(SongMenuLogic.ConfirmPanelX(.25),-110,"Confirmation panel retains its source 15-frame delay");
        Near(SongMenuLogic.ConfirmPanelX(1.25),4,"Confirmation panel reaches source x=4");
        Near(SongMenuLogic.ConfirmCardY(0),90,"Selected card begins at its wheel anchor");
        Near(SongMenuLogic.ConfirmCardY(.5),36,"Selected card arrives at its confirmation anchor");
        foreach(int fps in new[]{30,60,120,240})
        {
            double x=0;for(int frame=0;frame<fps;frame++)x=SongMenuLogic.Smooth(x,12,1.0/fps);
            Near(x,SongMenuLogic.Smooth(0,12,1),"Scrolling reaches the same location independent of render frame rate");
        }
        Near(SongMenuLogic.Smooth(0,10,1.0/60),3,"Native 0.3 lerp at 60 Hz is preserved");
        Check(SongMenuLogic.LevelFrame("9+")==19 && SongMenuLogic.LevelFrame("17+")==27,"Plus levels use the menu sheet's own frame order");
        int[] gradeEdges={600000,800000,850000,900000,950000,980000,990000,1000000,1004000,1008000,1009000,1010000};
        Check(ScoreGrade.Index(0)==13 && ScoreGrade.Name(0)=="","No score does not acquire a grade");
        for(int i=0;i<gradeEdges.Length;i++)
        {
            Check(ScoreGrade.Index(gradeEdges[i]-1)==12-i,"Grade below each original threshold");
            Check(ScoreGrade.Index(gradeEdges[i])==11-i,"Grade at each original threshold");
        }
        Check(ScoreGrade.Name(1009975)=="V+" && ScoreGrade.Name(1010000)=="VS","Reference screenshot grade agrees with current source thresholds");
        Check(ScoreGrade.Name(1009000)=="V+" && ScoreGrade.Name(1008999)=="V","V and V+ retain their exact source boundary");
        Console.WriteLine("PASS: "+count+" native song menu selection, real-chart difficulty, scrolling and panel assertions.");
    }
}
