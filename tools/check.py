from pathlib import Path
import ctypes as c,struct,time,sys
import numpy as np
from PIL import Image
dll=c.CDLL(str(Path('app/YukiRender.dll').resolve()))
for nm in ['Atlas','Motion']:getattr(dll,nm).argtypes=[c.c_char_p,c.c_int]
dll.Paint.argtypes=[c.c_int,c.c_int,c.c_int,c.c_void_p]
def load(p,n):
 b=p.read_bytes();v=getattr(dll,n)(b,len(b));assert v>0,p
 return v
def render(i,size,aa=1):
 a=np.empty((size,size,4),np.uint8)
 assert dll.Paint(i,size,aa,a.ctypes.data)==1
 c=a[:,:,[2,1,0,3]].astype(np.float32)
 c[:,:,:3]*=255./np.maximum(c[:,:,3:4],1.)
 return Image.fromarray(c.clip(0,255).astype('uint8'))
if __name__=='__main__':
 size=380
 sheet=Image.new('RGB',(size*3,size*2),'#375068')
 for i,key in enumerate(['xuefeng','xuefeng_2','xuefeng_3','xuefeng_h','live_xuefeng','live_xuefeng_3']):
  folder=Path('app/models')/key
  load(folder/'atlas.bin','Atlas')
  motion='idle' if key.startswith('live') else 'normal'
  n=load(folder/(motion+'.yka'),'Motion')
  img=render(10,size,2)
  a=np.empty((420,420,4),np.uint8)
  start=time.perf_counter()
  for j in range(15):dll.Paint(j,420,1,a.ctypes.data)
  print(key,n,img.getbbox(),round((time.perf_counter()-start)*1000/15,2),'ms')
  sheet.paste(img,(i%3*size,i//3*size),img)
 sheet.save('build/overview.png')
