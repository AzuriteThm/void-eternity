"""Read native stage defaults and Draw-GUI placement without executing GML."""
import json,re
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]

def main():
    base_source=(ROOT/'Docs/Research/Phase02J/gml_Object_cc_Create_0.gml').read_text(encoding='utf-8-sig')
    base={k:(1 if v=='true' else 0 if v=='false' else 1e18 if v=='infinity' else float(v)) for k,v in re.findall(r'^mod_(\w+)\s*=\s*(-?\d+(?:\.\d+)?|true|false|infinity)\s*;',base_source,re.M)}
    objects=[]
    for path in sorted((ROOT/'Docs/Research/Phase02J/StageObjects').glob('gml_Object_*_Create_0.gml')):
        source=path.read_text(encoding='utf-8-sig');name=path.stem[len('gml_Object_'):-len('_Create_0')]
        draw_path=ROOT/'Docs/Research/FilterAudit'/('gml_Object_'+name+'_Draw_74.gml')
        draw_source=draw_path.read_text(encoding='utf-8-sig') if draw_path.exists() else ''
        cover_ui=bool(re.search(r'cc\.mod_uialpha\s*=\s*1\s*-\s*cc\.mod_cover1\s*;',source+'\n'+draw_source))
        flags={}
        for obj,field in [('o_combodisplay','comboInGui'),('o_judgement_ingame','judgementInGui'),('o_earlylate_display','earlyLateInGui')]:
            values=re.findall(re.escape(obj)+r'\.drawInGui\s*=\s*([^;]+);',source)
            flags[field]=not values or values[-1].strip()=='true'
        defaults={}
        for key,value in re.findall(r'cc\.mod_(\w+)\s*=\s*(-?\d+(?:\.\d+)?|true|false)\s*;',source):
            defaults[key]=1 if value=='true' else 0 if value=='false' else float(value)
        objects.append(dict(name=name,**flags,fadeInTrack=bool(re.search(r'global\.fade_in_track\s*=\s*true\s*;',source)),uiAlphaFromCover1=cover_ui,initialMods=[dict(name=k,value=v) for k,v in defaults.items()]))
    destination=ROOT/'Assets/StreamingAssets/Vivid/ic-stage-profiles.json'
    if len(objects)!=26:raise ValueError('Expected the 26 native stage Create sources under Docs/Research/Phase02J/StageObjects')
    destination.write_text(json.dumps(dict(objects=objects,initialMods=[dict(name=k,value=v) for k,v in base.items()]),ensure_ascii=False,indent=2),encoding='utf-8')
    print('Imported',len(objects),'native stage profiles and',sum(len(o['initialMods']) for o in objects),'initial mod values')

if __name__=='__main__':main()
