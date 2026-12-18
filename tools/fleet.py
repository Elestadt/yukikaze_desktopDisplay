"""Read the selected Live2D models and their voice bundles from local MuMu."""
from pathlib import Path
import argparse, json, re, io, zipfile, subprocess, wave
from native_text import FS, d, row, readfield, word, leb, getU

# (ship group, skin_words record, outfit index). File suffixes are NOT outfit indices.
SKINS = {
    'lafei': (10117,101170,0), 'lafei_4': (10117,101173,3),
    'biaoqiang': (20121,201210,0), 'biaoqiang_3': (20121,201212,2),
    'lingbo': (30105,301050,0), 'lingbo_10': (30105,331051,11),
    'mingshi': (31201,312010,0),
    'z23': (40123,401230,0)
}
# HX is a second rendering of the original outfit, with the same voice record.
MODELS = {**SKINS, 'z23_hx': SKINS['z23']}
GROUPS = {g:key for key,(g,_,v) in SKINS.items() if v==0}
BASE='media/0/Android/data/com.bilibili.blhx.huawei/files/AssetBundles/'
SUFFIX={'daily':'','battle':'-battle','gift':'-gift'}
WORDS=Path('source/original/live_words.json')

# The initial client ships some cues inside its APK. Read only the ZIP
# directory and the requested entries without copying the entire APK.
class VdiFile(io.RawIOBase):
    def __init__(self,fs,inode):
        self.fs=fs
        self.length=fs.size(inode)
        self.pos=0
        self.chunks=[(a*fs.bs,(a+b)*fs.bs,c*fs.bs) for a,b,c in fs.extents(fs.inode(inode)[40:100])]
    def seekable(self):return True
    def readable(self):return True
    def tell(self):return self.pos
    def seek(self,n,whence=0):
        j=(0,self.pos,self.length)[whence]+n
        if j<0:raise OSError('Negative read position')
        self.pos=j
        return j
    def read(self,n=-1):
        i=self.pos
        j=min(self.length,i+n if n>=0 else self.length)
        if i>=j:return b''
        self.pos=j
        out=bytearray(j-i)
        for start,end,baseaddr in self.chunks:
            s,t=max(i,start),min(j,end)
            if t>s:out[s-i:t-i]=self.fs.read(baseaddr+s-start,t-s)
        return bytes(out)

def base_apk(fs):
    for name,folder in fs.ls('app').items():
        if not name.startswith('~~'):continue
        for package,index in fs.ls(folder).items():
            if package.startswith('com.bilibili.blhx.huawei-'):
                return zipfile.ZipFile(VdiFile(fs,fs.ls(index)['base.apk']))
    raise FileNotFoundError('Missing local client base.apk')

def support_lines(db,record):
    # The nested battle-assist list precedes the ordinary 32 string fields.
    index=db.index(word('id')+bytes([3])+leb(record))
    j=db.rindex(word('couple_encourage'),0,index)+len(word('couple_encourage'))
    lines=[]
    while db[j:j+3]!=b'\x01\x20\x00':
        assert db[j:j+5]==bytes.fromhex('0100050000'),(record,j)
        _,j=readfield(db,j+5)
        line,j=readfield(db,j)
        flag,j=readfield(db,j)
        if flag==0:lines.append(line)
        assert db[j:j+2]==b'\x01\x00'
        count,j=getU(db,j+2)
        assert db[j]==0
        j+=1
        for _ in range(count-1):_,j=readfield(db,j)
    return lines

def extract(only=None):
    import UnityPy,warnings
    warnings.filterwarnings('ignore',category=UserWarning)
    UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.45f1'
    fs=FS(d)
    db=fs.get(BASE+'sharecfgdata/ship_skin_words')
    texts=json.loads(WORDS.read_text('utf8')) if only and WORDS.exists() else {}
    for name,(group,record,variant) in SKINS.items():
        if only and group!=only:continue
        fields=row(db,record)
        if not variant:fields['support']=support_lines(db,record)
        texts[name]=fields
    for name,(group,record,_) in MODELS.items():
        if only and group!=only:continue
        dest=Path('source/live2d',name)
        dest.mkdir(parents=True,exist_ok=True)
        bundle=fs.get(BASE+'live2d/'+name)
        (dest/'model.bundle').write_bytes(bundle)
        env=UnityPy.load(bundle)
        for obj in env.objects:
            if obj.type.name=='Texture2D':
                texture=obj.read()
                assert re.fullmatch(r'texture_[0-9]+',texture.m_Name)
                texture.image.save(dest/(texture.m_Name+'.png'))
            if obj.type.name=='TextAsset':
                blob=obj.read()
                if blob.m_Name.lower()==name+'.physics3':
                    (dest/(name+'.physics3')).write_bytes(blob.m_Script.encode('utf8','surrogateescape'))
        print(name,record,len(bundle),flush=True)
    WORDS.parent.mkdir(parents=True,exist_ok=True)
    WORDS.write_text(json.dumps(texts,ensure_ascii=False,indent=1),'utf8')
    cues=Path('source/cue')
    cues.mkdir(parents=True,exist_ok=True)
    files=fs.ls(BASE+'cue')
    for group in GROUPS:
        if only and group!=only:continue
        for suffix in SUFFIX.values():
            key='cv-'+str(group)+suffix
            file=key+'.b'
            if file in files:raw=fs.get(files[file])
            else:
                with base_apk(fs) as apk:raw=apk.read('assets/AssetBundles/cue/'+file)
            if raw[:4]!=b'@UTF':raise ValueError(file)
            (cues/(key+'.acb')).write_bytes(raw)
            print(file,len(raw),flush=True)

def caption(text):
    for code,name in {2:'吹雪',6:'绫波',71:'比叡',98:'明石',408:'Z23',409:'Z25'}.items():
        text=text.replace('{namecode:'+str(code)+'}',name)
    text=' '.join(text.splitlines()).strip()
    if not text or re.search(r'[{}|\t]',text):raise ValueError(text)
    return text

def voices(only=None):
    import numpy as np
    native=json.loads(WORDS.read_text('utf8'))
    labels={}
    for line in Path('app/voices.tsv').read_text('utf8').splitlines():
        token,_,kind,_,label,outfit=line.split('\t')
        if outfit=='0' and not token.startswith('main_'):labels[token]=(label,kind)
    fields=dict(touch_1='touch',touch_2='touch2',touch_head='headtouch',
                present_like='gift_prefer',get='unlock',task='mission',
                mvp='win_mvp',hp='hp_warning',warcry='battle')
    cli='tools/vgmstream/vgmstream-cli.exe'
    for group,key in GROUPS.items():
        if only and group!=only:continue
        dest=Path('app/voice',key)
        dest.mkdir(parents=True,exist_ok=True)
        wanted={}
        for name,(gid,record,variant) in SKINS.items():
            if gid!=group:continue
            r=native[name]
            assert r['id']==record
            for token,(label,kind) in labels.items():
                text=r[fields.get(token,token)]
                if text:wanted[token+('_'+str(variant) if variant else '')]=(label,kind,variant,caption(text))
            for i,text in enumerate(r['main'].split('|'),1):
                if text.strip():wanted['main_'+str(i)+('_'+str(variant) if variant else '')]=('主界面 · '+str(i),'daily',variant,caption(text))
            for i,text in enumerate(r.get('support',[]),1):
                wanted['link'+str(i)]=('协同出击 · '+str(i),'battle',0,caption(text))
        if key=='z23':
            # The daily bundle includes the spoken title outside ship_skin_words.
            wanted['extra']=('游戏标题','daily',0,'碧蓝航线')
        rows,subtitles=[],[]
        for kind,suffix in SUFFIX.items():
            cue=str(Path('source/cue','cv-'+str(group)+suffix+'.acb'))
            metadata=subprocess.check_output([cli,'-m','-s','1','-S','0',cue],encoding='utf8')
            for entry,token in re.findall(r'(?:stream index: (\d+)\s+)?stream name: (\w+)',metadata):
                if token not in wanted or wanted[token][1]!=kind:continue
                label,_,variant,text=wanted.pop(token)
                wav=dest/(token+'.wav')
                subprocess.run([cli,'-s',entry or '1','-o',str(wav),cue],stdout=subprocess.DEVNULL,check=True)
                with wave.open(str(wav)) as w:
                    assert w.getnchannels()==1 and w.getsampwidth()==2
                    data=np.frombuffer(w.readframes(-1),'<i2').astype(float)
                    ms=round(len(data)*1000/w.getframerate())
                    assert data.std()>100 and ms>280 and np.diff(data).std()<data.std()*1.25,(token,ms)
                rows.append('\t'.join([token,wav.name,kind,str(ms),label,str(variant)]))
                subtitles.append(token+'\t'+text)
        # The Z25 support subtitle exists in the current data but has no audio.
        if key=='z23' and 'link1' in wanted:
            print('Z23 link1: no recording in the local battle bundle, omitted')
            del wanted['link1']
        if wanted:raise ValueError((key,'missing cues',list(wanted)))
        for filename,items in [('voices',rows),('captions',subtitles)]:
            (dest/(filename+'.tsv')).write_bytes(('\n'.join(items)+'\n').encode('utf8'))
        print(key,len(rows),'matched voice lines',flush=True)

def covers(only=None):
    from check import load,render
    for name,(group,_,_) in MODELS.items():
        if only and group!=only:continue
        path=Path('app/models','live_'+name)
        load(path/'atlas.bin','Atlas')
        load(path/'idle.yka','Motion')
        render(0,480,2).save(path/'cover.png')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--group',type=int,choices=sorted(GROUPS))
    for action in ('extract','voices','covers'):
        parser.add_argument('--'+action,action='store_true')
    args=parser.parse_args()
    if args.extract:extract(args.group)
    if args.voices:voices(args.group)
    if args.covers:covers(args.group)
