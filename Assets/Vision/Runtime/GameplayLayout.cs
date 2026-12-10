using System;
using System.Collections.Generic;
using System.Linq;

namespace VisionStarchasers
{
    // cc_Create lane positions and TARGET_Y_POS, in the original 320x180 canvas.
    public static class GameplayLayout
    {
        public const float Width=320,Height=180,JudgeY=144,NoteHitY=140,LanePitch=23,ComboCenterX=Width/2;
        public static float X(int kind,int lane)
        {
            if(lane<0 || lane>(NoteKinds.IsBumper(kind)?2:3)) throw new ArgumentOutOfRangeException(nameof(lane));
            return NoteKinds.IsBumper(kind)?137+23*lane:126+23*lane;
        }
        public static int LogicalLane(NoteData note) => NoteKinds.IsBumper(note.kind)?4+note.lane:note.lane;
        public static LiveNote[] DrawOrder(IEnumerable<LiveNote> notes) => notes.OrderBy(n=>LogicalLane(n.Data)).ThenBy(n=>n.Data.time).ToArray();
        // cc_Create: mod_scrollspeed = op_note_speed / 5 + 1;
        // NoteModsY: timestamps in milliseconds * .1 * mod_scrollspeed.
        public static float NoteY(double noteTime,double visualTime,float speed) => (float)(-4+IcNoteMotion.YFromScroll((noteTime-visualTime)*1000,0,0,0,IcNoteMotion.SpeedToScroll(speed),0));
        // note_rendering Draw adds visual_offset to the note's distance, not
        // to judgement or feedback time. Positive values move the notes upward.
        public static double VisualTime(double judgementTime,float visualOffsetMs) => judgementTime-visualOffsetMs/1000.0;
        // Original hold.held latches false on the first release; re-pressing can
        // recover sustain units but cannot undo a judged tail or brighten its body.
        public static float HoldAlpha(LiveNote note) => note.State==NoteState.Holding
            && (!note.HeadHit || note.TailResolved) ? .5f : 1f;
    }
    [Serializable] public sealed class SpriteGeometry
    {public string name;public int width,height,originX,originY,frames;}
    [Serializable] public sealed class SpriteGeometryCatalog {public SpriteGeometry[] sprites;}
    [Serializable] public sealed class GlyphKerning {public int previous,adjustment;}
    [Serializable] public sealed class BitmapGlyph
    {public int code,x,y,width,height,advance,offset,offsetY;public GlyphKerning[] kerning;}
    [Serializable] public sealed class BitmapFontData
    {public string name,atlas;public int lineHeight,ascenderOffset;public float scaleX=1,scaleY=1;public BitmapGlyph[] glyphs;}
    public sealed class BitmapFontMetrics
    {
        public readonly BitmapFontData Data;
        readonly Dictionary<int,BitmapGlyph> glyphs;
        public BitmapFontMetrics(BitmapFontData data)
        {Data=data;glyphs=data.glyphs.ToDictionary(g=>g.code);}
        public BitmapGlyph Glyph(int code)
        {if(glyphs.TryGetValue(code,out var g))return g;return glyphs.TryGetValue(9647,out g)?g:glyphs[63];}
        public int Kerning(BitmapGlyph glyph,int previous)
        {
            if(glyph.kerning!=null)foreach(var pair in glyph.kerning)if(pair.previous==previous)return pair.adjustment;
            return 0;
        }
        public float Measure(string text)
        {
            float width=0;int previous=-1;
            foreach(char c in text){var glyph=Glyph(c);width+=glyph.advance+Kerning(glyph,previous);previous=c;}
            return width*Data.scaleX;
        }
        public float GlyphY(BitmapGlyph glyph,float anchor)=>anchor+glyph.offsetY*Data.scaleY-Data.ascenderOffset;
        public float AlignedX(string value,float anchor,int align,bool visibleBounds=false)
        {
            if(!visibleBounds)return anchor-(align==1?Measure(value)/2:align==2?Measure(value):0);
            float pen=0,left=float.PositiveInfinity,right=float.NegativeInfinity;int previous=-1;
            foreach(char c in value)
            {
                var glyph=Glyph(c);pen+=Kerning(glyph,previous)*Data.scaleX;
                if(glyph.width>0 && glyph.height>0)
                {
                    left=Math.Min(left,pen+glyph.offset*Data.scaleX);
                    right=Math.Max(right,pen+(glyph.offset+glyph.width)*Data.scaleX);
                }
                pen+=glyph.advance*Data.scaleX;previous=c;
            }
            if(float.IsPositiveInfinity(left))return anchor;
            return anchor-(align==1?(left+right)/2:align==2?right:left);
        }
    }
}
