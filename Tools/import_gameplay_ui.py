#!/usr/bin/env python3
"""Import the supplied original's default gameplay HUD, origins and bitmap fonts.

FONT layout reference (no implementation code copied):
https://github.com/UnderminersTeam/UndertaleModTool/blob/master/UndertaleModLib/Models/UndertaleFont.cs
"""
import bz2
import ctypes
import json
from pathlib import Path
import struct
import subprocess
import tempfile
from PIL import Image
from import_original import Archive, ORIGINAL, DEST, PROJECT, extract_art

HUD_SPRITES=['sp_gameplayoverlay2024','sp_2024cc_score','sp_fc_indicator',
    'sp_newdifficultyindicator','sp_newdifficultylevel','sp_newdifficultynumbers',
    'sp_laneOverlay','sp_noteLaneOverlay','sp_2024pause_bar','sp_2024pause_cursor',
    'sp_newtransitiondrapes','sp_transitionbg','sp_transitionjacket','sp_transition_diamond','sp_fullcombo','sp_allcrit',
    'sp_2024pause_menu','sp_judgements','sp_judgements_2','sp_pressindicator_iidxstyle','sp_holdnote_overlay']

def main(sprites=HUD_SPRITES,font_names=('fnt_monacovs','fnt_credits','fnt_phosphor')):
    archive=Archive(ORIGINAL/'data.win')
    extract_art(archive,sprites)
    art=DEST/'Art';fonts=DEST/'Fonts';fonts.mkdir(exist_ok=True)
    records=[]
    for name,p in archive.named('SPRT').items():
        if not (art/f'{name}_0.png').is_file():continue
        records.append({'name':name,'width':archive.u32(p+4),'height':archive.u32(p+8),
            'originX':archive.u32(p+48),'originY':archive.u32(p+52),'frames':archive.u32(p+84)})
    (art/'sprites.json').write_text(json.dumps({'sprites':records},indent=2))
    with tempfile.TemporaryDirectory(prefix='vision-font-qoi-') as folder:
        library=Path(folder)/'qoi.so'
        subprocess.run(['gcc','-O2','-shared','-fPIC',str(PROJECT/'Tools/gm_qoi.c'),'-o',str(library)],check=True)
        lib=ctypes.CDLL(str(library));lib.decode_fioq.argtypes=[ctypes.c_void_p,ctypes.c_size_t,ctypes.c_void_p,ctypes.c_size_t]
        pages=archive.pointers('TXTR');cache={}
        def image(tp):
            x,y,w,h,dx,dy,dw,dh,ow,oh,page=struct.unpack_from('<10Hh',archive.data,tp)
            if page not in cache:
                p=pages[page];data=archive.data[archive.u32(p+24):archive.u32(p+24)+archive.u32(p+8)]
                if data[:4]==b'2zoq':data=bz2.decompress(data[12:])
                if data[:4]!=b'fioq':raise ValueError('Unsupported font atlas encoding')
                width,height=struct.unpack_from('<HH',data,4);pixels=ctypes.create_string_buffer(width*height*4)
                if lib.decode_fioq(data,len(data),pixels,width*height)<0:raise ValueError('Font atlas decode failed')
                cache[page]=Image.frombytes('RGBA',(width,height),pixels.raw)
            result=Image.new('RGBA',(ow,oh));patch=cache[page].crop((x,y,x+w,y+h))
            if (w,h)!=(dw,dh):patch=patch.resize((dw,dh),Image.Resampling.NEAREST)
            result.paste(patch,(dx,dy));return result
        for name in font_names:
            p=archive.named('FONT')[name]
            if archive.u32(p+48)!=0:raise ValueError('SDF font requires a separate renderer')
            atlas=image(archive.u32(p+28));glyphs=[]
            for gp in struct.unpack_from('<'+'I'*archive.u32(p+56),archive.data,p+60):
                code,x,y,w,h,advance,offset,zero,count=struct.unpack_from('<5H4h',archive.data,gp)
                if zero!=0 or count<0 or x+w>atlas.width or y+h>atlas.height:raise ValueError('Invalid font glyph')
                pairs=[{'previous':ch,'adjustment':value} for ch,value in
                    (struct.unpack_from('<hh',archive.data,gp+18+i*4) for i in range(count))]
                glyphs.append({'code':code,'x':x,'y':y,'width':w,'height':h,'advance':advance,'offset':offset,'kerning':pairs})
            data={'name':name,'atlas':name+'.png','lineHeight':archive.u32(p+52),
                  'ascenderOffset':struct.unpack_from('<i',archive.data,p+40)[0],
                  'scaleX':struct.unpack_from('<f',archive.data,p+32)[0],
                  'scaleY':struct.unpack_from('<f',archive.data,p+36)[0],'glyphs':glyphs}
            atlas.save(fonts/data['atlas']);(fonts/(name+'.json')).write_text(json.dumps(data,indent=2))
            if name=='fnt_monacovs':
                # Pre-tint each glyph, preserving the original per-glyph gradient.
                for style,top,bottom in [('title',7209215,16711896),('artist',16711858,16719647)]:
                    tinted=atlas.copy()
                    for glyph in glyphs:
                        x,y,w,h=[glyph[k] for k in ('x','y','width','height')]
                        for row in range(h):
                            t=row/max(1,h-1)
                            color=tuple(round(((top>>(i*8))&255)*(1-t)+((bottom>>(i*8))&255)*t) for i in range(3))
                            for col in range(w):
                                r,g,b,alpha=atlas.getpixel((x+col,y+row))
                                tinted.putpixel((x+col,y+row),(r*color[0]//255,g*color[1]//255,b*color[2]//255,alpha))
                    tinted.save(fonts/f'{name}_{style}.png')
        p=archive.named('SPRT')['sp_combofont_newer'];count=archive.u32(p+84)
        atlas=Image.new('RGBA',(320,320));glyphs=[]
        for frame in range(count):
            glyph=image(archive.u32(p+88+frame*4));bounds=glyph.getbbox();x=(frame%10)*32;y=(frame//10)*32
            atlas.paste(glyph,(x,y))
            left,top,right,bottom=bounds if bounds else (0,0,16,32)
            glyphs.append({'code':32+frame,'x':x+left,'y':y+top,'width':right-left,'height':bottom-top,
                           'advance':right-left-7,'offset':left-archive.u32(p+48),
                           'offsetY':top-archive.u32(p+52),'kerning':[]})
        atlas.save(fonts/'combo.png')
        (fonts/'combo.json').write_text(json.dumps({'name':'combo','atlas':'combo.png','lineHeight':32,
            'ascenderOffset':0,'scaleX':1,'scaleY':1,'glyphs':glyphs},indent=2))
        if __import__('os').name=='nt':
            import _ctypes
            _ctypes.FreeLibrary(lib._handle);lib._handle=0
    for name in ['sfx_startsong_2024','sfx_songsel_beginsong']:
        p=archive.named('SOND')[name]
        if archive.u32(p+28)!=0:raise ValueError('External transition audio group')
        archive.sound(name,DEST/'Audio'/f'{name}.ogg')
    print(f'Imported {len(sprites)} sprite sets, sprite origins, {len(font_names)+1} bitmap fonts and transition audio.')

if __name__=='__main__':main()
