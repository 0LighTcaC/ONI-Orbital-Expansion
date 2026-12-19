from pathlib import Path
import struct
p=Path("SpaceIndustry/anim/assets/si_orbital")
def get(fmt):
 fmt="<"+fmt
 return struct.unpack(fmt,f.read(struct.calcsize(fmt)))
def i():return get("I")[0]
def string():return f.read(i()).decode()
def table():
 for _ in range(i()):
  key=i();s=string();n=0
  for c in s.lower():n=(ord(c)+65599*n)&0xffffffff
  assert key==n
 assert not f.read()
f=open(p/"si_orbital_build.bytes","rb")
assert f.read(4)==b"BILD" and i()==10
count=i();frames=i();string();syms=set()
for _ in range(count):
 key=i();syms.add(key);get("III")
 for _ in range(i()):
  assert get("III")== (0,1,0)
  x,y,w,h,u,v,a,b=get("8f")
  assert 0<=u<a<=1 and 0<=v<b<=1 and w*h>0
table()
f=open(p/"si_orbital_anim.bytes","rb")
assert f.read(4)==b"ANIM" and i()==5
e,n,k=get("III");anims={}
for _ in range(k):
 s=string();root,rate,frames=get("IfI")
 assert root in syms and rate>0
 anims[s]=frames
 for j in range(frames):
  get("4f");n-=1
  for z in range(i()):
   key,idx,layer,flags=get("4I")
   assert key in syms and idx==0
   get("11f");e-=1
assert n==e==0 and i()==1 and anims["idle_loop"]==1 and anims["ui"]==1
table()
print(len(syms),len(anims),sum(anims.values()))

