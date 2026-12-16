from pathlib import Path
import sys,os,json,re,warnings,hashlib
sys.path.insert(0,'packages')
from extract import FS
d=Path('D:/电脑管家迁移文件/mumu/vms/MuMuPlayer-12.0-0/data.vdi')
def leb(n):
 return (bytes([n]) if n<128 else bytes([n%128+128])+leb(n//128))
def getU(b,i):
 n=k=0
 while True:
  q=b[i];i+=1;n|=(q&127)<<k
  if q<128:return n,i
  k+=7
def rawstr(bs):return bytes(c^(255-j%256) for j,c in enumerate(bs))
def word(key):
 data=rawstr(key.encode('utf8'));return leb(len(data)+5)+data

def readfield(buf,j):
 t,j=getU(buf,j)
 if t>=5:
  return rawstr(buf[j:j+t-5]).decode('utf-8'),j+t-5
 if t==3:return getU(buf,j)
 if t==0:return None,j
 if t==1 or t==2:return t==2,j
 raise ValueError([j,t])
def row(buf,num):
 marker=word('id')+bytes([3])+leb(num)
 k=buf.index(marker)
 start=buf.rindex(word('couple_encourage'),0,k)
 fields={}
 j=buf.rindex(b'\x01\x20\x00',start,k)+3
 for _ in range(32):
    key,j=readfield(buf,j);value,j=readfield(buf,j)
    fields[key]=value
 assert fields['id']==num
 return fields

def load_original():
 fs=FS(d)
 a='media/0/Android/data/com.bilibili.blhx.huawei/files/AssetBundles/'
 out=Path('source/original')
 out.mkdir(exist_ok=True)
 db=fs.get(a+'sharecfgdata/ship_skin_words')
 group={str(k):row(db,301160+k) for k in [0,1,2,8]}
 (out/'skin_words.json').write_text(json.dumps(group,ensure_ascii=False,indent=1),'utf8')
def subtitles():
 names={'touch_1':'touch','touch_2':'touch2','touch_head':'headtouch','present_like':'gift_prefer','get':'unlock','task':'mission','mvp':'win_mvp','hp':'hp_warning','warcry':'battle'}
 native=json.loads(Path('source/original/skin_words.json').read_text('utf8'))
 records=Path('app/voices.tsv').read_text('utf8').splitlines()
 output={}
 for line in records:
    token,wav,group,ms,label,variant=line.split('\t')
    base=token.rsplit('_',1)[0] if variant!='0' else token
    fields=native[variant]
    if base.startswith('main_'):s=fields['main'].split('|')[int(base[-1])-1]
    else:s=fields[names.get(base,base)]
    val=s.replace('{namecode:22}','雪风').replace('{namecode:19}','阳炎')
    assert val.strip() and token not in output and not any(c in val for c in '\r\n{}|\t'),(token,val)
    output[token]=val
 assert len(output)==61
 Path('app/captions.tsv').write_bytes(''.join(k+'\t'+v+'\n' for k,v in output.items()).encode('utf8'))
 print('matched',len(output),'max chars',max(map(len,output.values())))
if __name__=='__main__':
 if '--extract' in sys.argv:load_original()
 subtitles()
