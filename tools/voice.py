from pathlib import Path
import json,subprocess,sys,re,wave
import numpy as np
dst=Path('app/voice')
dst.mkdir(parents=True,exist_ok=True)
voices={}
for kind,number in [('daily',53),('battle',7),('gift',1)]:
 base='cv-30116'+('' if kind=='daily' else '-'+kind)
 for n in range(1,number+1):
  file=dst/(kind+str(n)+'.wav')
  res=subprocess.check_output(['tools/vgmstream/vgmstream-cli.exe','-s',str(n),'-o',str(file),'source/cue/'+base+'.acb'],encoding='utf8',errors='replace')
  name=re.search(r'stream name: (.+)',res)
  name=name.group(1).strip() if name else kind+str(n)
  assert name not in voices and re.fullmatch('[A-Za-z0-9_]+',name),name
  with wave.open(str(file)) as w:
   assert w.getnchannels()==1 and w.getsampwidth()==2
   raw=np.frombuffer(w.readframes(-1),'<i2').astype(float)
   dur=round(len(raw)*1000/w.getframerate())
   assert raw.std()>100 and dur>280 and np.diff(raw).std() < raw.std()*1.25,(name,raw.std())
  voices[name]=dict(group=kind,ms=dur,path=file.name)
  print(kind,name,dur,flush=True)
assert len(voices)==61
(dst/'voices.json').write_text(json.dumps(voices,ensure_ascii=False,indent=1),'utf8')
