#!/usr/bin/env python3
"""Import current freeplay assets and preview recordings from the supplied archive."""
import hashlib,json,struct,uuid
from import_original import Archive,ORIGINAL,DEST,PROJECT,extract_art
from inspect_gml import CodeArchive

SPRITES=['sp_songselect_track','sp_songobject_lamp','sp_sqdiffs2_opn','sp_sqdiffs2_mid',
    'sp_sqdiffs2_fin','sp_sqdiffs2_enc','sp_sqdiffs2_bst','sp_songconfirm_arrows',
    'sp_songselect_newconfirm_difficulties','sp_songselect_newconfirm_crystal','sp_techstats2025',
    'sp_heightpreview','sp_small_boi']
SOUNDS=['sfx_songsel_cursor','sfx_songsel_diff','sfx_songsel_select']

def duration(data):
    at=0;last=0;rate=None
    while at<len(data):
        if data[at:at+4]!=b'OggS':raise ValueError('Invalid Ogg page')
        granule=struct.unpack_from('<Q',data,at+6)[0]
        count=data[at+26];body=at+27+count;length=sum(data[at+27:body])
        packet=data[body:body+length]
        if packet.startswith(b'\x01vorbis'):rate=struct.unpack_from('<I',packet,12)[0]
        if granule!=0xffffffffffffffff:last=max(last,granule)
        at=body+length
    if not rate or not last:raise ValueError('Missing Vorbis duration')
    return last/rate

def evidence():
    c=CodeArchive();a=c.a
    names=['gml_Object_o_songselect_main_Create_0','gml_Object_o_songselect_Draw_0',
        'gml_Object_o_songselect_Draw_64','gml_Object_o_songselect_Draw_73',
        'gml_Object_o_songobject_Create_0','gml_Object_o_songobject_Step_0',
        'gml_Object_o_songobject_main_Other_25','gml_Object_o_songselect_newconfirm_Draw_0',
        'gml_Script_set_default_fonts','gml_Script____struct___1442@define_options@define_options',
        'gml_Script_get_score_grade','gml_Script_draw_text_grade_colour']
    funcs=[]
    for name in names:
        base,length,off=c.codes[name]
        funcs.append({'name':name,'sha256':hashlib.sha256(a.data[base:base+length]).hexdigest()})
    return {'activeRoom':'scene_songselect_old','canvas':[320,180],
        'route':'o_newmenu_main RHYTHM PLAY callback -> scene_songselect_old -> o_songselect_main',
        'defaultFont':'fnt_monacovs','legacyFontDefault':0,'topTitleFont':'fnt_phosphor',
        'grade':{'position':[188,2],'thresholds':[600000,800000,850000,900000,950000,980000,990000,1000000,1004000,1008000,1009000,1010000],
            'labels':['VS','V+','V','SS+','SS','S+','S','AA','A','B','C','D','E',''],
            'vsGradient':[12255487,16769024],'recordUsesGroupingSeparators':False},
        'card':{'x':4,'selectedY':90,'spacing':26,'size':[199,23],'lerpAt60Hz':.3,
            'level':[2,2],'title':[99,14],'titleWidth':153,'jacketSlice':[22,2,155,18.6],
            'jacketUvY':.44,'jacketUvHeight':.12,'jacketAlpha':.3,'lamp':[178,12]},
        'info':{'x':208,'cover':[214,19,100,100],'stats':[209,120,111,46],
            'rows':['RECORD','BPM','LENGTH','NOTES'],'rowY':[3,13,23,33]},
        'confirm':{'panelClosedX':-110,'panelOpenX':4,'panelY':60,'panelHeight':104,
            'panelWidth':106,'panelMoveFrames':60,'panelDelayFrames':15,'ease':'InOutQuad',
            'selectedCardY':36,'cardMoveFrames':30,'rowSpacing':22,'valueY':12,
            'scope':'supported options only; standalone/special confirmation variants pending'},
        'functions':funcs}

def main():
    a=Archive(ORIGINAL/'data.win');extract_art(a,SPRITES)
    sources=json.loads((DEST/'media-sources.json').read_text(encoding='utf-8'))['media']
    entries=[]
    for source in sorted(sources,key=lambda s:s['key']):
        key=source['key'];name=source['sourcePreview'];file='Audio/preview_'+key+'.ogg'
        digest=a.sound(name,DEST/file)
        entries.append({'key':key,'file':file,'sha256':digest,
            'sourceSound':name,'sourceMusic':source['sourceSound'],
            'previewLength':duration((DEST/file).read_bytes()),
            'songLength':duration((DEST/'Audio'/f'{key}.ogg').read_bytes())})
    for name in SOUNDS:a.sound(name,DEST/'Audio'/f'{name}.ogg')
    (DEST/'menu.json').write_text(json.dumps({'previews':entries},indent=2)+'\n')
    records=[]
    for name,p in a.named('SPRT').items():
        if (DEST/'Art'/f'{name}_0.png').is_file():
            records.append(dict(zip(['name','width','height','originX','originY','frames'],
                [name]+[a.u32(p+i) for i in [4,8,48,52,84]])))
    (DEST/'Art/sprites.json').write_text(json.dumps({'sprites':records},indent=2))
    (PROJECT/'Docs/Research/song_menu.json').write_text(json.dumps(evidence(),indent=2)+'\n')
    for p in (PROJECT/'Assets').rglob('*'):
        if p.is_file() and p.suffix!='.meta' and not p.with_name(p.name+'.meta').exists():
            p.with_name(p.name+'.meta').write_text('fileFormatVersion: 2\nguid: '+uuid.uuid5(uuid.NAMESPACE_URL,'visionstarchasers/'+str(p.relative_to(PROJECT))).hex+'\n')
    print(f'Imported {len(entries)} original previews, {len(SOUNDS)} menu sounds and {len(SPRITES)} menu sprite sets.')

if __name__=='__main__':main()
