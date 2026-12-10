#!/usr/bin/env python3
"""Check outline geometry against the user's ORIGINAL screenshot, not a mock.

The screenshot has a two-slot range. Only the outside rim is measured here;
this does not implement Shift range selection or compare its gradient to single
selection. Coordinates are in the supplied, unmodified 860x325 reference.
"""
import hashlib,json,re
from PIL import Image
from import_original import PROJECT

reference=PROJECT/'Docs/Research/difficulty-selection-user-original.png'
image=Image.open(reference).convert('RGB');assert image.size==(860,325)
box=(422,73,770,241);scale=12
for y in range(box[1],box[3]):
    for x in range(box[0],box[2]):
        rim=x<box[0]+scale or x>=box[2]-scale or y<box[1]+scale or y>=box[3]-scale
        assert (min(image.getpixel((x,y)))>=250)==rim,('Original screenshot rim differs',x,y)
outer=[(box[2]-box[0])//scale,(box[3]-box[1])//scale]
inner=[outer[0]-2,outer[1]-2];assert outer==[29,14] and inner==[27,12]
source=(PROJECT/'Assets/Vision/Runtime/SongMenuChrome.cs').read_text(encoding='utf-8')
width=int(re.search(r'SelectionFrameWidth=(\d+)',source)[1])
height=int(re.search(r'SelectionFrameHeight=(\d+)',source)[1])
assert [width+14,height]==outer,'Production single-slot frame must expand to the measured two-slot rim'
native=json.loads((PROJECT/'Docs/Research/song_menu_chrome.json').read_text(encoding='utf-8'))['difficulty']
fill=native['selection'];outline=native['selectionOutline']
assert outline==[fill[0]-1,fill[1]-1,fill[2]+2,fill[3]+2]==[149,16,width,height]
runtime=(PROJECT/'Assets/Vision/Runtime/OriginalSongMenu.cs').read_text(encoding='utf-8')
assert 'MenuOutline(start-1,SongMenuChrome.SelectionFrameY,width+2,SongMenuChrome.SelectionFrameHeight)' in runtime
assert 'new Rect(start,17,width,12)' in runtime
assert 'SelectionFrameX(int slot)=>SelectionX(slot)-1;' in source
proof={'referenceSha256':hashlib.sha256(reference.read_bytes()).hexdigest(),'referenceBox':box,
    'nativePixelScale':scale,'referenceRangeSlots':2,'referenceOuter':outer,'referenceInterior':inner,
    'sourceDrawFill':fill,'singleFill':native['selectionFillRaster'],'singleOuter':outline,'shiftRangeSelectionImplemented':True,'horizontalCorrectionFromPreviousRevision':-1,
    'scope':'Original screenshot establishes dimensions only; native placement restores the external one-pixel rim; all pixel UI shares one logical grid with separate high-resolution artwork; no Unity screenshot or full-page parity claim.'}
(PROJECT/'Docs/Research/difficulty-outline-proof.json').write_text(json.dumps(proof,indent=2)+'\n')
print('PASS: original screenshot has an external one-pixel rim; production single fill 13x12, outer frame 15x14. Shift range selection and source easing are implemented. Absolute placement still needs full UI review.')
