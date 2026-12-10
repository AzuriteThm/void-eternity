#!/usr/bin/env python3
"""Exercise original chart timing semantics, including the Crosshatch regression."""
import json,math,struct,tempfile
from pathlib import Path
from import_original import read_chart,ORIGINAL,DEST,PROJECT

checks=0
def check(value,message):
    global checks
    checks+=1
    if not value:raise AssertionError(message)

def record(kind,time,attrs=None):
    data=b'\xa0\xa2'+bytes([kind])+b'\xa3\x00\xa4'+struct.pack('<f',time)
    if attrs is not None:
        data+=b'\xa6'
        for field,value in attrs.items():data+=bytes([0xb6,field])+struct.pack('<f',value)
        data+=b'\xa7'
    return data+b'\xa1'

with tempfile.TemporaryDirectory(prefix='vision-timing-regression-') as folder:
    p=Path(folder)/'chart.vsb'
    def read(records):
        p.write_bytes(b'VSC\x01\x00\xc0'+b''.join(records)+b'\xc1\xff'+bytes(384))
        return read_chart(p,462)
    for extra in [None,{}]:
        chart=read([record(3,0,{1:231}),record(3,3116.88,extra),record(2,4000,{1:5000})])
        check(len(chart['tempos'])==1 and chart['tempos'][0]['bpm']==231,'Empty timing records do not reset the established tempo')
        check(len(chart['timingMarkers'])==1 and chart['timingMarkers'][0]['kind']==3,'Retain non-scoring source timing markers')
        check(chart['notes'][0]['ticks']==3 and abs(chart['notes'][0]['tickInterval']-60/231)<1e-12,'Hold ticks retain the previous real BPM')
        check(chart['scoringNotes']==5,'Empty timing record adds no score units')
    chart=read([record(3,0),record(2,1000,{1:2000})])
    check(chart['tempos']==[] and chart['notes'][0]['ticks']==6,'Empty marker before any BPM change retains the source initial BPM fallback')
    for attrs in [{1:0},{1:-1},{1:math.nan},{1:math.inf},{2:231},{1:231,2:4}]:
        try:read([record(3,0,attrs)])
        except ValueError:check(True,'Malformed or unknown timing attributes still fail closed')
        else:raise AssertionError('Invalid timing attributes accepted')
    try:read([record(3,math.nan)])
    except ValueError:check(True,'Empty timing marker cannot hide a non-finite timestamp')
    else:raise AssertionError('Invalid marker timestamp accepted')

source=ORIGINAL/'Charts/crosshatch/OPENING.vsb';actual=read_chart(source,462)
shipped=json.loads((DEST/'Charts/crosshatch_OPENING.json').read_text(encoding='utf-8'))
check(actual==shipped,'Shipped Crosshatch OPENING exactly matches fresh conversion')
check(len(actual['notes'])==324,'All 324 playable source note objects retained')
check(actual['scoringNotes']==477,'All 477 original scoring units retained')
check(len(actual['timingMarkers'])==51,'All 51 empty timing records retained separately')
check(len(actual['tempos'])==1 and actual['tempos'][0]['bpm']==231,'The real source tempo remains 231 BPM')
for kind,expected in [(0,226),(1,60),(2,38)]:
    check(sum(n['kind']==kind for n in actual['notes'])==expected,'Original note-type totals match')
catalog=json.loads((DEST/'catalog.json').read_text(encoding='utf-8'))['songs']
song=next(s for s in catalog if s['key']=='crosshatch')
check(song['charts'][0]['difficulty']=='OPENING' and song['charts'][0]['level']=='4','Opening 4 is actually selectable in the catalog')
report=json.loads((PROJECT/'Docs/import-report.json').read_text(encoding='utf-8'))
check(not any(e['song']=='crosshatch' for e in report['excluded']),'Crosshatch is no longer excluded')
source=ORIGINAL/'Charts/there/ENCORE.vsb';actual=read_chart(source,254,True)
there=next(s for s in catalog if s['key']=='there');encore=next(c for c in there['charts'] if c['sourceDifficulty']=='ENCORE')
check(encore['level']=='12+' and encore['notes']==1147 and encore['scoringNotes']==1492,'There ENCORE 12+ is imported with its complete note count')
check(json.loads((DEST/encore['file']).read_text(encoding='utf-8'))==actual,'There ENCORE matches a fresh conversion of the original')
check(encore['noteMechanicsOnly'] and not actual['stageModifiers']['applied'],'Stage effects are explicitly pending in the playable preview')
check(actual['stageModifiers']['object']=='obj_base_gimmick' and len(actual['stageModifiers']['events'])==175,'All 175 original There stage events are retained')
check((DEST/encore['originalChartFile']).read_bytes()==source.read_bytes(),'Preserve the exact original There chart')
check((DEST/encore['modifierStatsFile']).read_bytes()==source.with_suffix('.vmv').read_bytes(),'Preserve the exact original There modifier file')
report=json.loads((PROJECT/'Docs/import-report.json').read_text(encoding='utf-8'))
check(not any(e['song']=='there' for e in report['excluded']),'There ENCORE is no longer excluded from the catalog')
try:read_chart(source,254)
except ValueError:check(True,'Ordinary imports still reject stage charts without explicit preview opt-in')
else:raise AssertionError('Stage chart accepted silently')
message=f'PASS: {checks} chart importer timing, Crosshatch and There ENCORE regression assertions.'
print(message)
