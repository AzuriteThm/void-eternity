"""Compare opaque native UI against the supplied reference, excluding animated BG."""
import json
from pathlib import Path
from PIL import Image, ImageChops

root=Path(__file__).resolve().parents[1]
source=root/'Docs/Research/Options/user-options-reference.png'
actual=root/'Validation/Options/01-video-performance.png'


def native(path):
    image=Image.open(path).convert('RGB')
    assert image.width%320==0 and image.height==180*(image.width//320)
    return image.resize((320,180),Image.Resampling.NEAREST)


reference,frame=native(source),native(actual)
regions={
    'category_banner':[62,21,258,34],
    'list_and_selected_row':[62,39,258,140],
    'description':[62,146,258,180],
}
report=[]
for name,bounds in regions.items():
    difference=ImageChops.difference(reference.crop(bounds),frame.crop(bounds))
    errors=sum(pixel!=(0,0,0) for pixel in difference.get_flattened_data())
    assert errors==0,(name,errors)
    report.append(dict(region=name,bounds=bounds,matchingPixels=difference.width*difference.height))
# User adjustment: preserve W/E, move both down one native pixel, and inset
# the frame's left border by one. Text and right borders keep their positions.
for x in (49,260):
    assert ImageChops.difference(reference.crop((x,21,x+10,32)),frame.crop((x,22,x+10,33))).getbbox() is None
for y in (26,45,130,150):
    assert frame.getpixel((61,y))==(255,255,255)
result=dict(status='PASS',regions=report,matchingPixels=sum(row['matchingPixels'] for row in report),
            categoryButtons='W/E retained and moved down one pixel; frame left edge inset one pixel for equal gaps',
            scope='Opaque Video/Performance UI only. Animated underwater background is excluded from static equality.')
(root/'Validation/Options/reference-proof.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
print('PASS:',result['matchingPixels'],'native UI pixels equal the supplied reference; W/E and inset frame are aligned.')
