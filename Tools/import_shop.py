"""Import scene_newstore art and product/eligibility data from the supplied copy."""
import json
import re
import subprocess
from pathlib import Path
from import_original import Archive, ORIGINAL, DEST, PROJECT
from import_gameplay_ui import main as import_ui

def structs(source, name):
    at=source.index('[',source.index(name+' ='))+1
    depth=0;quoted=False;escape=False;start=None
    for i in range(at,len(source)):
        ch=source[i]
        if quoted:
            if escape: escape=False
            elif ch=='\\': escape=True
            elif ch=='"': quoted=False
            continue
        if ch=='"':quoted=True
        elif ch=='{':
            if depth==0:start=i
            depth+=1
        elif ch=='}':
            depth-=1
            if depth==0:yield source[start:i+1]
        elif ch==']' and depth==0:return
    raise ValueError('Unterminated product array')

def field(block,name):
    return json.loads(re.search(r'\b'+name+r':\s*("(?:[^"\\]|\\.)*")',block).group(1))

def main():
    folder=PROJECT/'Docs/Research/Shop';folder.mkdir(exist_ok=True)
    path=folder/'gml_GlobalScript_create_store_objects.gml'
    if not path.exists():
        subprocess.run([str(PROJECT/'Tools/LocalGmlInspect/bin/Debug/net10.0/LocalGmlInspect.exe'),
            str(ORIGINAL/'data.win'),str(folder),'gml_GlobalScript_create_store_objects'],check=True)
    source=path.read_text(encoding='utf-8-sig')
    catalog=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))
    songs={s['title']:s for s in catalog['songs'] if s['category']!='SHATTER'}
    products=[]
    for block in structs(source,'global.store_songs'):
        title=field(block,'song_name');song=songs[title]
        cost=int(re.search(r'cost:\s*(\d+)',block).group(1))
        req=re.search(r'unlockreq:\s*UnknownEnum.Value_(\d+)',block);req=int(req.group(1)) if req else 0
        products.append(dict(key='song/'+str(song['id']),kind=0,songId=song['id'],title=title,cost=cost,
            storyThreshold={0:0,1:16,2:27,3:34}[req],requiresAllSongs=req==3,requiresStargazers=req==3,
            hint={0:'',1:'Complete Chapter 4: hidden/boundary.',2:'Complete Chapter 6: terminal/journey.',
                3:'Complete the game, purchase every shop song and unlock STARGAZERS.'}[req]))
    for block in structs(source,'global.store_outfits'):
        key=field(block,'key');cost=int(re.search(r'cost:\s*(\d+)',block).group(1))
        story=re.search(r'return sp >= (\d+)',block);scan=re.search(r'check_soundscan_progress\((\d+), (\d+)\)',block)
        map11='map11progress' in block
        products.append(dict(key='portrait/'+key,kind=1,portrait=key,title=field(block,'title'),cost=cost,
            storyThreshold=int(story.group(1)) if story and not map11 else 0,
            requiresStargazers='"su_106"' in block,
            soundscanMap=11 if map11 else int(scan.group(1)) if scan else 0,
            soundscanThreshold=int(story.group(1)) if map11 else int(scan.group(2)) if scan else 0,
            hint=field(block,'unlock_hint')))
    assert len(products)==80 and len({p['key'] for p in products})==80
    (DEST/'shop.json').write_text(json.dumps(dict(products=products),ensure_ascii=False,indent=2),encoding='utf-8')
    sprites=['sp_newstore_checker','sp_newstore_gradient2','sp_newstore_difflabel','sp_newstore_jacketbg',
        'sp_newstore_object','sp_newstore_sotd','sp_newstore_topwindow','pt_dollar','sp_tori','sp_alreadyown','song_generic']
    sprites += ['sp_cs_'+p['portrait'] for p in products if p['kind']==1]
    import_ui(sprites=sprites,font_names=('fnt_superstar',))
    archive=Archive(ORIGINAL/'data.win')
    for name in ['bgm_store_350','sfx_songsel_sweep']:archive.sound(name,DEST/'Audio'/f'{name}.ogg')
    print('Imported 55 song products, 25 outfits, original eligibility rules, shop art, heading font and audio.')

if __name__=='__main__':main()
