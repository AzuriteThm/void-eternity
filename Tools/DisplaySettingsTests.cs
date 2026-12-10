using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class DisplaySettingsTests
{
    static int count;
    static void Check(bool ok,string message){count++;if(!ok)throw new Exception("FAILED: "+message);}
    static bool Near(double a,double b)=>Math.Abs(a-b)<.0001;
    static void Main(string[] args)
    {
        var json=new JavaScriptSerializer();
        var font=new BitmapFontMetrics(json.Deserialize<BitmapFontData>(File.ReadAllText(Path.Combine(args[0],"Fonts/combo.json"))));
        foreach(string value in new[]{"0","1","8","9","10","11","99","100","111","999","1000","9999","1010000","100.00%","99.50%","0.00%"})
        {
            float origin=font.AlignedX(value,GameplayLayout.ComboCenterX,1,true);
            float pen=0,left=float.PositiveInfinity,right=float.NegativeInfinity;int previous=-1;
            foreach(char ch in value)
            {
                var glyph=font.Glyph(ch);pen+=font.Kerning(glyph,previous)*font.Data.scaleX;
                if(glyph.width>0 && glyph.height>0)
                {left=Math.Min(left,origin+pen+glyph.offset*font.Data.scaleX);right=Math.Max(right,origin+pen+(glyph.offset+glyph.width)*font.Data.scaleX);}
                pen+=glyph.advance*font.Data.scaleX;previous=ch;
            }
            Check(Near((left+right)/2,160),"visible top number is centered for "+value);
            Check(Near(font.AlignedX(value,295,2),295-font.Measure(value)),"score/other bitmap text retains advance-based alignment");
            Check(Near(font.AlignedX(value,0,0,true)+left-origin,0),"visible left alignment handles sprite origin bearings");
        }
        Check(font.AlignedX("",160,1,true)==160,"empty visible text is safe");
        Check(GameplayLayout.ComboCenterX==GameplayLayout.Width/2,"top number anchor is the native canvas center");
        var s=new RhythmSession(Enumerable.Range(0,5).Select(i=>new NoteData{kind=0,lane=i%4,time=1+i}));
        Check(s.MaximumScore==1010000 && s.Accuracy==100 && s.XAccuracy==100,"original display defaults before any judgement");
        Check(TopNumberDisplay.Text(0,s)=="" && TopNumberDisplay.Text(4,s)=="1010000","hidden and max-score top displays");
        Check(TopNumberDisplay.Text(5,s)=="100.00%" && TopNumberDisplay.Text(6,s)=="100.00%","accuracy defaults include two decimals and percent");
        s.Press(0,1);Check(s.Score==202000 && s.MaximumScore==1010000,"AC retains attainable maximum");
        s.Press(1,2.05);Check(s.MaximumScore==1008000 && s.Accuracy==100 && Near(s.XAccuracy,99.504950495),"CRITICAL lowers X-accuracy and attainable score");
        s.Press(2,3.1);Check(s.MaximumScore==956000,"GREAT max-score loss follows original 0.26 weight");
        s.Press(3,4.14);Check(s.MaximumScore==854000 && TopNumberDisplay.Text(1,s)=="3","GOOD preserves the original combo freeze");
        s.Tick(6);
        Check(s.Counts.All(c=>c==1) && s.MaximumScore==652000 && s.Score==652000,"final attainable maximum equals final accumulated score");
        Check(TopNumberDisplay.Text(1,s)=="0" && TopNumberDisplay.Text(2,s)=="6" && TopNumberDisplay.Text(3,s)=="652000","combo, EX and accumulated-score modes use real score state");
        Check(TopNumberDisplay.Text(5,s)=="65.00%" && TopNumberDisplay.Text(6,s)=="64.55%","original accuracy weights and X-accuracy normalization");
        var culture=System.Globalization.CultureInfo.CurrentCulture;
        try
        {System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("de-DE");Check(TopNumberDisplay.Text(6,s)=="64.55%","top percentages never request an unsupported locale comma");}
        finally{System.Threading.Thread.CurrentThread.CurrentCulture=culture;}
        foreach(float offset in new[]{-300f,-100f,0f,100f,300f})
        {
            var visual=GameplayLayout.VisualTime(1,offset);
            Check(Near(GameplayLayout.NoteY(1,visual,1.8f),140-offset/1000*136),"visual offset shifts notes with original sign");
            var judged=new RhythmSession(new[]{new NoteData{kind=0,lane=0,time=1}});
            judged.Press(0,1);
            Check(judged.AllCritical && judged.LastError==0,"visual offset does not enter scoring time");
        }
        Check(OriginalLaneFeedback.DrawAlpha(0)==0 && OriginalLaneFeedback.DrawAlpha(.5f)==.125f && OriginalLaneFeedback.DrawAlpha(1)==.25f,"beam opacity preserves original default and limits");
        Check(OriginalLaneFeedback.DrawAlpha(-1)==0 && OriginalLaneFeedback.DrawAlpha(2)==.25f,"out-of-range opacity cannot brighten beyond original multiplier");
        foreach(bool show in new[]{false,true})
        {
            var profile=json.Deserialize<LocalProfile>("{\"version\":3,\"showCombo\":"+show.ToString().ToLowerInvariant()+",\"keys\":[\"A\",\"S\",\"L\",\"Semicolon\"],\"speed\":2.3,\"offsetMs\":42,\"volume\":0.4,\"records\":[{\"key\":\"legacy\",\"score\":1000123}]} ");
            profile.UpgradeDisplaySettings();
            Check(profile.topNumberMode==(show?1:0) && profile.showCombo==show,"v3 combo preference migrates to the corresponding top mode");
            Check(profile.showFcAcIndicator && profile.laneBeamOpacity==.5f && profile.visualOffsetMs==0,"new display options migrate to original-compatible defaults");
            Check(profile.keys.SequenceEqual(new[]{"A","S","L","Semicolon"}) && profile.records.Single().score==1000123 && profile.offsetMs==42 && Near(profile.speed,2.3) && Near(profile.volume,.4),"display migration preserves bindings, records and calibration");
            profile.version=4;profile.topNumberMode=6;profile.laneBeamOpacity=.8f;profile.visualOffsetMs=-123;profile.showFcAcIndicator=false;
            var saved=json.Deserialize<LocalProfile>(json.Serialize(profile));saved.UpgradeDisplaySettings();
            Check(saved.topNumberMode==6 && !saved.showFcAcIndicator && Near(saved.laneBeamOpacity,.8f) && saved.visualOffsetMs==-123,"new settings survive a profile round trip and repeat loading");
        }
        var corrupt=new LocalProfile{version=4,topNumberMode=99,laneBeamOpacity=float.NaN,visualOffsetMs=float.PositiveInfinity};corrupt.UpgradeDisplaySettings();
        Check(corrupt.topNumberMode==6 && corrupt.laneBeamOpacity==.5f && corrupt.visualOffsetMs==300,"invalid saved settings clamp or recover safely");
        var v4Profile=new LocalProfile{version=4,topNumberMode=6,laneBeamOpacity=.8f,visualOffsetMs=-123,gameplayGlow=false,backgroundParticles=0};
        v4Profile.UpgradeDisplaySettings();
        Check(v4Profile.gameplayGlow && v4Profile.backgroundParticles==1 && v4Profile.topNumberMode==6 && v4Profile.visualOffsetMs==-123 && Near(v4Profile.laneBeamOpacity,.8),"v4 display preferences survive the addition of original background defaults");
        v4Profile.version=5;v4Profile.gameplayGlow=false;v4Profile.backgroundParticles=3;
        var restored=json.Deserialize<LocalProfile>(json.Serialize(v4Profile));restored.UpgradeDisplaySettings();
        Check(!restored.gameplayGlow && restored.backgroundParticles==3,"v5 background options survive saving and repeated loading");
        restored.backgroundParticles=99;restored.UpgradeDisplaySettings();Check(restored.backgroundParticles==3,"corrupt particle density clamps to its supported range");
        Console.WriteLine("PASS: "+count+" top-number centering, display values, visual offset and profile migration assertions.");
    }
}
