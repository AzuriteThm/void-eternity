"""Compare opaque map UI against the supplied original screenshot, excluding moving background."""
import argparse
import json
from pathlib import Path
from PIL import Image

root=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument('reference',type=Path)
parser.add_argument('--capture',type=Path,default=root/'Validation/Soundscan/01-maps-background.png')
args=parser.parse_args()
reference=Image.open(args.reference).convert('RGB').resize((320,180),Image.Resampling.NEAREST)
capture=Image.open(args.capture).convert('RGB').resize((320,180),Image.Resampling.NEAREST)
regions={'selected_card':((5,75,167,104),1),'heading':((172,5,315,33),0),'rewards':((172,33,315,130),0)}
result={}
for name,(box,tolerance) in regions.items():
    errors=[abs(a-b) for y in range(box[1],box[3]) for x in range(box[0],box[2]) for a,b in zip(reference.getpixel((x,y)),capture.getpixel((x,y)))]
    result[name]={'maximum_rgb_error':max(errors),'mean_rgb_error':sum(errors)/len(errors),'channel_samples':len(errors),'tolerance':tolerance}
out=root/'Validation/Soundscan/reference-map-parity.json'
out.parent.mkdir(parents=True,exist_ok=True)
out.write_text(json.dumps(result,indent=2),encoding='utf-8')
for name,stats in result.items():
    assert stats['maximum_rgb_error']<=stats['tolerance'],(name,stats)
    print(f"PASS: original {name}: max RGB {stats['maximum_rgb_error']}/255 over {stats['channel_samples']} channel samples.")
print('Only opaque static regions are compared; animated background phase and unselected translucent cards are excluded.')
