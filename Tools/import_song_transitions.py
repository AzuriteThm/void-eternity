#!/usr/bin/env python3
"""Record source bytecode and manually traced ordinary song transition parameters."""
import hashlib
import json
from inspect_gml import CodeArchive
from import_original import PROJECT

def evidence():
    c=CodeArchive();a=c.a
    names=['gml_Object_o_transitionsong_Create_0','gml_Object_o_transitionsong_Alarm_0',
        'gml_Object_o_transitionsong_PreCreate_0','gml_Object_o_transitionletter_Draw_64',
        'gml_Object_o_transition_diamond_Draw_64','gml_Object_o_transition_diamond_Step_0',
        'gml_Object_cc_Create_0','gml_Object_cc_Step_1']
    functions=[]
    for name in names:
        base,length,offset=c.codes[name]
        functions.append({'name':name,'base':base,'bytes':length,
                          'sha256':hashlib.sha256(a.data[base:base+length]).hexdigest()})
    return {'scope':'Ordinary song entry and result handoff; special reveals/course/story excluded',
        'canvas':[320,180],'functions':functions,
        'entry':{'backgroundScaleSeconds':.75,'alarmFrames':1,'cardSeconds':4,'backgroundExitSeconds':2,
            'drapeFrames':8,'drapeXY':[7,180],'drapeSpacing':18,'drapeTravel':[180,-180],
            'drapeStaggerSeconds':1/12,'drapeEnterSeconds':2/3,'drapeExitSeconds':1,
            'jacketStart':[108,360],'jacketVerticalEnd':[108,15],'jacketEnd':[38,15],
            'jacketEntrySeconds':1,'jacketLeftSeconds':.5,'jacketExitSeconds':1,
            'letterEnterSeconds':1/6,'letterExitSeconds':.25,'letterStaggerSeconds':.02,
            'letterEnterY':-20,'letterExitY':50,
            'rows':[['title',39,136,0],['artist',39,152,0],['difficulty',281,136,.2],
                ['level',281,151,.2],['noteDesignerLabel',151,38,1.5],['jacketDesignerLabel',151,72,1.7],
                ['noteDesigner',151,50,1.8],['jacketDesigner',151,85,2]],
            'leadIn':'1.5 - min(firstNoteSeconds - 1.5, 0)'},
        'finish':{'endAt':'max(audioLength, lastNote + 0.15 + 1) + abs(offsetSeconds)',
            'growSeconds':1,'scaleFrom':[1,1],'scaleTo':[320,180],'angleFrom':-45,'angleTo':315,
            'drawAngleOffset':45,'switchSeconds':1,'alphaReductionPer60HzFrame':.05,
            'note':'Draw uses alpha, not the image_alpha property tweened by cc.'}}

if __name__=='__main__':
    p=PROJECT/'Docs/Research/song_transitions.json'
    p.write_text(json.dumps(evidence(),ensure_ascii=False,indent=2)+'\n')
    print('Recorded original song transition parameters and bytecode hashes.')
