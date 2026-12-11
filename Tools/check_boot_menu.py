"""Compare settled production menu pixels with the supplied reference capture.

Dynamic backgrounds and video frames are deliberately outside these static crops.
"""
import argparse
import json
from pathlib import Path
from PIL import Image, ImageChops

parser = argparse.ArgumentParser()
parser.add_argument('--reference-menu', type=Path, required=True)
parser.add_argument('--capture', type=Path, default=Path('Validation/BootMenu/06-main-menu.png'))
args = parser.parse_args()
folder = args.capture.parent

def native(path):
    image = Image.open(path).convert('RGB')
    assert image.width % 320 == 0 and image.height % 180 == 0
    assert image.width//320 == image.height//180
    return image.resize((320, 180), Image.Resampling.NEAREST)

reference, actual = native(args.reference_menu), native(args.capture)
regions = [('rhythm', (24, 90, 174, 115), 0), ('worldcross', (18, 119, 168, 144), 0),
    ('course', (18, 148, 168, 173), 0), ('header', (103, 0, 200, 35), 0),
    ('class-rating', (7, 7, 102, 26), 2)]
report = []
for name, box, tolerance in regions:
    left, right = reference.crop(box), actual.crop(box)
    pairs = list(zip(left.get_flattened_data(), right.get_flattened_data()))
    errors = [max(abs(x[c]-y[c]) for c in range(3)) for x, y in pairs]
    failed = sum(error > tolerance for error in errors)
    report.append(dict(region=name, pixels=len(pairs), tolerance=tolerance,
        exact=sum(error == 0 for error in errors), failed=failed, maximum=max(errors)))
    preview = Image.new('RGB', (left.width*3, left.height))
    preview.paste(left, (0, 0)); preview.paste(right, (left.width, 0))
    preview.paste(ImageChops.difference(left, right), (left.width*2, 0))
    preview.resize((preview.width*3, preview.height*3), Image.Resampling.NEAREST).save(folder/(name+'-comparison.png'))
(folder/'static-comparison.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
for item in report:
    print(item)
assert not any(item['failed'] for item in report), 'Static reference mismatch; inspect the comparison images.'
print('PASS: three complete buttons, clear header and Class/Rating reference crops. No full-frame or animation parity claim.')
