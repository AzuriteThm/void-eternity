#!/usr/bin/env python3
"""Run the production glow kernel against the supplied GLSL on offscreen GLES.

No Unity Editor, display server or third-party Python packages are needed.
This checks GPU arithmetic; it does not claim a Unity Player visual review.
"""
import ctypes as C
import os
from pathlib import Path
import re
import struct
from import_original import Archive, ORIGINAL, PROJECT

os.environ.setdefault('LIBGL_ALWAYS_SOFTWARE','true')
os.environ.setdefault('MESA_SHADER_CACHE_DISABLE','true')
egl=C.CDLL('libEGL.so.1');gl=C.CDLL('libGLESv2.so.2')
I=C.c_int;U=C.c_uint;P=C.c_void_p;F=C.c_float
def fn(lib,name,result,*args):
    method=getattr(lib,name);method.restype=result;method.argtypes=list(args);return method
getproc=fn(egl,'eglGetProcAddress',P,C.c_char_p)
getdisplay=C.CFUNCTYPE(P,U,P,C.POINTER(I))(getproc(b'eglGetPlatformDisplayEXT'))
display=getdisplay(0x31DD,None,None)
init=fn(egl,'eglInitialize',U,P,C.POINTER(I),C.POINTER(I));major=I();minor=I()
assert init(display,C.byref(major),C.byref(minor)),'EGL initialization failed'
assert fn(egl,'eglBindAPI',U,U)(0x30A0)
attrs=(I*15)(0x3033,1,0x3040,4,0x3024,8,0x3023,8,0x3022,8,0x3021,8,0x3025,0,0x3038)
config=P();count=I()
assert fn(egl,'eglChooseConfig',U,P,C.POINTER(I),C.POINTER(P),I,C.POINTER(I))(display,attrs,C.byref(config),1,C.byref(count)) and count.value
w,h=320,180
surface=fn(egl,'eglCreatePbufferSurface',P,P,P,C.POINTER(I))(display,config,(I*5)(0x3057,w,0x3056,h,0x3038))
context=fn(egl,'eglCreateContext',P,P,P,P,C.POINTER(I))(display,config,None,(I*3)(0x3098,2,0x3038))
assert surface and context
assert fn(egl,'eglMakeCurrent',U,P,P,P,P)(display,surface,surface,context)
getstring=fn(gl,'glGetString',C.c_char_p,U)
renderer=getstring(0x1F01).decode()
create_shader=fn(gl,'glCreateShader',U,U);shader_source=fn(gl,'glShaderSource',None,U,I,C.POINTER(C.c_char_p),C.POINTER(I))
compile_shader=fn(gl,'glCompileShader',None,U);get_shader=fn(gl,'glGetShaderiv',None,U,U,C.POINTER(I))
shader_log=fn(gl,'glGetShaderInfoLog',None,U,I,C.POINTER(I),P)
create_program=fn(gl,'glCreateProgram',U);attach=fn(gl,'glAttachShader',None,U,U);link=fn(gl,'glLinkProgram',None,U)
get_program=fn(gl,'glGetProgramiv',None,U,U,C.POINTER(I));use=fn(gl,'glUseProgram',None,U)
uniform=fn(gl,'glGetUniformLocation',I,U,C.c_char_p);ui=fn(gl,'glUniform1i',None,I,I);uf=fn(gl,'glUniform1f',None,I,F);u2=fn(gl,'glUniform2f',None,I,F,F)
gentex=fn(gl,'glGenTextures',None,I,C.POINTER(U));bindtex=fn(gl,'glBindTexture',None,U,U)
texparam=fn(gl,'glTexParameteri',None,U,U,I);teximage=fn(gl,'glTexImage2D',None,U,I,I,I,I,I,U,U,P)
active=fn(gl,'glActiveTexture',None,U);genfbo=fn(gl,'glGenFramebuffers',None,I,C.POINTER(U));bindfbo=fn(gl,'glBindFramebuffer',None,U,U)
attachtex=fn(gl,'glFramebufferTexture2D',None,U,U,U,U,I);status=fn(gl,'glCheckFramebufferStatus',U,U)
viewport=fn(gl,'glViewport',None,I,I,I,I);draw=fn(gl,'glDrawArrays',None,U,I,I);read=fn(gl,'glReadPixels',None,I,I,I,I,U,U,P)
attrib=fn(gl,'glGetAttribLocation',I,U,C.c_char_p);enable=fn(gl,'glEnableVertexAttribArray',None,U)
pointer=fn(gl,'glVertexAttribPointer',None,U,I,U,U,I,P)
genbuf=fn(gl,'glGenBuffers',None,I,C.POINTER(U));bindbuf=fn(gl,'glBindBuffer',None,U,U);bufferdata=fn(gl,'glBufferData',None,U,C.c_ssize_t,P,U)
vertices=(F*12)(-1,-1,1,-1,-1,1,-1,1,1,-1,1,1);vbo=U();genbuf(1,C.byref(vbo));bindbuf(0x8892,vbo)
bufferdata(0x8892,C.sizeof(vertices),vertices,0x88E4)
vertex='attribute vec2 position; varying vec2 v_vTexcoord; varying vec4 v_vColour; void main(){gl_Position=vec4(position,0.,1.);v_vTexcoord=position*.5+.5;v_vColour=vec4(1.);}'
def shader(kind,text):
    ident=create_shader(kind);encoded=C.c_char_p(text.encode());shader_source(ident,1,C.byref(encoded),None);compile_shader(ident)
    ok=I();get_shader(ident,0x8B81,C.byref(ok))
    if not ok.value:
        message=C.create_string_buffer(16000);shader_log(ident,len(message),None,message);raise AssertionError(message.value.decode())
    return ident
def program(fragment):
    p=create_program();attach(p,shader(0x8B31,vertex));attach(p,shader(0x8B30,fragment));link(p)
    ok=I();get_program(p,0x8B82,C.byref(ok));assert ok.value,'GLES program link failed';return p
def texture(data=None):
    t=U();gentex(1,C.byref(t));bindtex(0x0DE1,t)
    for key,value in [(0x2800,0x2600),(0x2801,0x2600),(0x2802,0x812F),(0x2803,0x812F)]:texparam(0x0DE1,key,value)
    raw=C.create_string_buffer(data) if data is not None else None
    teximage(0x0DE1,0,0x1908,w,h,0,0x1908,0x1401,raw);return t.value
fbo=U();genfbo(1,C.byref(fbo));bindfbo(0x8D40,fbo);viewport(0,0,w,h)
def render(p,source,radius=0,stages=None,enabled=1):
    output=texture();attachtex(0x8D40,0x8CE0,0x0DE1,output,0);assert status(0x8D40)==0x8CD5
    use(p);active(0x84C0);bindtex(0x0DE1,source)
    ui(uniform(p,b'gm_BaseTexture'),0);ui(uniform(p,b'_MainTex'),0)
    uf(uniform(p,b'g_GlowRadius'),radius);u2(uniform(p,b'gm_pSurfaceTexelSize'),1/w,1/h)
    uf(uniform(p,b'_GlowEnabled'),enabled)
    for i,t in enumerate(stages or []):active(0x84C1+i);bindtex(0x0DE1,t);ui(uniform(p,('_Stage'+str(i+1)).encode()),i+1)
    bindbuf(0x8892,vbo);location=attrib(p,b'position');enable(location);pointer(location,2,0x1406,0,0,None)
    draw(4,0,6);pixels=(C.c_ubyte*(w*h*4))();read(0,0,w,h,0x1908,0x1401,pixels)
    active(0x84C0);return output,bytes(pixels)

archive=Archive(ORIGINAL/'data.win');p=archive.named('SHDR')['shader_optimized_glow']
# Normalize the ES precision header to the production desktop float precision.
original=archive.string(archive.u32(p+12)).replace('precision mediump float;','precision highp float;')
reference=program(original)
kernel=(PROJECT/'Assets/Resources/Vision/NativeGlowKernel.cginc').read_text(encoding='utf-8')
prefix='''precision highp float;
#define float2 vec2
#define float3 vec3
#define float4 vec4
varying vec2 v_vTexcoord;
uniform sampler2D gm_BaseTexture;
uniform vec2 gm_pSurfaceTexelSize;
uniform float g_GlowRadius;
#define VISION_GLOW_SAMPLE(uv) texture2D(gm_BaseTexture,uv)
'''
migrated=program(prefix+kernel+'\nvoid main(){gl_FragColor=VisionDiskGlow(v_vTexcoord,gm_pSurfaceTexelSize,g_GlowRadius);}')
# Execute the actual production display function too, with only language and
# input-structure substitutions; gamma-space composition is checked separately.
source=(PROJECT/'Assets/Resources/Vision/NativeBackgroundGlow.shader').read_text(encoding='utf-8')
begin=source.index('{',source.index('float4 Display('));depth=1;end=begin+1
while depth:
    depth+=(source[end]=='{')-(source[end]=='}');end+=1
body=source[begin+1:end-1].replace('input.uv','v_vTexcoord').replace('tex2D','texture2D')
body=re.sub(r'float([234])',r'vec\1',body).replace('saturate(color)','clamp(color,0.,1.)').replace('return vec4(color,1);','gl_FragColor=vec4(color,1.);')
composite=program('''precision highp float;
#define UNITY_COLORSPACE_GAMMA 1
varying vec2 v_vTexcoord;
uniform sampler2D _MainTex,_Stage1,_Stage2,_Stage3,_Stage4,_Stage5;
uniform float _GlowEnabled;
void main(){'''+body+'}')
radius=[3.0314331330207964,-9.18958683997628,27.85761802547597,-84.44850628946526,256]
pixels_checked=0;max_error=0
for pattern in range(4):
    raw=bytearray(w*h*4)
    for y in range(h):
        for x in range(w):
            at=(y*w+x)*4
            if pattern==0:color=(255,80,15) if abs(x-w//2)<3 and abs(y-h//2)<3 else (0,0,0)
            elif pattern==1:color=((x*37+y*17)%256,(x*13+y*47)%256,(x*71+y*11)%256)
            elif pattern==2:color=(255,255,255) if x==0 or y==h-1 else (0,0,0)
            else:color=(0,0,0)
            raw[at:at+4]=bytes((*color,255))
    base=texture(bytes(raw));old=base;new=base;stage_textures=[];stage_pixels=[]
    for r in radius:
        old,expected=render(reference,old,r);new,actual=render(migrated,new,r)
        error=max(abs(a-b) for a,b in zip(actual,expected));max_error=max(max_error,error)
        assert error<=1,('glow kernel differs from supplied GLSL',pattern,r,error)
        stage_textures.append(new);stage_pixels.append(actual);pixels_checked+=w*h
    _,actual=render(composite,base,stages=stage_textures)
    expected=[min(255,round(value+.5*sum(stage[i] for stage in stage_pixels))) if i%4<3 else 255 for i,value in enumerate(raw)]
    assert max(abs(a-b) for a,b in zip(actual,expected))<=1,'additive glow composition differs'
    _,actual=render(composite,base,stages=stage_textures,enabled=0)
    assert actual==bytes(raw),'glow disabled must return the unmodified background'
    pixels_checked+=w*h*2
fn(egl,'eglMakeCurrent',U,P,P,P,P)(display,None,None,None)
fn(egl,'eglDestroyContext',U,P,P)(display,context);fn(egl,'eglDestroySurface',U,P,P)(display,surface);fn(egl,'eglTerminate',U,P)(display)
message=f'PASS: production glow kernel and display shader executed on {renderer} at {w}x{h}; {pixels_checked} pixel comparisons, max GLSL kernel error {max_error}/255. Unity Player rendering NOT run.'
print(message)
(PROJECT/'Validation/background-gpu.log').write_text(message+'\n')
