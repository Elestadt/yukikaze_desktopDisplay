import {contactMap,fleet,fleetRole} from './touch.mjs';
const fleetOnly=process.argv.includes('--fleet-only');
const partsOnly=process.argv.includes('--parts-only');
const touchOnly=process.argv.includes('--touch-only');
const which=process.argv.slice(2).find(a=>!a.startsWith('--'));
import * as sp from '@esotericsoftware/spine-core';
import fs from 'node:fs';
import {createRequire} from 'node:module';
const core=Function("require","__dirname","__filename",fs.readFileSync('tools/live2dcubismcore.min.js','utf8')+';return Live2DCubismCore;')(createRequire(import.meta.url),process.cwd()+'/tools',process.cwd()+'/tools/live2dcubismcore.min.js');
await new Promise(ok=>setTimeout(ok,200));
function liveModel(k){
 let path='source/live2d/'+k;
 let data=fs.readFileSync(path+'/rig.moc3');
 let moc=core.Moc.fromArrayBuffer(data.buffer.slice(data.byteOffset,data.byteOffset+data.byteLength));
 let model=core.Model.fromMoc(moc)
 let motions=JSON.parse(fs.readFileSync(path+'/motions.json','utf8'));
 return {moc,model,motions};
}
function loadModel(key){
 const path='source/char/'+key+'/'+key;
 let atlas=new sp.TextureAtlas(fs.readFileSync(path+'.atlas','utf-8'));
 let bin=new sp.SkeletonBinary(new sp.AtlasAttachmentLoader(atlas));
 let data=bin.readSkeletonData(new Uint8Array(fs.readFileSync(path+'.skel')));
 let sk=new sp.Skeleton(data);
 return {atlas,data,sk};
}

const FPS=30;
let contacts=[],parts=[];
// Metadata only: each byte matches the renderer mesh ID for that clip.
function role(key,label){
 if(fleet[key])return fleetRole(key,label);
 if(key==='live_xuefeng'){
  if(label==='D_HAIR_SIDE_10')return 2;
  if(/^(body|leg_[LR]|D_BODY_1[5689])$/.test(label))return 3;
  return 0;
 }
 if(key==='live_xuefeng_3'){
  if(label==='ArtMesh12'||label==='hdjyy')return 2;
  if(/^ArtMesh(10|43|56|57|62|73|74|75|76|104|105|126|127|170|171|172|173|174|175|176|177)$/.test(label))return 3;
  return 0;
 }
 if(/^(weapon|jianzhuang|yulei)(_[RL])?$/.test(label))return 1;
 if(/^(fadai_F|hat|fashi|hua)$/.test(label))return 2;
 if(/^(body|body_t[123]|qunzi|yaodai|dress_B|leg_.*)$/.test(label))return 3;
 return 0;
}
function roleMap(key,geo,frames){
 const tags=Buffer.alloc(geo.length);
 const assigned=new Set();
 for(const parts of frames)for(const {id,label} of parts){
  const tag=role(key,label);
  if(assigned.has(id)&&tags[id]!==tag)throw Error('Conflicting region: '+key+' '+label);
  tags[id]=tag;assigned.add(id);
 }
 return tags.toString('base64');
}
function finishContacts(key){
 if(!parts.length)throw Error('No region data');
 fs.writeFileSync('app/models/'+key+'/parts.tsv',parts.join('\n')+'\n');
 parts=[];
 if(partsOnly)return;
 if(!contacts.length)throw Error('No contact data');
 fs.writeFileSync('app/models/'+key+'/touch.tsv',contacts.join('\n')+'\n');
 contacts=[];
}
function saveClip(key,action,duration,geo,frames,unit,reference){
 if(!/^\w+$/.test(action)||!frames.length) throw Error(action);
 let x0=Infinity,y0=Infinity,x1=-Infinity,y1=-Infinity;
 let blocks=[],offset=0, buf=Buffer.alloc(1048576);
 function space(n){if(offset+n>buf.length){blocks.push(buf.subarray(0,offset));offset=0;buf=Buffer.alloc(1048576)}}
 function u(i){space(4);buf.writeUInt32LE(i,offset);offset+=4}
 function f(x){space(4);buf.writeFloatLE(x,offset);offset+=4}
 function s(x){space(2);buf.writeInt16LE(x,offset);offset+=2}
 u(0x314b5559);u(geo.length);u(frames.length);f(duration);f(0);f(0);f(0);
 for(let g of geo){
  u(g.tex);u(g.uv.length/2);u(g.tri.length);u(g.mode);u(g.masks.length);
  for(let id of g.masks)u(id);
  for(let val of g.uv)f(val);
  for(let id of g.tri)s(id);
 }
 for(let seq of frames){
  u(seq.length);
  for(let {id,xy,alpha} of seq){
   u(id);f(alpha);
   if(geo[id].uv.length!=xy.length)throw Error('mesh mismatch');
   for(let i=0;i<xy.length;i+=2){
    const x=Math.round(xy[i]*unit),y=Math.round(xy[i+1]*unit);
    if(!Number.isFinite(x+y))throw Error('invalid xy');
    s(x);s(y);
    if(alpha>.015){ x0=Math.min(x0,x);x1=Math.max(x1,x);y0=Math.min(y0,y);y1=Math.max(y1,y); }
   }
  }
 }
 blocks.push(buf.subarray(0,offset));
 let data=Buffer.concat(blocks);
 let cx=(x0+x1)/2,cy=(y0+y1)/2,span=Math.max(x1-x0,y1-y0);
 if(!span||!Number.isFinite(span)) throw Error('empty '+action);
 const live=key.startsWith('live');
 let size=span*1.035;
 if(reference){
  if(live){[cx,cy,size]=reference;}
  else{
   size=Math.max(size,reference[2]);
   cx=Math.min(x0+size*.485,Math.max(x1-size*.485,reference[0]));
   cy=Math.min(y0+size*.485,Math.max(y1-size*.485,reference[1]));
  }
 }
 data.writeFloatLE(cx,16);data.writeFloatLE(cy,20);data.writeFloatLE(size,24);
 const clip='app/models/'+key+'/'+action+'.yka';
 if(touchOnly||partsOnly){
  if(!fs.readFileSync(clip).equals(data))throw Error('Pose mismatch: '+clip);
 }else fs.writeFileSync(clip,data);
 parts.push(action+'\t'+roleMap(key,geo,frames));
 if(!partsOnly)contacts.push(action+'\t'+contactMap(key,frames,cx,cy,size,unit));
 return [cx,cy,size]
}
function buildSpine(key) {
 let {data}=loadModel(key);
 const list=data.animations.slice().sort((a,b)=>Number(b.name=='normal')-Number(a.name=='normal'));
 let ref=null;
 for(const anim of list){
  const sk=new sp.Skeleton(data),state=new sp.AnimationState(new sp.AnimationStateData(data));
  let geom=[],dict=new Map(),frames=[],count=Math.max(1,Math.round(anim.duration*FPS)),dt=anim.duration/count;
  state.setAnimation(0,anim,false);
  for(let frame=0;frame<count;frame++){
   if(frame){state.update(dt);sk.update(dt)}
   state.apply(sk);sk.updateWorldTransform(frame?sp.Physics.update:sp.Physics.reset);
   let pieces=[];
   for(const slot of sk.drawOrder.appliedPose){
    const pose=slot.appliedPose,a=pose.attachment;
    if(!a||!slot.bone.active)continue;
    const isQuad=a instanceof sp.RegionAttachment;
    if(!isQuad&&!(a instanceof sp.MeshAttachment))continue;
    const alpha=pose.color.a*a.color.a*sk.color.a;
    if(alpha<=0)continue;
    const seq=a.sequence,id0=seq.resolveIndex(pose);
    let tag=a.sequence.id+'_'+id0;
    let id=dict.get(tag);
    if(id==null) {
     id=geom.length;dict.set(tag,id);
     geom.push({tex:0,mode:0,uv:seq.getUVs(id0),tri:isQuad?[0,1,2,2,3,0]:a.triangles,masks:[]})
    }
    let xy=new Float32Array(isQuad?8:a.worldVerticesLength);
    if(isQuad)a.computeWorldVertices(slot,a.getOffsets(pose),xy,0,2);
    else a.computeWorldVertices(sk,slot,0,xy.length,xy,0,2);
    pieces.push({id,alpha,xy,label:slot.data.name});
   }
   frames.push(pieces)
  }
  let area=saveClip(key,anim.name,anim.duration,geom,frames,32,ref);
  if(!ref)ref=area;
 }
 finishContacts(key);
 console.log(key,list.length,ref);
}
function valueAt(track,t) {
 let lo=0,hi=track.length;
 while(lo+1<hi){let k=(lo+hi)>>1;if(track[k][0]<=t)lo=k;else hi=k;}
 let [time,a,b,c,d]=track[lo],dt=Math.max(0,t-time);
 return ((a*dt+b)*dt+c)*dt+d;
}
// Large scrolling backdrops may travel far beyond the canvas in the intro.
// Omit only out-of-range geometry wholly outside the fixed idle viewport.
function outside(xy,unit,[cx,cy,span]){
 let l=Infinity,r=-Infinity,t=Infinity,b=-Infinity;
 for(let i=0;i<xy.length;i+=2){
  const x=xy[i]*unit,y=xy[i+1]*unit;
  l=Math.min(l,x);r=Math.max(r,x);t=Math.min(t,y);b=Math.max(b,y);
 }
 return (l<-32767||t<-32767||r>32767||b>32767) &&
   (l>cx+span/2||r<cx-span/2||t>cy+span/2||b<cy-span/2);
}
function buildLive(k){
 const {model,moc,motions}=liveModel(k),key='live_'+k;
 const unit=k==="xuefeng"?1024:fleet[key]?512:256;
 const d=model.drawables,p=model.parameters;
 // On a small desktop canvas an unbounded exit leaves no pixels to grab.
 // Ease the two farthest exits at the edge. Keep timing, poses and return.
 const slide=p.ids.indexOf(k==='lafei'?'PARAM_moveX':'PARAM_moveY');
 const geom=Array.from(d.ids,(_,i)=>({tex:d.textureIndices[i],mode:d.constantFlags[i]&3,
   uv:Array.from(d.vertexUvs[i],(v,j)=>j%2?1-v:v),tri:Array.from(d.indices[i]),masks:Array.from(d.masks[i])}));
 let ref=null;
 let actions=Object.keys(motions).sort((a,b)=>Number(b=='idle')-Number(a=='idle'));
 for(const action of actions) {
  const {duration,tracks}=motions[action],n=Math.round(duration*FPS),frames=[];
  const params=p.ids.map(id=>tracks[id]);
  for(let j=0;j<n;j++){
   let t=j*duration/n;
   for(let l=0;l<params.length;l++)p.values[l]=params[l]?valueAt(params[l],t):p.defaultValues[l];
   if(action==='touch_special'&&slide>=0&&(k==='lafei'||k==='biaoqiang')){
    const start=k==='lafei'?-7:-5;
    if(p.values[slide]<start)p.values[slide]=start+5*Math.tanh((p.values[slide]-start)/5);
   }
   model.update();
   let seq=[];
   for(let i=0;i<d.count;i++){
    if(d.opacities[i]<=.002)continue;
    if(ref&&fleet[key]&&outside(d.vertexPositions[i],unit,ref))continue;
    seq.push({label:d.ids[i],id:i,xy:new Float32Array(d.vertexPositions[i]),alpha:d.opacities[i]});
   }
   seq.sort((a,b)=>d.renderOrders[a.id]-d.renderOrders[b.id]);frames.push(seq);
  }
  let a=saveClip(key,action,duration,geom,frames,unit,ref);
  if(!ref)ref=a;
 }
 finishContacts(key);
 console.log(key,actions.length,ref);
 model.release();moc._release();
}
if(!fleetOnly){
 for(let k of ['xuefeng','xuefeng_2','xuefeng_3','xuefeng_h'])if(!which||which==k)buildSpine(k);
 for(let k of ['xuefeng','xuefeng_3'])if(!which||which=="live_"+k)buildLive(k);
}
for(const key of Object.keys(fleet))if(!which||key===which)buildLive(key.slice(5));
