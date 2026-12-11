"""Preserve source sprite frames and the active song selector's animation clock."""
import hashlib
import json
import struct
from import_original import Archive, ORIGINAL, DEST, PROJECT, extract_art


def main():
    step=(PROJECT/'Docs/Research/Phase02J/gml_Object_o_songselect_Step_0.gml').read_text(encoding='utf-8-sig')
    draw=(PROJECT/'Docs/Research/Phase02J/gml_Object_o_songselect_Draw_64.gml').read_text(encoding='utf-8-sig')
    assert 'jacket_frame += 0.5;' in step and 'jacket, jacket_frame / 2,' in draw
    archive=Archive(ORIGINAL/'data.win');records=[]
    for name,p in archive.named('SPRT').items():
        frames=archive.u32(p+84)
        if not name.startswith('song_') or frames<2:continue
        if any(not (DEST/'Art'/f'{name}_{i}.png').exists() for i in range(frames)):extract_art(archive,[name])
        records.append(dict(key=name[5:],frames=frames,width=archive.u32(p+4),height=archive.u32(p+8),
                            selectionFps=60*.5/2,sourceSpriteSpeed=struct.unpack_from('<f',archive.data,p+68)[0]))
    assert {p['key']:p['frames'] for p in records}=={'ram':24,'stopmotion':103,'unsigned':2}
    (DEST/'animated-jackets.json').write_text(json.dumps(dict(jackets=records),indent=2),encoding='utf-8')
    print('Imported original animated jacket frames and active selector clock: '+str([(r['key'],r['frames'],r['selectionFps']) for r in records]))


if __name__=='__main__':main()
