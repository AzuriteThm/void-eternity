#!/usr/bin/env python3
"""Read-only bytecode inspection for the locally supplied GameMaker archive.

Format references (no third-party implementation code is bundled):
https://github.com/UnderminersTeam/Underanalyzer/blob/main/Underanalyzer/VMData.cs
https://github.com/UnderminersTeam/UndertaleModTool/blob/master/UndertaleModLib/Models/UndertaleCode.cs
"""
import argparse
import struct
from pathlib import Path
from import_original import Archive, ORIGINAL

OPS={7:'conv',8:'mul',9:'div',10:'rem',11:'mod',12:'add',13:'sub',14:'and',15:'or',16:'xor',17:'neg',18:'not',19:'shl',20:'shr',21:'cmp',0x45:'pop',0x84:'pushi',0x86:'dup',0x99:'callv',0x9c:'ret',0x9d:'exit',0x9e:'drop',0xb6:'jump',0xb7:'if_true',0xb8:'if_false',0xba:'pushenv',0xbb:'popenv',0xc0:'push',0xc1:'pushlocal',0xc2:'pushglobal',0xc3:'pushbuiltin',0xd9:'call',0xff:'extended'}
SCOPES={-1:'self',-2:'other',-5:'global',-6:'builtin',-7:'local',-9:'stack',-15:'arg',-16:'static'}

class CodeArchive:
    def __init__(self):
        self.a=Archive(ORIGINAL/'data.win');a=self.a;self.variables={};self.functions={}
        p,size=a.chunks['VARI'];q=p+20
        while q+20<=p+8+size:
            name,scope,ident,count,first=struct.unpack_from('<IIIII',a.data,q);q+=20
            if not name:break
            name=a.string(name)
            for _ in range(count):
                self.variables[first]=name
                first+=a.u32(first+4)&0x07ffffff
        p,size=a.chunks['FUNC'];count=a.u32(p+8)
        for i in range(count):
            name,uses,first=struct.unpack_from('<III',a.data,p+12+12*i);name=a.string(name)
            for _ in range(uses):
                self.functions[first-4]=name
                first+=a.u32(first)&0x07ffffff
        self.codes={}
        for p in a.pointers('CODE'):
            if p:
                name=a.string(a.u32(p));base=p+12+struct.unpack_from('<i',a.data,p+12)[0]
                self.codes[name]=(base,a.u32(p+4),a.u32(p+16))
        self.strings=[a.string(p+4) for p in a.pointers('STRG')]

    def instructions(self,name,whole=False):
        a=self.a;base,length,offset=self.codes[name];p=base+offset
        # Child function records share their parent's complete bytecode buffer.
        following=[v[2] for v in self.codes.values() if v[0]==base and v[2]>offset]
        end=base+(min(following) if following else length)
        if whole:p=base;end=base+length
        while p<end:
            start=p;word=a.u32(p);p+=4;op=word>>24;t=(word>>16)&15;t2=(word>>20)&15;value=None
            if op in (0xc0,0xc1,0xc2,0xc3,0x84):
                if t==15:value=struct.unpack_from('<h',a.data,start)[0]
                elif t in (0,3):value=struct.unpack_from('<d' if t==0 else '<q',a.data,p)[0];p+=8
                elif t in (1,2,4,5,6):
                    value=struct.unpack_from('<f' if t==1 else '<I',a.data,p)[0];p+=4
                    if t==6:value=repr(self.strings[value])
                    elif t==2 and start in self.functions:value='function:'+self.functions[start]
                    elif t==5:
                        scope=struct.unpack_from('<h',a.data,start)[0]
                        value=SCOPES.get(scope,str(scope))+'.'+self.variables.get(start,'?')
                else:raise ValueError((start,op,t))
            elif op==0x45 and t!=15:
                p+=4;scope=struct.unpack_from('<h',a.data,start)[0]
                value=SCOPES.get(scope,str(scope))+'.'+self.variables.get(start,'?')
            elif op==0xd9:p+=4;value=self.functions.get(start,'?')+' argc='+str(word&65535)
            elif op in (0xb6,0xb7,0xb8,0xba,0xbb):
                jump=word&0x7fffff
                if jump&0x400000:jump-=0x800000
                value=f'@{start+4*jump-base:04x}'
            elif op==21:value={1:'<',2:'<=',3:'==',4:'!=',5:'>=',6:'>'}.get((word>>8)&255,'?')
            elif op==0xff:
                value=struct.unpack_from('<h',a.data,start)[0]
                if t==2:value=f'{value} operand={a.u32(p)}';p+=4
            elif op in (0x86,0x99):value=word&65535
            elif op not in OPS:raise ValueError(f'Unknown opcode {op:#x} at {start:#x}')
            yield {'address':start,'offset':start-base,'op':OPS[op],'t':t,'t2':t2,'value':value}

    def dump(self,name,whole=False,resources=False):
        rows=[f'# {name} | archive code base={self.codes[name][0]} | function byte offset={self.codes[name][2]}']
        labels={off:n for n,(base,size,off) in self.codes.items() if base==self.codes[name][0]}
        for i in self.instructions(name,whole):
            if whole and i['offset'] in labels:rows.append('\n# '+labels[i['offset']])
            value='' if i['value'] is None else str(i['value'])
            if resources and i['op']=='extended' and value.startswith('-11 operand='):
                asset=int(value.split('=')[1]);kind=asset>>24;index=asset&0xffffff
                tag={0:'OBJT',1:'SPRT',2:'SOND',3:'ROOM',6:'FONT',8:'SHDR'}.get(kind)
                if tag:
                    pointers=self.a.pointers(tag)
                    if index<len(pointers) and pointers[index] and self.a.u32(pointers[index]):
                        value+=' # '+self.a.string(self.a.u32(pointers[index]))
            rows.append(f'{i["offset"]:04x} {i["op"]:12} {i["t"]:x}.{i["t2"]:x} {value}')
        return '\n'.join(rows)+'\n'

if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('pattern');parser.add_argument('--output',type=Path);parser.add_argument('--container',action='store_true');parser.add_argument('--resources',action='store_true');args=parser.parse_args()
    archive=CodeArchive();names=[name for name in archive.codes if args.pattern in name]
    if args.container:
        unique={}
        for name in names:unique.setdefault(archive.codes[name][0],name)
        names=list(unique.values())
    result='\n'.join(archive.dump(name,args.container,args.resources) for name in names)
    if args.output:args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(result)
    else:print(result)
