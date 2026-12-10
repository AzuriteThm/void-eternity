#!/usr/bin/env python3
"""Compile the production shared glow kernel using Unity's bundled DXC.
Checks the original HLSL reserved-word regression, unlike a GLSL-only test.
This is kernel syntax validation, not a full Unity ShaderLab/player build.
API definitions: https://github.com/microsoft/DirectXShaderCompiler/blob/main/include/dxc/dxcapi.h
"""
import ctypes as C,uuid
from pathlib import Path
import argparse
project=Path(__file__).resolve().parents[1]
parser=argparse.ArgumentParser()
parser.add_argument("--compiler",type=Path,default=Path("/home/azurite-theorem/Unity/Hub/Editor/6000.6.9f1/Editor/Data/Tools/libdxcompiler.so"))
args=parser.parse_args()
class Guid(C.Structure):_fields_=[('a',C.c_uint32),('b',C.c_uint16),('c',C.c_uint16),('d',C.c_uint8*8)]
def guid(value):return Guid.from_buffer_copy(uuid.UUID(value).bytes_le)
class Buffer(C.Structure):_fields_=[('pointer',C.c_void_p),('size',C.c_size_t),('encoding',C.c_uint32)]
lib=C.CDLL(str(args.compiler))
create=lib.DxcCreateInstance;create.restype=C.c_int32;create.argtypes=[C.POINTER(Guid),C.POINTER(Guid),C.POINTER(C.c_void_p)]
compiler=C.c_void_p();status=create(C.byref(guid('73e22d93-e6ce-47f3-b5bf-f0664f39c1b0')),C.byref(guid('228b4687-5a6a-4730-900c-9702b2203f54')),C.byref(compiler));assert status>=0,status

def method(obj,index,restype,*args):
    table=C.cast(obj,C.POINTER(C.POINTER(C.c_void_p))).contents
    return C.CFUNCTYPE(restype,C.c_void_p,*args)(table[index])

def compile(source):
    raw=C.create_string_buffer(source.encode());data=Buffer(C.cast(raw,C.c_void_p),len(raw)-1,65001)
    args=(C.c_wchar_p*4)('-E','main','-T','ps_6_0');result=C.c_void_p()
    code=method(compiler,3,C.c_int32,C.POINTER(Buffer),C.POINTER(C.c_wchar_p),C.c_uint32,C.c_void_p,C.POINTER(Guid),C.POINTER(C.c_void_p))(compiler,C.byref(data),args,4,None,C.byref(guid('58346cda-dde7-4497-9461-6f87af5e0659')),C.byref(result));assert code>=0,code
    status=C.c_int32();method(result,3,C.c_int32,C.POINTER(C.c_int32))(result,C.byref(status))
    errors=C.c_void_p();method(result,5,C.c_int32,C.POINTER(C.c_void_p))(result,C.byref(errors))
    message=''
    if errors.value:
        pointer=method(errors,3,C.c_void_p)(errors);size=method(errors,4,C.c_size_t)(errors)
        message=C.string_at(pointer,size).decode(errors='replace').rstrip('\x00')
        method(errors,2,C.c_uint32)(errors)
    method(result,2,C.c_uint32)(result)
    return status.value,message
kernel=(project/'Assets/Resources/Vision/NativeGlowKernel.cginc').read_text(encoding='utf-8')
header='Texture2D sourceTexture; SamplerState sourceSampler;\n#define VISION_GLOW_SAMPLE(uv) sourceTexture.SampleLevel(sourceSampler,uv,0)\n'
footer='\nfloat4 main(float2 uv:TEXCOORD0):SV_Target{return VisionDiskGlow(uv,float2(1.0/320.0,1.0/180.0),3.031433133);}'
try:
    code,message=compile(header+kernel+footer)
    assert code>=0,message
    legacy=kernel.replace('sampleOffset','point')
    assert legacy!=kernel,'reserved-word regression fixture no longer differs'
    code,message=compile(header+legacy+footer)
    assert code<0 and 'point' in message,'the original HLSL regression was not rejected'
    message='PASS: production shared kernel compiled with bundled DXC; original HLSL point-identifier regression rejected. Full Unity ShaderLab/player build NOT run.'
    print(message)
    (project/'Validation/background-hlsl.log').write_text(message+'\n')
finally:
    method(compiler,2,C.c_uint32)(compiler)
