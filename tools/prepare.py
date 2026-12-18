from pathlib import Path
import struct,sys,os,zlib,json,warnings
import numpy as np
sys.path.insert(0,'packages')
import UnityPy
from PIL import Image
warnings.simplefilter('ignore',category=UserWarning)
UnityPy.config.FALLBACK_UNITY_VERSION='2022.3.45f1'

def textures(path,out):
    files=sorted(path.glob('*.png'))
    with (out/'atlas.bin').open('wb') as dst:
        dst.write(struct.pack('<I',len(files)))
        for fp in files:
            pix=np.array(Image.open(fp).convert('RGBA'))[:,:, [2,1,0,3]].copy()
            pix[:,:,:3]=(pix[:,:,:3].astype('uint16')*pix[:,:,3:4]+127)//255
            dst.write(struct.pack('<II',pix.shape[1],pix.shape[0]))
            dst.write(pix.tobytes())
def curves(anim,paths):
    m=anim.m_MuscleClip
    raw=m.m_Clip.data
    names=[paths.get(b.path,'') for b in anim.m_ClipBindingConstant.genericBindings]
    assert not raw.m_DenseClip.m_CurveCount
    stream=raw.m_StreamedClip
    tracks=[[] for i in range(stream.curveCount)]
    data=np.array(stream.data,'<u4').tobytes()
    i=0
    while i<len(data):
        t,n=struct.unpack_from('<fI',data,i);i+=8
        for j in range(n):
            idx,a,b,c,d=struct.unpack_from('<Iffff',data,i);i+=20
            if t<1e6:tracks[idx].append([max(-1.0,t),a,b,c,d])
    for x in raw.m_ConstantClip.data: tracks.append([[0,0,0,0,x]])
    assert len(names)==len(tracks)
    return dict(duration=m.m_StopTime,tracks={nm[11:]:tr for nm,tr in zip(names,tracks) if nm.startswith('Parameters/') and tr})
def prepare(kind,models):
    for name in models:
        path=Path('source',kind,name)
        key=('live_' if kind=='live2d' else '')+path.name
        dst=Path('app/models',key);dst.mkdir(parents=True,exist_ok=True)
        textures(path,dst)
        if kind=='char':continue
        env=UnityPy.load((path/'model.bundle').read_bytes())
        parts=[ob.read().m_Name for ob in env.objects if ob.type.name=='GameObject']
        paths={zlib.crc32(i.encode()):i for name in parts for i in ('Parameters/'+name,'Parts/'+name)}
        actions={}
        for ob in env.objects:
            if ob.type.name=='MonoBehaviour' and ob.byte_size>50000:
                data=ob.get_raw_data()
                k=data.find(b'MOC3')
                if k>=4:
                    size=struct.unpack_from('<I',data,k-4)[0]
                    (path/'rig.moc3').write_bytes(data[k:k+size])
            if ob.type.name=='AnimationClip':
                ob1=ob.read()
                actions[ob1.m_Name]=curves(ob1,paths)
        (path/'motions.json').write_text(json.dumps(actions,separators=(',',':'),allow_nan=False),'utf-8')
        print(key,len(actions),flush=True)

if __name__=='__main__':
    from fleet import MODELS
    if '--fleet-only' not in sys.argv:
        prepare('char',['xuefeng','xuefeng_2','xuefeng_3','xuefeng_h'])
        prepare('live2d',['xuefeng','xuefeng_3'])
    prepare('live2d',MODELS)
