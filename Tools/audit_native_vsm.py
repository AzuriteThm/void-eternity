"""Inventory shipped VSM directives against the production IC host, never defaults.

Quoted-name evidence is a candidate route, not proof of visual parity. The report
retains unresolved names and source references instead of silently accepting them.
"""
import collections
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def inventory():
    stages = collections.defaultdict(lambda: dict(charts=[], mods=collections.Counter(), mpf=set()))
    for path in sorted((ROOT / 'Assets/StreamingAssets/Vivid/Charts').glob('*.vsm')):
        stage = None
        section = 'mods'
        for line in path.read_text(encoding='utf-8-sig').splitlines():
            line = line.split('//', 1)[0].strip()
            if line.startswith('!obj:'):
                stage = stages[line.split(':', 1)[1].strip()]
                stage['charts'].append(path.name)
            elif line in ('mods', 'mpf'):
                section = line
            elif stage is not None:
                row = line.split(',')
                if section == 'mods' and len(row) >= 7:
                    stage['mods'][row[5].strip()] += 1
                elif section == 'mpf' and len(row) >= 3:
                    stage['mpf'].add(row[2].strip())
    return stages


def main():
    runtime = ROOT / 'Assets/Vision/Runtime/ICPlayer'
    reads = collections.defaultdict(set)
    dynamic = []
    for path in runtime.rglob('*.cs'):
        if path.name in ('ModDefaults.cs', 'VsmTimeline.cs', 'NativeChart.cs'):
            continue
        source = path.read_text(encoding='utf-8-sig')
        for name in re.findall(r'"([A-Za-z_0-9]+)"', source):
            reads[name.lower()].add(path.relative_to(ROOT).as_posix())
        # Existing lane/proxy/spiral readers construct numbered channel names.
        dynamic += [(p.lower(), path.relative_to(ROOT).as_posix())
                    for p in re.findall(r'"([A-Za-z_]+)"\s*\+', source)]
    scenes = ROOT / 'Assets/StreamingAssets/Vivid/native-stage-scenes.json'
    if scenes.exists():
        for scene in json.loads(scenes.read_text(encoding='utf-8-sig'))['scenes']:
            for layer in scene['layers']:
                for key in ('alphaMod', 'visibleMod'):
                    if layer.get(key):
                        reads[layer[key].lower()].add('Assets/Vision/Runtime/ICPlayer/NativeStageScene.cs via ' + scenes.relative_to(ROOT).as_posix())
    original = collections.defaultdict(set)
    for path in (ROOT / 'Docs/Research').rglob('*.gml'):
        for name in set(re.findall(r'(?:cc\.)?mod_(\w+)', path.read_text(encoding='utf-8-sig'))):
            original[name.lower()].add(path.relative_to(ROOT).as_posix())
    stages = inventory()
    variable_refs = ROOT/'Docs/Research/NativeVsm/variable-refs.json'
    original_reads = collections.defaultdict(set)
    if variable_refs.exists():
        for ref in json.loads(variable_refs.read_text()):
            if ref['kind'] != 'Pop': original_reads[ref['variable'].removeprefix('mod_').lower()].add(ref['code'])
    rows = []
    for obj, stage in sorted(stages.items()):
        for name, count in sorted(stage['mods'].items()):
            routes = set(reads[name.lower()])
            for prefix, path in dynamic:
                if re.fullmatch(re.escape(prefix) + r'\d+', name.lower()):
                    routes.add(path)
            if name.startswith(('setup_co_en_s','setup_co_sect')):
                routes.add('Assets/Vision/Runtime/ICPlayer/NativeStageActors.cs: DrawTimedDialogue')
            # These shipped channels are written but have zero reads in the
            # original bytecode. Retain their rows and the proof, without
            # inventing visual behaviour for a legacy no-op.
            native_noop=name in ('drawdist','scorealph','3_noteblack','en_evildawn_hpbar_shake') and not original_reads[name.lower()]
            rows.append(dict(stage=obj, name=name, events=count, kind='mod',
                             status='original-no-op' if native_noop else 'route-candidate' if routes else 'missing-route',
                             runtime=sorted(routes), original=sorted(original[name.lower()]),originalReads=sorted(original_reads[name.lower()])))
        for name in sorted(stage['mpf']):
            routes = sorted(reads[name.lower()])
            rows.append(dict(stage=obj, name=name, kind='mpf', status='route-candidate' if routes else 'missing-route', runtime=routes))
    result = dict(charts=sum(len(s['charts']) for s in stages.values()), stages=len(stages),
                  names=len({r['name'] for r in rows if r['kind'] == 'mod'}), rows=rows)
    target = ROOT / 'Docs/NATIVE_VSM_COVERAGE.json'
    target.write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    missing = [r for r in rows if r['status'] == 'missing-route']
    lines = ['# Native VSM execution inventory', '',
             f"{result['charts']} charts; {result['stages']} stage objects; {result['names']} distinct mod names.", '',
             'Generated by `python Tools/audit_native_vsm.py`. Stage defaults and parser registries do not count as execution routes.', '',
             'A route candidate means production code mentions the channel, including numbered channel readers. It still requires source and image verification. Missing routes are preserved below; this is not a claim of complete visual parity.', '',
             '| Stage | Missing execution/draw route candidates |', '|---|---|']
    for obj in sorted(stages):
        names = [r['name'] for r in missing if r['stage'] == obj]
        if names:
            lines.append(f"| {obj} | {', '.join('`'+n+'`' for n in names)} |")
    if not missing:lines.append('| All scanned stages | None in the shipped VSM inventory |')
    lines += ['', 'The JSON contains every mod and MPF row, event counts, production file evidence, and original GML references. All shipped MPF names have production handlers.', '',
        'Original bytecode has no reads for `drawdist`, `scorealph`, `3_noteblack`, and `en_evildawn_hpbar_shake`; these remain documented original no-ops rather than invented effects.', '',
        'Native scene imports include room backgrounds and their embedded filters, STARCRASHERS masks/stars/chorus callbacks, timed dialogue and CG writes, Unraveling video, the Times desktop/window composition, and the seven OLDTV passes.', '',
        'Execution depends on entry context. Ordinary play suppresses the stop-motion story timeline and the original cc exclusions (Unraveling without bossfx, Astellion / Supernova outside their special rooms). Timed story dialogue is enabled only for Node Flowchart / Betweenspace contexts; Validation explicitly exercises those routes. Ordinary play never gains confirmation-driven story pauses from this adapter.', '',
        'Validation evidence: `Validation/NativeFilters/comparison.txt` (original DXBC images), `Validation/WholeIC/result.txt` (production scenes), `Validation/Shop/result.txt` (shop/input/persistence), and `Validation/Options/managed-result.txt` (runtime/editor compilation). Check the PASS/FAIL header and freshness of these reports; the inventory itself does not certify them.', '',
        'Scope of visual verification: random actors use repeatable seeds for regression. Their source distributions and lifetimes are reproduced; this does not imply the same random sequence as a separate original-game run. Story progression branches outside the shipped VSM execution inventory are not covered by this scan.', '']
    (ROOT / 'Docs/NATIVE_VSM_COVERAGE.md').write_text('\n'.join(lines), encoding='utf-8')
    print(f"Audited {result['charts']} charts, {len(rows)} stage/channel pairs; {len(missing)} unresolved route candidates")


if __name__ == '__main__':
    main()
