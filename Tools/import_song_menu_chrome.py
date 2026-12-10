#!/usr/bin/env python3
"""Import the active song menu's layered backdrop, ORIGINAL badge and selector."""
import hashlib,json,struct,uuid
from import_original import PROJECT,DEST
from import_gameplay_ui import main as import_art
from inspect_gml import CodeArchive

SPRITES=['sp_v3bg_mainmenu','sp_v4bg_pattern','sp_raingrad','_filter_heathaze_noise_sprite','sp_originalgimmick','sp_plus']

def initialization_calls(c,name,stop_after=None):
    """Follow the constructor's unconditional jumps over nested method bodies.

    Keep literal call arguments so evidence includes actual startup requests,
    rather than treating room dimensions as the application's render surface.
    This deliberately supports only the instructions used by these constructors.
    """
    rows={r['offset']:r for r in c.instructions(name,True)};offset=0;stack=[];calls=[]
    offsets=sorted(rows);following=dict(zip(offsets,offsets[1:]))
    while offset in rows:
        r=rows[offset];op=r['op'];value=r['value']
        if op=='jump':offset=int(value[1:],16);continue
        if op in ('push','pushi','pushglobal','pushbuiltin','pushlocal'):stack.append(value)
        elif op=='pop' or op=='drop':stack.pop()
        elif op=='call':
            function,argc=value.split(' argc=');argc=int(argc)
            args=[stack.pop() for _ in range(argc)]
            calls.append({'function':function,'arguments':args});stack.append(function+'()')
            if function==stop_after:break
        elif op not in ('conv',):raise ValueError(('Unsupported startup instruction',name,r))
        offset=following.get(offset,-1)
    return calls

def evidence():
    c=CodeArchive();a=c.a;p=a.named('ROOM')['scene_songselect_old']
    layers=[];table=a.u32(p+92);sprites=a.pointers('SPRT')
    for i in range(a.u32(table)):
        q=a.u32(table+4+i*4)
        if a.u32(q+8)!=1:continue
        item={'name':a.string(a.u32(q)),'depth':struct.unpack_from('<i',a.data,q+12)[0],
            'visible':bool(a.u32(q+32)),
            'offset':[struct.unpack_from('<f',a.data,q+o)[0] for o in (16,20)]}
        if a.u32(q+40):
            item['effect']=a.string(a.u32(q+40));item['parameters']=[]
            for j in range(a.u32(q+44)):
                at=q+48+j*12;value=a.string(a.u32(at+8))
                item['parameters'].append({'name':a.string(a.u32(at+4)),
                    'value':float(value) if a.u32(at)==0 else value})
        # The effect parameter list precedes the ordinary layer payload. A
        # background with an effect still draws its sprite before LayerEnd.
        bg=q+48+a.u32(q+44)*12
        item.update(sprite=a.string(a.u32(sprites[a.u32(bg+8)])),
            backgroundVisible=bool(a.u32(bg)),foreground=bool(a.u32(bg+4)),
            speed=[struct.unpack_from('<f',a.data,q+o)[0] for o in (24,28)],
            tile=[bool(a.u32(bg+12)),bool(a.u32(bg+16))],stretch=bool(a.u32(bg+20)),
            color=a.u32(bg+24))
        layers.append(item)
    functions=[]
    names=['gml_Object_o_songselect_Draw_0','gml_Object_o_songselect_main_Draw_0',
        'gml_Object_o_songselect_main_Create_0','gml_GlobalScript_vsd_enums',
        'gml_Object_obj_resolution_handler_Create_0','gml_Object_obj_resolution_handler_Draw_76',
        'gml_Object_obj_pre_init_Create_0']
    for name in names:
        base,length,off=c.codes[name]
        functions.append({'name':name,'sha256':hashlib.sha256(a.data[base:base+length]).hexdigest()})
    effect_definition=next(json.loads(s) for s in c.strings if s.startswith('{"name":"_filter_heathaze"'))
    gen,_=a.chunks['GEN8'];room_order=a.pointers('ROOM');startup=room_order[a.u32(gen+140)]
    resolution_calls=initialization_calls(c,'gml_Object_obj_resolution_handler_Create_0')
    preinit_calls=initialization_calls(c,'gml_Object_obj_pre_init_Create_0','gpu_set_tex_filter')
    return {'room':'scene_songselect_old','canvas':[a.u32(p+8),a.u32(p+12)],'fps':60,
        'initialization':{'startupRoom':a.string(a.u32(startup)),
            'defaultWindow':[a.u32(gen+68),a.u32(gen+72)],
            'resolutionConstructorCalls':resolution_calls,
            'textureFiltering':next(v['arguments'][0] for v in preinit_calls if v['function']=='gpu_set_tex_filter')!=0},
        'layers':layers,'effectDefinition':effect_definition,
        'originalBadge':{'sprite':'sp_originalgimmick','frame':0,'position':[2,2],'field':'is_original','vsdField':8},
        'difficulty':{'font':'fnt_difficulty','surface':[12,12],'surfacePosition':[151,16],
            'spacing':14,'textCenter':[6,0],'plus':[9,1],
            'selection':[150,17,13,12],'selectedNumberAlpha':.6,
            'selectionDrawRectangle':[150,17,162,28],
            'selectionOutline':[149,16,15,14],
            'selectionFillRaster':[150,17,13,12],
            'outlineScope':'External native one-pixel rim restored; mixed-resolution canvas keeps HD GUI artwork; screenshot establishes dimensions only',
            'colors':[[2227968,9240320],[16746496,16776960],[255,27391],[16711858,14614775],[12459263,289023]]},
        'functions':functions},c

def main():
    import_art(sprites=SPRITES,font_names=('fnt_difficulty',))
    data,c=evidence();folder=PROJECT/'Docs/Research'
    (folder/'song_menu_chrome.json').write_text(json.dumps(data,indent=2)+'\n')
    for name in ['gml_Object_o_songselect_main_Draw_0','gml_GlobalScript_vsd_enums',
        'gml_Object_obj_resolution_handler_Create_0','gml_Object_obj_resolution_handler_Draw_76',
        'gml_Object_obj_pre_init_Create_0']:
        (folder/('menu_chrome_'+name+'.asm')).write_text(c.dump(name,True,True))
    p=c.a.named('SHDR')['_filter_heathaze_shader']
    (folder/'menu_heathaze_fragment.glsl').write_text(c.a.string(c.a.u32(p+12)))
    for p in (PROJECT/'Assets').rglob('*'):
        if p.is_file() and p.suffix!='.meta' and not p.with_name(p.name+'.meta').exists():
            p.with_name(p.name+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'visionstarchasers/'+str(p.relative_to(PROJECT))).hex+'\n')
    print('Imported source song menu background, badge, plus sprite and difficulty font.')

if __name__=='__main__':main()
