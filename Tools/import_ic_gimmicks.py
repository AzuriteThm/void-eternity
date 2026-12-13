"""Import IC's effect textures and native metadata from the user-supplied archive."""
import json,re,shutil
from pathlib import Path
from import_original import Archive,ORIGINAL,DEST,PROJECT,extract_art
from import_ic_stage_profiles import main as import_profiles

def main(skip_art=False):
    archive=Archive(ORIGINAL/'data.win');sprites=archive.named('SPRT')
    source=(PROJECT/'ThirdParty/infinity-creating/Assets/Scripts/View/SkinProvider.cs').read_text(encoding='utf-8-sig')
    prefixes=set(re.findall(r'"Play/(?:JacketMasks/)?((?:sp_|_filter_)[A-Za-z0-9_]+)',source))
    wanted={name for name in sprites if any(name.startswith(prefix.rstrip('_')) or prefix.startswith(name+'_') for prefix in prefixes)}
    wanted.update(name for name in sprites if name.startswith(('sp_ram_','sp_cover','sp_sk_star','sp_sc_firework','sp_sg_endblip','sp_angelstar_checker'))
        or name.startswith('sp_note_') and name.endswith(('_stopmotion','_extendnova','_stargazers','_allison')) or name=='sp_empty')
    wanted.update(['sp_stargazers_lanelines','sp_stargazers_judgeline','sp_holdnote_overlay_stargazers','sp_laneOverlay_allison'])
    if not skip_art:extract_art(archive,sorted(wanted))
    art=DEST/'Art';records=[]
    for name,p in sprites.items():
        if (art/f'{name}_0.png').is_file():
            records.append(dict(name=name,width=archive.u32(p+4),height=archive.u32(p+8),originX=archive.u32(p+48),originY=archive.u32(p+52),frames=archive.u32(p+84)))
    (art/'sprites.json').write_text(json.dumps(dict(sprites=records),indent=2),encoding='utf8')
    for i in range(4):
        source=art/f'pt_diamonddust_{i}.png'
        if source.exists():shutil.copyfile(source,art/f'sp_dust_{i}.png')
    font=json.loads((DEST/'Fonts/fnt_monacovs.json').read_text(encoding='utf-8-sig'))
    (DEST/'Fonts/fnt_monacovs.txt').write_text('code;x;y;width;height;advance;offset\n'+'\n'.join(';'.join(str(g[k]) for k in ['code','x','y','width','height','advance','offset']) for g in font['glyphs'])+'\n',encoding='utf8')
    import_profiles();print('Imported',len(wanted),'original IC effect sprite sets')

if __name__=='__main__':main()
