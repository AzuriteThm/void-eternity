#!/usr/bin/env python3
"""Record the supplied original's ordinary FC/AC completion effect evidence."""
import hashlib
import json
from inspect_gml import CodeArchive
from import_original import PROJECT

def evidence():
    c=CodeArchive();a=c.a
    names=['gml_Object_cc_Step_1','gml_GlobalScript_CreateFCIndicator',
        'gml_Object_o_fcac_2025_Create_0','gml_Object_o_fcac_2025_Step_0',
        'gml_Object_o_rect_fcac_Draw_0','gml_Object_o_pt_diamonddust_ac_Create_0',
        'gml_Object_o_pt_diamonddust_ac_Step_0','gml_Object_o_pt_diamonddust_fc_Create_0',
        'gml_Script_spawn_particles_area','gml_Script_flash_screen',
        'gml_Script_anon@5797@gml_Object_cc_Create_0','gml_GlobalScript_define_options',
        'gml_Script_anon@4300@TGMX_Begin@TGMX_System']
    functions=[]
    for name in names:
        base,length,offset=c.codes[name]
        functions.append({'name':name,'base':base,'offset':offset,'containerBytes':length,
            'sha256':hashlib.sha256(a.data[base:base+length]).hexdigest()})
    return {'functions':functions,'canvas':[320,180],
        'trigger':{'sourceRange':['cc.EndStep:0x0ba0','cc.EndStep:0x0c84'],
            'once':True,'condition':'sum(judgement counts) >= notecount; no miss',
            'ac':'great == 0 and good == 0','fc':'at least one great/good; no miss',
            'suppressedBy':'global.skip_fc_indicator; separate from small HUD badge preference'},
        'badge':{'center':[160,90],'sprites':['sp_fullcombo','sp_allcrit'],
            'alpha':[0,1,.25,'Linear'],'scaleX':[2,1,.5,'InExpo'],'scaleY':[0,1,.5,'InExpo']},
        'stripes':{'countFc':8,'countAc':16,'delay':'i / count','durationSeconds':1,'ease':'OutExpo',
            'height':'60 - i * i / 2','hueFc':'lerp(128, 212, i / 8)','hueAc':'lerp(0, 240, i / 16)',
            'saturation':215,'value':255,'xBounds':[-1,321],'yBounds':[-1,181],
            'note':'Negative heights draw outside the camera; stripes remain until room exit'},
        'burst':{'delaySeconds':.5,'count':'int(100 / op_bgparticles + 1); zero when preference is off',
            'origin':[160,90],'velocityRange':[-1.5,1.5],'velocityTimeMultiplier':60,
            'alphaPerSecond':-.5,'hueFc':'random_range(175, 281) * 0.7',
            'hueAc':'random_range(0, 360) * 0.71','sprite':'pt_diamonddust',
            'frame':'irandom(image_number), inclusive endpoint wraps to frame 0',
            'worldDepth':-9999,'bandsDepth':'-10000 - i'},
        'layers':'world HUD < diamonds < bands/badge < Draw GUI combo/judgement/early-late < flash',
        'flash':{'delaySeconds':.5,'alphaFrom':.5,'alphaTo':0,'ease':'OutQuint','durationFrames':750,
            'originalDefaultFpsIndex':4,'referenceFps':120,'portDurationSeconds':6.25,
            'sourceTimeMode':'TGMX EasyUseDelta defaults false; old flash counts frames',
            'layer':'Draw GUI, above ordinary world drawing'}}

if __name__=='__main__':
    p=PROJECT/'Docs/Research/clear_effect.json'
    p.write_text(json.dumps(evidence(),ensure_ascii=False,indent=2)+'\n')
    print('Recorded original FC/AC trigger, badge, bands, particle and flash evidence.')
