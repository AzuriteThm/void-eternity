#!/usr/bin/env python3
"""Record the supplied normal stage's layer/effect data and original GLSL.

ROOM field-layout reference only (no implementation copied):
https://github.com/UnderminersTeam/UndertaleModTool/blob/master/UndertaleModLib/Models/UndertaleRoom.cs
"""
import json
import struct
from import_original import PROJECT
from inspect_gml import CodeArchive

def evidence():
    code=CodeArchive();a=code.a;room=a.named('ROOM')['scene_gameplay']
    assert (a.u32(room+8),a.u32(room+12))==(320,180)
    objects=[a.string(a.u32(p)) if p and a.u32(p) else '' for p in a.pointers('OBJT')]
    sprites=[a.string(a.u32(p)) if p and a.u32(p) else '' for p in a.pointers('SPRT')]
    instances={}
    at=a.u32(room+48)
    for i in range(a.u32(at)):
        p=a.u32(at+4+i*4)
        instances[a.u32(p+12)]={'object':objects[a.u32(p+8)],'x':struct.unpack_from('<i',a.data,p)[0],
            'y':struct.unpack_from('<i',a.data,p+4)[0],'preCreateCode':struct.unpack_from('<i',a.data,p+44)[0]}
    layers=[];at=a.u32(room+92)
    for i in range(a.u32(at)):
        p=a.u32(at+4+i*4);kind=a.u32(p+8)
        item={'name':a.string(a.u32(p)),'type':kind,'depth':struct.unpack_from('<i',a.data,p+12)[0],'visible':bool(a.u32(p+32))}
        if kind==2:item['instances']=[instances[a.u32(p+52+j*4)] for j in range(a.u32(p+48))]
        if kind==6:
            item['effect']=a.string(a.u32(p+40));item['properties']={}
            for j in range(a.u32(p+44)):
                q=p+48+j*12;name=a.string(a.u32(q+4));value=a.string(a.u32(q+8))
                item['properties'][name]=float(value) if a.u32(q)==0 else value
        if kind==1:
            sprite=a.u32(p+56);item['sprite']=sprites[sprite] if sprite<len(sprites) else None
            item['colorAbgr']=a.u32(p+72)
        layers.append(item)
    blur=code.dump('gml_Object_obj_optimized_glow_256_Draw_0')
    radii=[];rows=list(code.instructions('gml_Object_obj_optimized_glow_256_Draw_0'))
    for i,row in enumerate(rows):
        if row['op']=='call' and row['value']=='shader_set_uniform_f argc=2' and str(rows[i-1]['value']).endswith('.u_GlowRadius'):
            radii.append(next(r['value'] for r in reversed(rows[:i-1]) if r['op'] in ('push','pushi')))
    assert len(radii)==5
    return {'room':'scene_gameplay','width':320,'height':180,'layers':layers,'glowRadii':radii,
        'glowIntensity':.5,'jacketRect':[-50,-50,420,268],'blend':['destination_color','one'],
        'contrast':next(l['properties'] for l in layers if l.get('effect')=='_filter_contrast')},a

if __name__=='__main__':
    data,archive=evidence();folder=PROJECT/'Docs/Research'
    (folder/'native_background.json').write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
    for name in ['shader_optimized_glow','_filter_contrast_shader']:
        p=archive.named('SHDR')[name];source=archive.string(archive.u32(p+12))
        (folder/(name+'_fragment.glsl')).write_text(source)
    print('Recorded original normal-stage layers, contrast, jacket blend and five glow radii.')
