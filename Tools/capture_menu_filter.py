#!/usr/bin/env python3
"""Read only the existing original game's named background uniforms on Windows.

No launch, injected code or memory writes. RVAs come from the supplied runner's
uniform lookup routine (0xcd90); other runner builds are rejected. The user
must already have opened the original menu. Usage: --pid <game PID> [--soundscan].
An unused shader can retain stale values; compare successive captures for activity.
"""
import argparse,ctypes as C,hashlib,json,struct
from ctypes import wintypes as W
from datetime import datetime,timezone
from pathlib import Path
from import_original import Archive,ORIGINAL,PROJECT

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--pid',type=int,required=True);parser.add_argument('--soundscan',action='store_true');args=parser.parse_args()
    exe=ORIGINAL/'VIVIDSTASIS.exe';digest=hashlib.sha256(exe.read_bytes()).hexdigest()
    if digest!='af928313c8add5e94870521f7c7c83dcfcd2b5c66b642c945b6796ba41013ed2':raise ValueError('Unsupported runner; diagnostic RVAs must be re-inspected')
    k=C.WinDLL('kernel32',use_last_error=True);ps=C.WinDLL('psapi')
    k.OpenProcess.argtypes=[W.DWORD,W.BOOL,W.DWORD];k.OpenProcess.restype=W.HANDLE
    k.ReadProcessMemory.argtypes=[W.HANDLE,C.c_void_p,C.c_void_p,C.c_size_t,C.POINTER(C.c_size_t)]
    k.CloseHandle.argtypes=[W.HANDLE]
    ps.EnumProcessModules.argtypes=[W.HANDLE,C.POINTER(C.c_void_p),W.DWORD,C.POINTER(W.DWORD)]
    ps.GetModuleFileNameExW.argtypes=[W.HANDLE,C.c_void_p,W.LPWSTR,W.DWORD]
    handle=k.OpenProcess(0x410,False,args.pid) # QUERY_INFORMATION | VM_READ only
    if not handle:raise C.WinError(C.get_last_error())
    try:
        modules=(C.c_void_p*512)();needed=W.DWORD()
        if not ps.EnumProcessModules(handle,modules,C.sizeof(modules),C.byref(needed)):raise C.WinError(C.get_last_error())
        base=modules[0];path=C.create_unicode_buffer(32768)
        if not ps.GetModuleFileNameExW(handle,base,path,len(path)):raise C.WinError(C.get_last_error())
        if Path(path.value).resolve()!=exe.resolve():raise ValueError('PID does not belong to the supplied original')
        def read(address,size):
            result=C.create_string_buffer(size);got=C.c_size_t()
            if not k.ReadProcessMemory(handle,address,result,size,C.byref(got)) or got.value!=size:raise C.WinError(C.get_last_error())
            return result.raw
        def u64(address):return struct.unpack('<Q',read(address,8))[0]
        def u32(address):return struct.unpack('<I',read(address,4))[0]
        archive=Archive(ORIGINAL/'data.win');names=[archive.string(archive.u32(p)) for p in archive.pointers('SHDR')]
        if u32(base+0x74de70)!=len(names):raise ValueError('Runtime/archive shader counts differ')
        table=u64(base+0x74de78);captured={}
        selected=['_filter_stripes_shader','_filter_boxes_shader','_filter_heathaze_shader','_filter_underwater_shader','_filter_contrast_shader','_filter_colourise_shader'] if args.soundscan else ['_filter_heathaze_shader']
        for shader_name in selected:
            shader=u64(table+names.index(shader_name)*8)
            count=u32(shader+0x40);uniforms=u64(shader+0x48);values={}
            if count<1 or count>64:raise ValueError('Unexpected original uniform layout')
            for i in range(count):
                address=uniforms+i*0x30;name=read(u64(address),96).split(b'\0')[0].decode('ascii')
                allowed=any(s in name for s in ('Distort','Surface','Chroma','CamOffset')) or args.soundscan and (name.startswith('_g_') or name in ('_gm_pTime','_gm_pPreMultiplyAlpha'))
                if allowed and ('TexelSize' in name or not any(s in name for s in ('Palette','Texture'))):
                    size=u32(address+0x18)
                    if size not in (4,8,12,16):raise ValueError('Unexpected diagnostic value size')
                    values[name]=list(struct.unpack('<'+'f'*(size//4),read(u64(address+8),size)))
            captured[shader_name]=values
        result={'capturedUtc':datetime.now(timezone.utc).isoformat(),'method':'QUERY_INFORMATION | VM_READ; whitelisted named filter uniforms only',
            'runnerSha256':digest,'dataWinSha256':hashlib.sha256(archive.data).hexdigest(),'uniforms':captured if args.soundscan else captured[selected[0]]}
        output=PROJECT/('Validation/soundscan-native-uniforms.json' if args.soundscan else 'Validation/menu-native-uniforms.json');output.write_text(json.dumps(result,indent=2)+'\n');print(output)
    finally:k.CloseHandle(handle)

if __name__=='__main__':main()
