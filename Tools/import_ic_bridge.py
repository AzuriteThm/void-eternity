#!/usr/bin/env python3
"""Map original VSB modifier IDs to the named IC timeline; never invent unknown IDs."""
import json,re,math
from pathlib import Path
from import_original import PROJECT,DEST,ORIGINAL,Archive

def main():
    research=PROJECT/'Docs/Research/Phase02J'
    setup=(research/'gml_GlobalScript_mod_setup.gml').read_text(encoding='utf-8-sig')
    globals=re.findall(r'addGlobalMod\("([^"]+)"',setup)
    eases={int(value):name for name,value in re.findall(r'(\w+): (\d+)',setup.split('global.easeBytes =',1)[1].split('};',1)[0])}
    a=Archive(ORIGINAL/'data.win');objects=a.named('OBJT');pointers=a.pointers('OBJT');memo={}
    def extras(name):
        if name in memo:return memo[name]
        path=research/'StageObjects'/('gml_Object_'+name+'_Create_0.gml')
        text=path.read_text(encoding='utf-8-sig') if path.exists() else ''
        # Native IDs depend on registration ORDER, including generated names.
        # Expand only this literal registration-loop form; never execute GML.
        loop=re.compile(r'for \(var (\w+) = (\d+); \1 (<=|<) (\d+); \1\+\+\)\s*\{\s*((?:addExtraMod\(@@string@@\("[^"\n]+", \1\)\);\s*)+)\}')
        def expand(match):
            variable,start,comparison,stop,body=match.groups();end=int(stop)+(comparison=='<=')
            lines=[]
            for value in range(int(start),end):
                for template in re.findall(r'addExtraMod\(@@string@@\("([^"]+)", '+re.escape(variable)+r'\)\);',body):
                    lines.append('addExtraMod('+json.dumps(template.format(value))+');')
            return '\n'.join(lines)
        text=loop.sub(expand,text)
        if 'addExtraMod(@@string@@' in text:raise ValueError('Unresolved generated modifier IDs in '+name)
        parent=a.u32(objects[name]+28);prefix=[]
        if parent<len(pointers) and ('event_inherited()' in text or not text):
            parent_name=a.string(a.u32(pointers[parent]));prefix=extras(parent_name)
        result=prefix+re.findall(r'addExtraMod\("([^"]+)"',text);memo[name]=result;return result
    catalog=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'));report=[]
    for song in catalog['songs']:
        for info in song['charts']:
            chart=json.loads((DEST/info['file']).read_text(encoding='utf-8'));stage=chart.get('stageModifiers',{})
            source_object=stage.get('object','obj_base_gimmick');specific=extras(source_object)
            lines=['!obj:'+source_object,'!proxies:'+str(stage.get('proxies',0))];unknown=[];symbolic=[]
            def number(n):return '_' if n==573613 else format(n,'.17g')
            for order,event in enumerate(stage.get('events',[])):
                idx=event['modifierId'];name=globals[idx] if idx<len(globals) else specific[(idx&127)-1] if idx>=129 and (idx&127)-1<len(specific) else None
                if name is None:unknown.append({'order':order,'id':idx});continue
                values=[event[k] for k in ['beat','duration','from','to']]
                if any(not isinstance(v,(int,float)) or not math.isfinite(v) for v in values):symbolic.append(order);continue
                if event['ease'] not in eases:unknown.append({'order':order,'ease':event['ease']});continue
                lines.append(','.join([number(event['beat']),number(event['duration']),eases[event['ease']],number(event['from']),number(event['to']),name,str(event['priority'])]))
            if stage.get('perFrame'):
                lines.append('mpf')
                lines.extend(','.join([number(e['start']),number(e['end']),e['function']]) for e in stage['perFrame'])
            path=Path(info['file']).with_suffix('.ic.vsm');(DEST/path).write_text('\n'.join(lines)+'\n',encoding='utf-8');info['icTimelineFile']=path.as_posix()
            tempo=Path(info['file']).with_suffix('.ic.vsc')
            # Native gimmick objects can replace cc.bpmlist independently of the
            # scoring chart's tempo markers (stop-motion is 288, notes are 144).
            tempos=chart['tempos'];object_source=research/'StageObjects'/('gml_Object_'+source_object+'_Create_0.gml')
            if object_source.exists():
                overrides=re.findall(r'cc\.bpmlist\s*=\s*NewBPMListFromOld\(\[(.*?)\]\)',object_source.read_text(encoding='utf-8-sig'),re.S)
                if overrides:
                    rows=re.findall(r'\{\s*s:\s*(-?[\d.]+),\s*b:\s*([\d.]+)\s*\}',overrides[-1])
                    if not rows:raise ValueError('Unsupported native stage BPM override: '+source_object)
                    tempos=[dict(time=float(s),bpm=float(b)) for s,b in rows]
            (DEST/tempo).write_text('\n'.join(format(t['time']*1000,'.17g')+',3,0,b:'+format(t['bpm'],'.17g') for t in tempos)+'\n',encoding='utf-8')
            info['icTempoFile']=tempo.as_posix()
            report.append({'song':song['key'],'difficulty':info['sourceDifficulty'],'object':source_object,'events':len(stage.get('events',[])),
                'mapped':len(lines)-2-(len(stage.get('perFrame',[]))+1 if stage.get('perFrame') else 0),'unmapped':unknown,'nonFinitePreservedInSource':symbolic,'perFrameCount':len(stage.get('perFrame',[]))})
    (DEST/'catalog.json').write_text(json.dumps(catalog,ensure_ascii=False,indent=2),encoding='utf-8')
    (research/'ic-bridge-report.json').write_text(json.dumps({'globalMods':globals,'chartSpecificMods':memo,'charts':report,'scope':'Named timelines feed the IC note, proxy, room-filter, visual-layer and callback adapters. Native stage HUD defaults and counter replacements are imported separately. Native boss/story rooms, videos and stage-specific logic outside the supplied IC implementation remain explicit preview limitations; mapping counts do not establish complete visual parity.'},indent=2),encoding='utf-8')
    print('IC bridge:',len(report),'charts;',sum(r['mapped'] for r in report),'mapped events;',sum(len(r['unmapped']) for r in report),'unmapped records explicitly reported.')
if __name__=='__main__':main()
