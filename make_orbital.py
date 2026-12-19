from pathlib import Path
import struct
root=Path("SpaceIndustry/anim/assets/si_orbital")
def pack(fmt,*v):return struct.pack("<"+fmt,*v)
def name(s):return pack("I",len(s))+s.encode("ascii")
def h(s):
 v=0
 for c in s.lower():v=(v*65599+ord(c))&0xffffffff
 return v
def table(keys):return pack("I",len(keys))+b"".join(pack("I",h(k))+name(k) for k in keys)
w,hgt=272,134
symbols=["body","ui"]
build=b"BILD"+pack("3i",10,2,2)+name("si_orbital")
for k in symbols:
 build+=pack("8I8f",h(k),h(k),0,0,1,0,1,0,0,0,w,hgt,0,0,1,1)
(root/"si_orbital_build.bytes").write_bytes(build+table(symbols))
clips="idle_loop idle ui selected inflight_loop boosted launching landing mining_pre mining_loop mining_pst".split()
data=b"ANIM"+pack("4i",5,len(clips),len(clips),len(clips))
for clip in clips:
 key=h("ui" if clip=="ui" else "body")
 data+=name(clip)+pack("Ifi4fi",key,15,1,0,0,w,hgt,1)
 data+=pack("4I11f",key,0,key,0,1,1,1,1,1,0,0,1,0,0,0)
(root/"si_orbital_anim.bytes").write_bytes(data+pack("i",1)+table(symbols+[c for c in clips if c not in symbols]))
