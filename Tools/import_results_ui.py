"""Import native result/profile chrome and proportional sprite rating fonts."""
import json
from PIL import Image
from import_original import Archive, ORIGINAL, DEST
from import_gameplay_ui import main as import_ui

def main():
    names=['sp_classes','title_basic','sp_rate1225_star']+[f'sp_rate1225_{i}' for i in range(13)]
    import_ui(sprites=names,font_names=())
    archive=Archive(ORIGINAL/'data.win')
    for style in range(13):
        sprite=f'sp_rate1225_{style}';p=archive.named('SPRT')[sprite]
        width,height=archive.u32(p+4),archive.u32(p+8)
        count=archive.u32(p+84);atlas=Image.new('RGBA',(width*count,height));glyphs=[]
        for frame in range(count):
            image=Image.open(DEST/'Art'/f'{sprite}_{frame}.png').convert('RGBA');atlas.paste(image,(width*frame,0))
            left,top,right,bottom=image.getbbox() or (0,0,0,0)
            glyphs.append(dict(code=43+frame,x=width*frame+left,y=top,width=right-left,height=bottom-top,
                               # font_add_sprite(...,43,true,1) trims horizontal
                               # transparent padding for proportional glyphs.
                               # Retaining 'left' shifted the decimal into the
                               # next digit; the sprite origin still applies.
                               advance=right-left+1,offset=-archive.u32(p+48),offsetY=top-archive.u32(p+52),kerning=[]))
        glyphs.append(dict(code=63,x=0,y=0,width=0,height=0,advance=4,offset=0,offsetY=0,kerning=[]))
        name=f'rate_{style}';atlas.save(DEST/'Fonts'/f'{name}.png')
        (DEST/'Fonts'/f'{name}.json').write_text(json.dumps(dict(name=name,atlas=f'{name}.png',lineHeight=height,
            ascenderOffset=0,scaleX=1,scaleY=1,glyphs=glyphs),indent=2))

if __name__=='__main__':main()
