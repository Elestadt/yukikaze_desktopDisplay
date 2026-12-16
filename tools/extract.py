import struct,os,functools
from pathlib import Path
def val(buf,i,n=4):return int.from_bytes(buf[i:i+n],'little')
class VDI:
 def __init__(self,path):
  self.f=f=Path(path).open('rb')
  h=f.read(512)
  assert h[64:68]==bytes.fromhex('7f10dabe')
  bo,self.start=struct.unpack_from('<II',h,340)
  self.size,self.unit,ex,count,used=struct.unpack_from('<QIIII',h,368)
  assert ex==0
  f.seek(bo)
  self.map=struct.unpack('<%dI'%count,f.read(4*count))
  raw=self.read(0,512)
  self.parts=[val(raw,454+16*i)*512 for i in range(4) if val(raw,454+16*i)]
 def read(self,addr,size):
  out=bytearray()
  while size:
   j,off=divmod(addr,self.unit)
   block=self.map[j];n=min(self.unit-off,size)
   if block>=0xfffffffe:out+=bytes(n)
   else:
    self.f.seek(self.start+block*self.unit+off)
    out+=self.f.read(n)
   addr+=n;size-=n
  return bytes(out)
class FS:
 def __init__(self,d):
  self.v=VDI(d);self.off=self.v.parts[2]
  h=self.read(1024,1024)
  assert val(h,56,2)==0xef53
  self.bs=1024<<val(h,24)
  self.ipg=val(h,40);self.isz=val(h,88,2);self.ds=val(h,254,2)
 def read(self,offset,n):return self.v.read(self.off+offset,n)
 @functools.lru_cache(maxsize=16384)
 def inode(self,i):
  grp,k=divmod(i-1,self.ipg)
  ent=self.read(self.bs+self.ds*grp,self.ds)
  b=val(ent,8)+(val(ent,40)<<32)
  return self.read(b*self.bs+k*self.isz,self.isz)
 def extents(self,t):
  assert val(t,0,2)==0xf30a
  for j in range(val(t,2,2)):
   e=t[12+j*12:24+j*12]
   if val(t,6,2):
    child=val(e,4)+(val(e,8,2)<<32)
    yield from self.extents(self.read(child*self.bs,self.bs))
   elif val(e,4,2)<=32768:
    yield val(e,0),val(e,4,2),val(e,8)+(val(e,6,2)<<32)
 def size(self,i):
  t=self.inode(i);return val(t,4)+(val(t,108)<<32)
 def get(self,i,limit=None):
  if isinstance(i,str):i=self.resolve(i)
  t=self.inode(i);n=self.size(i)
  if limit:n=min(n,limit)
  if not n:return b''
  if n>700000000:raise ValueError(n)
  out=bytearray(n)
  for lo,count,block in self.extents(t[40:100]):
   start=lo*self.bs
   if start>=n:break
   length=min(count*self.bs,n-start)
   out[start:start+length]=self.read(block*self.bs,length)
  return bytes(out)
 @functools.lru_cache(maxsize=64)
 def ls(self,i=2):
  if isinstance(i,str):i=self.resolve(i)
  assert val(self.inode(i),0,2)>>12==4
  raw=self.get(i)
  out={};j=0
  while j+8<=len(raw):
   ref,length,n,kind=struct.unpack_from('<IHBB',raw,j)
   if not length:break
   name=raw[j+8:j+8+n].decode('utf8','replace')
   if ref and name not in ['.','..']:out[name]=ref
   j+=length
  return out
 def resolve(self,path):
  i=2
  for n in path.strip('/').split('/'):
   if n:i=self.ls(i)[n]
  return i

if __name__=='__main__':
 import sys,warnings
 sys.path.insert(0,'packages')
 import UnityPy
 warnings.filterwarnings('ignore',category=UserWarning)
 UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.45f1'
 fs=FS(Path('D:/电脑管家迁移文件/mumu/vms/MuMuPlayer-12.0-0/data.vdi'))
 base='media/0/Android/data/com.bilibili.blhx.huawei/files/AssetBundles/'
 for kind in ('char','live2d'):
  for key in ('xuefeng','xuefeng_2','xuefeng_3','xuefeng_h'):
   if key not in fs.ls(base+kind):continue
   dest=Path('source')/kind/key
   dest.mkdir(parents=True,exist_ok=True)
   raw=fs.get(base+kind+'/'+key)
   (dest/'model.bundle').write_bytes(raw)
   env=UnityPy.load(raw)
   for o in env.objects:
    if o.type.name=='Texture2D':
     ob=o.read();assert Path(ob.m_Name).name==ob.m_Name
     ob.image.save(dest/(ob.m_Name+'.png'))
    if o.type.name=='TextAsset':
     ob=o.read();assert Path(ob.m_Name).name==ob.m_Name
     (dest/ob.m_Name).write_bytes(ob.m_Script.encode('utf8','surrogateescape'))
   print(dest,len(raw))
 cue=Path('source/cue');cue.mkdir(parents=True,exist_ok=True)
 for key in ('cv-30116','cv-30116-battle','cv-30116-gift'):
  data=fs.get(base+'cue/'+key+'.b')
  assert data[:4]==b'@UTF'
  (cue/(key+'.acb')).write_bytes(data)
  print(key,len(data))
