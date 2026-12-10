"""Check actual production Unity output, including final Game view presentation.
Run after PixelCanvasRegression's real Play captures; no substitute renderer.
"""
from pathlib import Path
import hashlib,json
from PIL import Image,ImageChops

project=Path(__file__).resolve().parents[1]
root=project/'Validation/UnityRender'
canvas=Image.open(root/'mesh-aefp-canvas.png').convert('RGB')
view=Image.open(root/'mesh-aefp-gameview.png').convert('RGB')
assert canvas.size==view.size
scale=canvas.width//320
assert canvas.size==(320*scale,180*scale) and scale>=1
data=canvas.tobytes();width=canvas.width;bad=[];checked=hd_details=hd_checked=0
for y in range(180):
    for x in range(320):
        at=(y*scale*width+x*scale)*3;pixel=data[at:at+3]
        uniform=all(data[at+dy*width*3:at+dy*width*3+scale*3]==pixel*scale for dy in range(scale))
        if 215<=x<313 and 20<=y<118:
            hd_checked+=1;hd_details+=not uniform
        elif not (214<=x<314 and 19<=y<119):
            checked+=1
            if not uniform:bad.append([x,y])
assert not bad,('Actual UI pixels vary inside the logical grid',bad[:10])
assert hd_details>hd_checked*.7,('Actual HD jacket lost detail',hd_details,hd_checked)
error=max(e[1] for e in ImageChops.difference(canvas,view).getextrema())
assert error<=2,('Final presentation changes the canvas (e.g. blends alpha twice)',error)
assert (root/'menu-group-result.txt').read_text().startswith('PASS:')
result={'status':'PASS','nativeGrid':[320,180],'output':list(canvas.size),'scale':scale,
        'uniformUiLogicalPixels':checked,'nonuniformUiLogicalPixels':len(bad),
        'hdBlocksWithSubpixelDetail':hd_details,'hdBlocksChecked':hd_checked,
        'maxCanvasToGameViewRgbError':error,
        'sources':{str(p.relative_to(project)):hashlib.sha256(p.read_bytes()).hexdigest() for p in [
            project/'Assets/Vision/Runtime/PixelCanvas.cs',project/'Assets/Resources/VoidEternity/PixelCanvas.shader']},
        'scope':'Actual Unity production canvas and final Game view. HD artwork is excluded only from pixel-art uniformity checks; final RGB includes it.'}
(root/'actual-frame-proof.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
print('PASS: actual Unity frame; '+str(checked)+' uniform UI pixels, '+str(hd_details)+'/'+str(hd_checked)+' HD blocks retain detail; final Game view RGB error <= '+str(error)+'/255.')
