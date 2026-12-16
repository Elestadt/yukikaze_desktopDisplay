from check import *
import wave,json,hashlib
paths=Path('app/models')
out=np.zeros((174,174,4),np.uint8)
r=0
none=[]
for d in paths.iterdir():
 if not d.is_dir():continue
 load(d/'atlas.bin','Atlas')
 for q in sorted(d.glob('*.yka')):
  frames=load(q,'Motion')
  for i in range(frames):
   assert dll.Paint(i,174,1,out.ctypes.data)
   if not np.any(out[:,:,3]>10):none.append((d.name,q.name,i))
  r+=frames
 print(d.name,r,flush=True)
a=json.loads(Path('app/voice/voices.json').read_text('utf8'))
length=0
for name,v in a.items():
 path=Path('app/voice')/v['path']
 with wave.open(str(path)) as f:
  n=f.getnframes()
  samples=np.frombuffer(f.readframes(n),'<i2').astype(float)
  assert len(samples)==n and n and samples.std()>100 and f.getsampwidth()==2
  assert abs(n*1000/f.getframerate()-v['ms'])<1
  length+=n/f.getframerate()
print('frames',r,'blank',len(none),none[:10],'clips',len(a),'seconds',round(length,3))