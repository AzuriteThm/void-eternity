"""Preserve sprite_get_texture(sp_noise2, 0)'s whole page for MARENOL."""
import bz2
import ctypes
import hashlib
import json
import os
import struct
import subprocess
import tempfile
from pathlib import Path
from PIL import Image
from import_original import Archive, ORIGINAL, PROJECT


def read_noise_page():
    archive=Archive(ORIGINAL/'data.win')
    sprite=archive.named('SPRT')['sp_noise2']
    entry=archive.u32(sprite+88)
    x,y,w,h,dx,dy,dw,dh,ow,oh,page=struct.unpack_from('<10Hh',archive.data,entry)
    texture=archive.pointers('TXTR')[page]
    start=archive.u32(texture+24)
    data=archive.data[start:start+archive.u32(texture+8)]
    if data[:4]==b'2zoq':data=bz2.decompress(data[12:])
    if data[:4]!=b'fioq':raise ValueError('Unsupported MARENOL noise texture page')
    width,height=struct.unpack_from('<HH',data,4)
    with tempfile.TemporaryDirectory(prefix='marenol-texture-') as temporary:
        library=Path(temporary)/'qoi.dll'
        subprocess.run(['gcc','-O2','-shared',str(PROJECT/'Tools/gm_qoi.c'),'-o',str(library)],check=True)
        decoder=ctypes.CDLL(str(library));decoder.decode_fioq.argtypes=[ctypes.c_void_p,ctypes.c_size_t,ctypes.c_void_p,ctypes.c_size_t]
        try:
            pixels=ctypes.create_string_buffer(width*height*4)
            if decoder.decode_fioq(data,len(data),pixels,width*height)<0:raise ValueError('MARENOL texture page decode failed')
            image=Image.frombytes('RGBA',(width,height),pixels.raw)
        finally:
            if os.name=='nt':
                import _ctypes
                _ctypes.FreeLibrary(decoder._handle);decoder._handle=0
    metadata=dict(sprite='sp_noise2',page=page,width=width,height=height,spriteRect=[x,y,w,h],
                  rgbaSha256=hashlib.sha256(image.tobytes()).hexdigest())
    return image,metadata


def export(destination=None):
    destination=Path(destination or PROJECT/'Assets/StreamingAssets/Vivid/IcPlayer/Play')
    destination.mkdir(parents=True,exist_ok=True)
    image,metadata=read_noise_page()
    image.save(destination/'marenol_noise_page.png')
    (destination/'marenol_noise_page.json').write_text(json.dumps(metadata,indent=2)+'\n')
    print(f"MARENOL: imported whole texture page {metadata['page']} ({image.width}x{image.height}), without cropping to the sprite.")


if __name__=='__main__':export()
