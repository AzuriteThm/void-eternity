using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace InfinityCreatingPlayer.View
{
    public readonly struct NativeDialogueSnapshot
    {
        public readonly string Speaker,Text,VisibleText;
        public readonly double PageTimeMs;
        public readonly float BoxY,TextY;
        public readonly int Lines;
        public readonly bool Visible;
        public NativeDialogueSnapshot(string speaker,string text,string visible,double time,float boxY,float textY,int lines,bool active)
        {Speaker=speaker;Text=text;VisibleText=visible;PageTimeMs=time;BoxY=boxY;TextY=textY;Lines=lines;Visible=active;}
    }
    public sealed partial class NativeStageScene
    {
        struct DialogueGlyph {public char c;public float x,y,advance;public Color color;public string effect;}
        sealed class DialogueLayout {public List<DialogueGlyph> glyphs=new List<DialogueGlyph>();public int lines=1;public string text;}
        readonly Dictionary<string,DialogueLayout> dialogueLayouts=new Dictionary<string,DialogueLayout>();
        static readonly Dictionary<string,long> DialogueColors=new Dictionary<string,long>
        {{"red",255},{"white",16777215},{"aqua",16776960},{"think",16764160},{"black",0},{"dawn",16724071},{"wkeeper",11960319},{"sat",15564799},{"alli",8978303},{"tsuki",11960319},{"setsuki",5898192},{"kisho",10073599},{"chiyo",39423},{"kot",16749568},{"eri",16744353},{"miri",5197823}};
        DialogueLayout LayoutDialogue(NativeDialogueCue cue,string playerName)
        {
            string raw=(cue.rawText??cue.text??"").Replace("{0}",playerName);
            if(dialogueLayouts.TryGetValue(raw,out var layout))return layout;
            layout=new DialogueLayout();var glyphs=layout.glyphs;var text=new StringBuilder();Color color=Color.white;string effect="normal";
            for(int i=0;i<raw.Length;i++)
            {
                char c=raw[i];
                if(c=='`'&&i+1<raw.Length)
                {
                    char flag=raw[++i];string argument="";
                    if(i+1<raw.Length&&raw[i+1]=='{')
                    {int end=raw.IndexOf('}',i+2);if(end>=0){argument=raw.Substring(i+2,end-i-2).Trim().ToLowerInvariant();i=end;}}
                    if(flag=='c'){color=DialogueColors.TryGetValue(argument,out long rgb)?C(rgb,1):Color.white;continue;}
                    if(flag=='e'){effect=argument;continue;}
                    if(flag=='r'){color=Color.white;effect="normal";continue;}
                    if(flag!='`')continue;c='`';
                }
                float advance=Font().TryGetGlyph(c,out _,out float width,out _)?width:0;
                glyphs.Add(new DialogueGlyph{c=c,advance=advance,color=color,effect=effect});text.Append(c);
            }
            float x=0;int row=0;
            for(int i=0;i<glyphs.Count;i++)
            {
                var g=glyphs[i];
                if(g.c=='\n'){x=0;row++;g.advance=0;}
                else if(g.c==' ')
                {
                    float next=g.advance;for(int j=i+1;j<glyphs.Count&&glyphs[j].c!=' '&&glyphs[j].c!='\n';j++)next+=glyphs[j].advance;
                    if(x+next>308){x=0;row++;g.advance=0;}
                }
                g.x=x;g.y=row*10;glyphs[i]=g;x+=g.advance;
            }
            layout.lines=row+1;layout.text=text.ToString();dialogueLayouts[raw]=layout;return layout;
        }
        NativeDialogueCue CurrentDialogue(out NativeDialogueCue previous)
        {
            previous=null;NativeDialogueCue cue=null;var script=TimedScript();if(script==null)return null;
            foreach(var candidate in script.cues)if(candidate.time*1000<=ms&&!candidate.modOnly){previous=cue;cue=candidate;}
            return cue;
        }
        public NativeDialogueSnapshot SampleTimedDialogue(string playerName)
        {
            if(Native!=null&&!NativeEntryPolicy.StoryDialogue(Native.Entry))return default;
            var cue=CurrentDialogue(out var previous);if(cue==null)return default;
            var content=cue.clear?previous:cue;if(content==null)return default;
            var layout=LayoutDialogue(content,playerName);double age=Math.Max(0,ms-cue.time*1000);
            float target=162-Mathf.Clamp(layout.lines,2,10)*10;
            float from=previous==null?180:162-Mathf.Clamp(LayoutDialogue(previous,playerName).lines,2,10)*10;
            if(cue.clear){from=target;target=180;}
            float curve=age>=1000?1:1-Mathf.Pow(2,-10*(float)(age/1000));
            float boxY=Mathf.Lerp(from,target,curve),textY=layout.lines==1?162:177-layout.lines*10;
            int count=cue.clear?0:Math.Min(layout.text.Length,(int)(age/10));
            return new NativeDialogueSnapshot(content.speaker,content.text.Replace("{0}",playerName),layout.text.Substring(0,count),cue.time*1000,boxY,textY,layout.lines,boxY<180);
        }
        void DrawTimedNativeDialogue(string playerName)
        {
            var frame=SampleTimedDialogue(playerName);if(!frame.Visible)return;
            var cue=CurrentDialogue(out var previous);var content=cue.clear?previous:cue;var layout=LayoutDialogue(content,playerName);
            Sprite("sp_dialogue",0,0,frame.BoxY,1,1,0,Color.white,0);
            string[] names={"","Saturday","Allison","Kotomi","Eri","Chiyo","Tsuki","Dawn","Storyteller","Kanshi","Aoi"};
            Sprite("sp_dialogue_grads",Math.Max(0,Array.IndexOf(names,frame.Speaker)),0,frame.BoxY+9,1,1,0,Color.white,0);
            if(frame.Speaker.Length>0){Sprite("sp_namebox_new",0,0,frame.BoxY,1,1,0,Color.white,0);Text(frame.Speaker,43-Font().Measure(frame.Speaker)/2,frame.BoxY+1,Color.white,0);}
            double age=(ms-frame.PageTimeMs)/1000;
            for(int i=0;i<Math.Min(frame.VisibleText.Length,layout.glyphs.Count);i++)
            {
                var g=layout.glyphs[i];if(g.c=='\n'||g.advance==0)continue;float y=g.y;Color color=g.color;
                if(g.effect=="wave")y+=Mathf.Sin((float)age*4+(i+1)/2f);
                if(g.effect=="jitter")y+=R((int)(age*15)*41+i,-1,0);
                if(g.effect=="rcolor")color=C(new long[]{16777215,16724071,11960319,15564799}[Hash((int)(age*4.5)*41+i)%4],1);
                Text(g.c.ToString(),6+g.x,frame.TextY+y,color,0);
            }
        }
    }
}
