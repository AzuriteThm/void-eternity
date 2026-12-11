"""Compare production Unity captures with the five user-supplied original images.

Arguments: Songs.png Outfits.png Daily.png Loading.png Warning.png.
Run the Unity 'shop' and 'boot-menu' probes first. Account values, animation
phase, random particles and HD portraits are deliberately not pixel assertions.
"""
import hashlib
import json
from pathlib import Path
import sys
from PIL import Image

root = Path(__file__).resolve().parents[1]
if len(sys.argv) != 6:
    raise SystemExit(__doc__)
references = [Path(p) for p in sys.argv[1:]]
captures = [root/'Validation/Shop'/f'{11+i}-reference-{name}.png'
            for i, name in enumerate(('songs', 'outfits', 'daily'))]
captures += [root/'Validation/BootMenu/00-loading.png',
             root/'Validation/BootMenu/00-photosensitivity.png']
checks = []


def native(path):
    return Image.open(path).convert('RGB').resize((320, 180), Image.Resampling.NEAREST)


def pixels(im, box):
    return list(im.crop(box).get_flattened_data())


def check(value, description):
    if not value:
        raise AssertionError(description)
    checks.append(description)


for index, (reference, capture) in enumerate(zip(references, captures)):
    a, b = native(reference), native(capture)
    if index < 3:
        box = (161, 28, 320, 44)
        check([p == (255, 255, 255) for p in pixels(a, box)] ==
              [p == (255, 255, 255) for p in pixels(b, box)],
              f'Shop tab {index}: heading glyph coverage and native anchors match')
    if index < 2:
        box = (148, 62, 298, 115)
        check(pixels(a, box) == pixels(b, box),
              f'Shop tab {index}: selected 150x53 card and text match every native pixel')
    if index in (0, 2):
        box = (24, 20, 124, 120) if index == 0 else (189, 52, 289, 152)
        check(pixels(a, box) == pixels(b, box),
              f'Shop tab {index}: reference jacket matches all 100x100 native pixels')
        image = Image.open(capture).convert('RGB');scale = image.width//320
        actual = image.crop(tuple(v*scale for v in box))
        point = b.crop(box).resize(actual.size, Image.Resampling.NEAREST)
        check(list(actual.get_flattened_data()) == list(point.get_flattened_data()),
              f'Shop tab {index}: pixel jacket blocks stay uniform at production output resolution')
    if index == 0:
        aa, bb = pixels(a, (44, 126, 103, 154)), pixels(b, (44, 126, 103, 154))
        errors = [max(abs(c-d) for c, d in zip(p, q)) for p, q in zip(aa, bb)
                  if max(p) == 255 and min(p) == 0]
        check(errors and max(errors) <= 1,
              'Shop level glyphs match reference placement with maximum RGB difference 1/255')
    if index == 2:
        box = (180, 155, 300, 175)
        check([p == (255, 255, 255) for p in pixels(a, box)] ==
              [p == (255, 255, 255) for p in pixels(b, box)],
              'Daily price and 27% discount text match reference glyph coverage')
    if index == 3:
        box = (0, 6, 120, 15)
        check([p == (255, 255, 255) for p in pixels(a, box)] ==
              [p == (255, 255, 255) for p in pixels(b, box)],
              'Loading heading matches reference native glyph coverage')
    if index == 4:
        check([p != (0, 0, 0) for p in a.get_flattened_data()] ==
              [p != (0, 0, 0) for p in b.get_flattened_data()],
              'Photosensitivity warning matches every reference text coverage pixel')

report = dict(status='PASS', checks=checks,
    inputs=[dict(reference=str(a), referenceSha256=hashlib.sha256(a.read_bytes()).hexdigest(),
                 capture=str(b.relative_to(root)), captureSha256=hashlib.sha256(b.read_bytes()).hexdigest())
            for a, b in zip(references, captures)],
    excluded=['account balance', 'random particle positions', 'checker animation phase',
              'HD portrait interpolation across output resolutions', 'warning fade capture instant'])
(root/'Validation/Shop/reference-audit.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
print(f'PASS: {len(checks)} original screenshot comparisons on production Unity captures.')
