# Encode the original sprite into a Klei build and animation timeline.
from pathlib import Path
import struct
root=Path("SpaceIndustry/anim/assets/si_auger")
def pack(fmt,*v): return struct.pack("<"+fmt,*v)
def name(s):return pack("I",len(s))+s.encode("ascii")
def h(s):
 v=0
 for c in s.lower(): v=(v*65599+ord(c))&0xffffffff
 return v
def table(keys):return pack("I",len(keys))+b"".join(pack("I",h(k))+name(k) for k in keys)
symbols={"ui":(990,792,0,0,1,1),"body":(990,792,0,0,1,1),"meter_target":(1,1,0,0,.001,.001),
 "meter_fill":(100,16,.48,.76,.51,.79),"meter_frame":(108,24,.15,.62,.16,.63),"meter_OL":(1,1,0,0,.001,.001)}
data=b"BILD"+pack("3i",10,len(symbols),len(symbols))+name("si_auger")
for k,(w,height,*uv) in symbols.items():
 data+=pack("8I8f",h(k),h(k),0,0,1,0,1,0,0,0,w,height,*uv)
(root/"si_auger_build.bytes").write_bytes(data+table(symbols))
def elem(k,x=0,y=0,sx=1,sy=1):
 return pack("4I11f",h(k),0,h(k),0,1,1,1,1,sx,0,0,sy,x,y,0)
def body(scale=1):return [elem("meter_target",0,-60),elem("body",0,-396*scale,1,scale)]
anims={k:[body()] for k in "grounded idle off on loaded place construction working ready_to_launch launch post complete".split()}
anims["ui"]=[[elem("ui")]]
for k in ["pre_ready_to_launch","pst_ready_to_launch","launch_pre","deploying"]:
 anims[k]=[body(v) for v in (1,.99,.98,.98,.99,1)]
anims["meter"]=[[elem("meter_fill",i-50,0,max(.001,i/50)),elem("meter_frame")] for i in range(51)]
frames=[f for seq in anims.values() for f in seq]
data=b"ANIM"+pack("4i",5,sum(map(len,frames)),len(frames),len(anims))
for k,seq in anims.items():
 data+=name(k)+pack("Ifi",h("body"),15,len(seq))
 for f in seq:data+=pack("4fi",0,0 if k in ("meter","ui") else -396,990,792,len(f))+b"".join(f)
(root/"si_auger_anim.bytes").write_bytes(data+pack("i",2)+table(list(symbols)+[k for k in anims if k not in symbols]))
