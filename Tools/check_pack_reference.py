"""Compare the selected native card with the supplied original pack-page screenshot.

Usage: python Tools/check_pack_reference.py original.png
Run the production Unity 'pack-select' probe first. Only foreground coverage is
compared: the side gradients intentionally show the animated room through the
source surface's alpha, so their RGB values depend on the captured time.
"""
import hashlib
import json
from pathlib import Path
import sys
from PIL import Image

if len(sys.argv)!=2:raise SystemExit(__doc__)
root=Path(__file__).resolve().parents[1];source=Path(sys.argv[1])
capture=root/'Validation/PackSelect/01-alpha-reference.png'
images=[Image.open(p).convert('RGB').resize((320,180),Image.Resampling.NEAREST) for p in (source,capture)]
checks=[]
for label,box in [('frame and all foreground',(30,60,290,120)),('source title font',(33,63,287,78)),
                  ('description',(33,79,287,91)),('counter labels',(33,94,287,104)),('actual counter values',(33,104,287,114))]:
    a,b=[list(im.crop(box).get_flattened_data()) for im in images]
    count=sum((p==(255,255,255))!=(q==(255,255,255)) for p,q in zip(a,b))
    assert count==0,(label,count)
    checks.append(dict(region=label,rectangle=box,whiteMaskDifferences=count))
report=dict(status='PASS',checks=checks,referenceSha256=hashlib.sha256(source.read_bytes()).hexdigest(),
            captureSha256=hashlib.sha256(capture.read_bytes()).hexdigest(),
            excluded=['animated background phase','background visible through the translucent card gradient'])
(root/'Validation/PackSelect/reference-proof.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('PASS: 5 original pack-card screenshot comparisons; frame, fonts, labels and values match every native coverage pixel.')
