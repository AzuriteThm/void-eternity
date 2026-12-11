"""Import Soundscan v2 maps, rewards, gates and challenge descriptions from the supplied copy."""
import json
import re
import subprocess
import hashlib
from import_original import Archive, ORIGINAL, DEST, PROJECT
from import_gameplay_ui import main as import_ui

def arguments(text, start):
    """Read a call or array without splitting nested calls, structs or quoted text."""
    pairs={'(':')','[':']','{':'}'}
    stack=[pairs[text[start]]]; quoted=False;escape=False;begin=start+1;parts=[]
    for at in range(start+1,len(text)):
        ch=text[at]
        if quoted:
            if escape:escape=False
            elif ch=='\\':escape=True
            elif ch=='"':quoted=False
            continue
        if ch=='"':quoted=True
        elif ch in pairs:stack.append(pairs[ch])
        elif ch in ')]}':
            assert stack.pop()==ch
            if not stack:
                parts.append(text[begin:at].strip());return parts
        elif ch==',' and len(stack)==1:parts.append(text[begin:at].strip());begin=at+1
    raise ValueError('Unterminated source expression')

def calls(text, name):
    return [arguments(text,m.end()-1) for m in re.finditer(r'new '+name+r'\(',text)]

def main(skip_art=False):
    folder=PROJECT/'Docs/Research/Soundscan';folder.mkdir(exist_ok=True)
    names=['gml_GlobalScript_create_soundscan_maps','gml_GlobalScript_create_soundscan_challenges','gml_GlobalScript_create_profile_titles']
    if not all((folder/(n+'.gml')).is_file() for n in names):
        subprocess.run([str(PROJECT/'Tools/LocalGmlInspect/bin/Debug/net10.0/LocalGmlInspect.exe'),str(ORIGINAL/'data.win'),str(folder),*names],check=True)
    source=(folder/(names[0]+'.gml')).read_text(encoding='utf-8-sig')
    active=json.loads(re.search(r'global.ss_map_list = (\[.*?\]);',source).group(1))
    rows=arguments(source,source.index('[',source.index('global.soundscan_maps =')))
    maps=[]
    for mid,row in enumerate(rows):
        args=arguments(row,row.index('('))
        rewards=[]
        for r in calls(args[1],'ss_reward'):
            rewards.append(dict(ep=int(r[0]),type=int(r[1].split('_')[-1]),detail=json.loads(r[2]) if r[2].startswith('"') else '',amount=0 if r[2].startswith('"') else int(r[2])))
        gates=[]
        for g in calls(args[2],'ss_gate'):
            req={k:int(v) for k,v in re.findall(r'(grade|difficulty|decrypt):\s*(?:UnknownEnum.Value_)?(\d+)',g[2])}
            gates.append(dict(ep=int(g[0]),song=int(g[1]),cost=-1 if g[3]=='infinity' else int(g[3]),grade=req.get('grade',-1),difficulty=req.get('difficulty',-1),decrypt=req.get('decrypt',7)))
        # ss_map's fourth argument is unused in the actual constructor. Its cap
        # is the LAST REWARD, even when that argument names an earlier gate.
        story=re.search(r'global.story_progress >= (\d+)',','.join(args[4:]))
        maps.append(dict(id=mid,name=json.loads(args[0]),maxEp=rewards[-1]['ep'],storyThreshold=int(story.group(1)) if story else 0,rewards=rewards,gates=gates))
    text=(folder/(names[1]+'.gml')).read_text(encoding='utf-8-sig');challenges=[]
    for mid,tier,desc,short in re.findall(r'c\[UnknownEnum.Value_(\d+)\]\s*=\s*\{\s*tier:\s*(\d+),\s*description:\s*("(?:[^"\\]|\\.)*"),\s*short_description:\s*("(?:[^"\\]|\\.)*")',text):
        challenges.append(dict(id=int(mid),tier=int(tier),description=json.loads(desc),shortDescription=json.loads(short)))
    assert len(maps)==21 and len(active)==18 and len(challenges)==31
    songs=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))['songs'];ids={s['id'] for s in songs}
    assert all(g['song'] in ids for m in maps for g in m['gates'])
    title_source=(folder/(names[2]+'.gml')).read_text(encoding='utf-8-sig')
    title_names={json.loads(key):json.loads(name) for name,key in re.findall(r'name:\s*("(?:[^"\\]|\\.)*"),\s*internal:\s*("(?:[^"\\]|\\.)*")',title_source)}
    used_titles={r['detail'] for m in maps for r in m['rewards'] if r['type']==3}
    assert used_titles<=title_names.keys(),used_titles-title_names.keys()
    (DEST/'soundscan.json').write_text(json.dumps(dict(order=active,maps=maps,challenges=challenges,titles=[dict(key=k,name=title_names[k]) for k in sorted(used_titles)]),ensure_ascii=False,indent=2),encoding='utf-8')
    ar=Archive(ORIGINAL/'data.win');room=ar.named('ROOM')['scene_soundscan'];table=ar.u32(room+92);layers=[]
    for i in range(ar.u32(table)):
        q=ar.u32(table+4+i*4)
        if not ar.u32(q+40):continue
        effect=ar.string(ar.u32(q+40));params={}
        for j in range(ar.u32(q+44)):
            at=q+48+j*12;key=ar.string(ar.u32(at+4));value=ar.string(ar.u32(at+8));params.setdefault(key,[]).append(float(value) if ar.u32(at)==0 else value)
        layer=dict(effect=effect,visible=bool(ar.u32(q+32)),parameters=params)
        if ar.u32(q+8)==1:layer['backgroundColor']=ar.u32(q+48+ar.u32(q+44)*12+24)
        layers.append(layer)
    stripes=next(l for l in layers if l['effect']=='_filter_stripes')
    assert stripes['backgroundColor']==0x91ffffff
    assert next(l for l in layers if l['effect']=='_filter_boxes')['backgroundColor']==0xffffffff
    assert stripes['parameters']=={'g_StripesWidth':[9.0],'g_StripesDirection':[24.0],'g_StripesOffset':[0.0,0.0],'g_StripesDisplacement':[1.0],'g_StripesSpeed':[2.0],'g_StripesFrequency':[120.0],'g_StripesAmplitude':[225.0],'g_StripesColours':[5.0],'g_StripesSharpness':[2.0],'g_StripesPalette':['sp_soundscanbg']}
    shader=ar.named('SHDR')['_filter_stripes_shader'];glsl=ar.string(ar.u32(shader+12))
    (DEST/'soundscan-backdrop-source.json').write_text(json.dumps(dict(room='scene_soundscan',canvas=[320,180],layers=layers,stripeShaderSha256=hashlib.sha256(glsl.encode()).hexdigest()),indent=2),encoding='utf-8')
    if not skip_art:
        sprites=[n for n in ar.named('SPRT') if n.startswith('sp_soundscan')]+['sp_pyro_difficultysel']
        import_ui(sprites=sprites,font_names=())
        for name in ['sysmusic_cyberpunks_login','arcade_menu_loop','arcade_menu_muffled','arcade_reward_loop','arcade_results_loop']:
            ar.sound(name,DEST/'Audio'/f'{name}.ogg')
    print(f'Imported {len(active)} Soundscan maps, {sum(len(m["rewards"]) for m in maps)} rewards, {sum(len(m["gates"]) for m in maps)} gates and {len(challenges)} challenges.')

if __name__=='__main__':main()
