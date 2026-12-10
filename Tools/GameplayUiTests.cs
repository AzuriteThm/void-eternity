using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using VisionStarchasers;

static class GameplayUiTests
{
    static int count;
    static void Check(bool value,string name){count++;if(!value)throw new Exception("FAILED: "+name);}
    static void Main(string[] args)
    {
        Check(Enumerable.Range(0,4).Select(i=>GameplayLayout.X(0,i)).SequenceEqual(new float[]{126,149,172,195}),"original chip lane positions");
        Check(Enumerable.Range(0,3).Select(i=>GameplayLayout.X(8,i)).SequenceEqual(new float[]{137,160,183}),"original bumper lane positions");
        Check(GameplayLayout.NoteY(2,2,1.8f)==140 && GameplayLayout.JudgeY==144,"note origin and feedback line are distinct original anchors");
        Check(Math.Abs(GameplayLayout.NoteY(1,0,3)+20)<.0001,"Native speed 3 moves 160 source pixels per second");
        Check(Math.Abs(GameplayLayout.NoteY(1,0,5)+60)<.0001,"Native default speed 5 moves 200 source pixels per second");
        Check(Math.Abs(GameplayLayout.NoteY(1,0,20)+360)<.0001,"Native maximum speed 20 moves 500 source pixels per second");
        var regression=new RhythmSession(new[]{new NoteData{kind=1,lane=0,time=1},new NoteData{kind=2,lane=3,time=2,end=4}});
        var order=GameplayLayout.DrawOrder(regression.Notes);
        Check(order[0].Data.kind==2 && order[1].Data.kind==1,"earlier bumper still draws above later hold");
        var json=new JavaScriptSerializer{MaxJsonLength=10000000};int charts=0;
        foreach(string path in Directory.GetFiles(Path.Combine(args[0],"Charts"),"*.json"))
        {
            var chart=json.Deserialize<ChartData>(File.ReadAllText(path));var session=new RhythmSession(chart.notes);
            var planned=GameplayLayout.DrawOrder(session.Notes);charts++;
            Check(planned.Length==session.Notes.Length && planned.Distinct().Count()==planned.Length,"draw plan preserves all original note objects");
            var logical=planned.Select(n=>GameplayLayout.LogicalLane(n.Data)).ToArray();
            Check(logical.SequenceEqual(logical.OrderBy(i=>i)),"all four chip/hold lanes precede all bumper lanes");
            Check(planned.GroupBy(n=>GameplayLayout.LogicalLane(n.Data)).All(g=>g.Select(n=>n.Data.time).SequenceEqual(g.Select(n=>n.Data.time).OrderBy(t=>t))),"time order within original logical lanes");
        }
        Check(charts==724,"all current charts receive original lane draw ordering");
        var sprites=json.Deserialize<SpriteGeometryCatalog>(File.ReadAllText(Path.Combine(args[0],"Art","sprites.json"))).sprites.ToDictionary(s=>s.name);
        Check(sprites["sp_note_chip_normal"].originX==11 && sprites["sp_note_chip_normal"].originY==3,"chip origin is read from archive");
        Check(sprites["sp_note_bumper_normal"].originX==53 && sprites["sp_note_bumper_timing_normal"].originX==53,"normal and timing bumper retain transparent-margin origins");
        Check(sprites["sp_note_hold_normal"].originY==0 && sprites["sp_note_hold_normal"].height==1,"hold body retains original one-pixel texture");
        var beam=sprites["sp_pressindicator_iidxstyle"];
        Check(beam.width==22 && beam.height==144 && beam.originX==11 && beam.originY==144 && beam.frames==2,"key beam uses original bottom-centered 22x144 sprite and both lane colors");
        foreach(string file in new[]{"fnt_monacovs","fnt_credits","combo","fnt_phosphor"})
        {
            var font=json.Deserialize<BitmapFontData>(File.ReadAllText(Path.Combine(args[0],"Fonts",file+".json")));
            var metrics=new BitmapFontMetrics(font);
            Check(metrics.Measure("1010000")>0 && metrics.Measure("0")>0,"original HUD score font measures digits");
            Check(metrics.Measure("")==0,"empty bitmap text is safe");
        }
        var nativeFont=new BitmapFontMetrics(json.Deserialize<BitmapFontData>(File.ReadAllText(Path.Combine(args[0],"Fonts","fnt_monacovs.json"))));
        var smallFont=new BitmapFontMetrics(json.Deserialize<BitmapFontData>(File.ReadAllText(Path.Combine(args[0],"Fonts","fnt_phosphor.json"))));
        Check(smallFont.Data.ascenderOffset==6 && smallFont.Data.lineHeight==10,"Phosphor retains source ascent and logical line height");
        Check(smallFont.GlyphY(smallFont.Glyph('A'),0)+7==1,"Atlas A begins at row seven and displays one pixel below its text anchor");
        Check(smallFont.GlyphY(smallFont.Glyph('g'),0)+16==10,"Descender remains inside the ten-pixel logical line");
        Check(nativeFont.GlyphY(nativeFont.Glyph('A'),20)==20,"Zero-ascent Monaco HUD retains its accepted vertical coordinates");
        Check(nativeFont.Glyph(0x4e00).code==9647,"unsupported text uses original fallback glyph");
        var combo=new BitmapFontMetrics(json.Deserialize<BitmapFontData>(File.ReadAllText(Path.Combine(args[0],"Fonts","combo.json"))));
        Check(combo.Glyph('2').offsetY==-4 && combo.Glyph('2').offset==-4,"sprite-font origin bearing keeps combo above the judgement label");
        var s=new RhythmSession(new[]{new NoteData{kind=2,lane=0,time=1,end=3,ticks=3,tickInterval=.5},new NoteData{kind=0,lane=3,time=1.7f}});
        var effects=new OriginalHitEffects();s.Judged+=effects.Emit;s.Press(0,1);s.Tick(1.5);
        Check(effects.Particles.Count>0,"pause regression begins with active old particles");
        int before=s.Resolved;effects.SynchronizeAfterPause(s,0,1.6);
        Check(s.Resolved==before+1 && s.Counts[3]==1,"resume still settles early-released tail scoring");
        Check(effects.Particles.Count==0 && effects.Indicators.Count==0,"resume synchronization cannot generate ghost feedback");
        s.Press(3,1.7f);
        Check(effects.Indicators.Count==1 && effects.Indicators[0].Lane==3,"first real hit after resume creates fresh feedback on the correct lane");
        Check(effects.Particles.All(p=>p.Kind==0 && p.Lane==3 && GameplayLayout.X(p.Kind,p.Lane)==195),"post-resume particles use original native lane anchor");
        effects.Prune(10);Check(effects.Particles.Count==0 && effects.Indicators.Count==0,"resumed effects expire without lingering");
        Console.WriteLine("PASS: "+count+" gameplay UI/layout/pause assertions.");
    }
}
