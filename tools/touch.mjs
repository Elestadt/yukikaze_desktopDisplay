// Contact points are baked with the pose. One record contains a head rectangle
// and a 12-point face contour in canvas coordinates, using signed Q13 values.
const points=12;
// Use the model's own brow/cheek/chin vertices; IDs and topology vary
// even between two costumes from the same character.
const base73=[10,52,53,51,49,45,39,68,2,67,20,16];
const base72=[9,51,52,50,48,44,38,67,70,66,19,15];
const z23=['face_base',73,base73,['D_FACE_05','D_FACE_14']];
export const fleet={
 live_lafei:     ['face_base',73,base73,['D_HAIR_BACK_06','D_HAIR_BACK_07']],
 live_lafei_4:   ['lian',78,[2,69,66,72,73,23,19,17,14,11,9,6],['youer2','zuoer2']],
 live_biaoqiang: ['face_base',73,base73,['D_HAIR_BACK_10','D_BODY_39']],
 live_biaoqiang_3:['lian',119,[26,77,79,82,7,10,13,14,16,19,21,23],['houfa','fashi']],
 live_lingbo:    ['face_base',72,base72,['D_HAIR_BACK_02','D_HAIR_BACK_03']],
 live_lingbo_10: ['ArtMesh76',100,[0,66,73,72,29,25,22,19,14,10,6,3],['ArtMesh235','ArtMesh226']],
 live_mingshi:   ['face_base',72,base72,['D_HAIR_BACK_01','D_HAIR_BACK_02','D_HAIR_BACK_00']],
 live_z23:z23,live_z23_hx:z23
};

// 2 ornament, 3 main lines, 4 hair, 5 ordinary touch. Empty tags use
// the moving head/face contour, just like the two original Live2D models.
export function fleetRole(key,id){
 switch(key){
  case 'live_lafei':
   if(id==='D_HAIR_BACK_09')return 2;
   if(/^(body|leg_[LR]|D_BODY_(13|19|2[0-4]|29|3[4-6]|39))$/.test(id))return 3;
   if(/^D_FACE_0[2-5]$/.test(id))return 4;
   break;
  case 'live_lafei_4':
   if(/faHDJ|lingdang|^tougu$|fagu/.test(id))return 2;
   if(/tui|xie|^yifu\d?$|^shan(mian|ba)|^.{3}shudai/.test(id))return 3;
   if(/liuhai|houfa|mawei|^(you|zuo)(fa|er)/.test(id))return 4;
   if(/shou|^(you|zuo)(xia)?bi|xiudai|^bozi/.test(id))return 5;
   break;
  case 'live_biaoqiang':
   if(id==='D_BODY_39')return 2;
   if(/^(body|leg_[LR]|D_BODY_(19|2[0-3]|28|29|3[0-6]|72))$/.test(id))return 3;
   break;
  case 'live_biaoqiang_3':
   if(id==='fashi')return 2;
   if(/tui|^BODY2$|qunzou|hudiejie|hdj/.test(id))return 3;
   if(/liuhai|cefa|houfa|hounao|erduo/.test(id))return 4;
   if(/shou|(xia|shang)bi|^lan|^bozi$|^gai$|^bei$/.test(id))return 5;
   break;
  case 'live_lingbo':
   if(id==='D_HAIR_BACK_02'||id==='D_HAIR_BACK_03')return 7;
   if(id==='D_BODY_07')return 2;
   if(/^(body|leg_[LR]|D_BODY_(09|1[0-2]))$/.test(id))return 3;
   break;
  case 'live_lingbo_10': {
   const i=Number(id.slice(7));
   if(i===235||i===226)return 7;
   if(i===16||i>=223&&i<=240||i>=7&&i<=12)return 2;
   if(i>=101&&i<=174||[254,255,256,257,258,259,284,429,435,437,438,556].includes(i))return 3;
   if(i>=15&&i<=27||i===204||i===205||i>=481&&i<=530)return 4;
   if(i>=199&&i<=203)return 5;
   break;
  }
  case 'live_mingshi':
   if(id==='D_HAIR_BACK_00'||id==='D_BODY_15')return 2;
   if(id==='D_HAIR_SIDE_10')return 6; // the hairpin and side lock share a mesh
   if(/^(leg_[LR]|D_BODY_(0[4-7]|12))$/.test(id))return 3;
   break;
  case 'live_z23':case 'live_z23_hx':
   // Beret, white bow and side clip share the same interaction in both versions.
   if(/^D_FACE_(09|1[3-5])$/.test(id))return 2;
   if(/^(body|leg_[LR]|D_BODY_(19|2[3-9]|3[01]|53))$/.test(id))return 3;
   if(/^D_FACE_(0[125-9]|1[0-9])$/.test(id))return 4;
   if(id==='body_T')return 5;
   break;
 }
 if(/^D_HAIR_|^face_ear/.test(id))return 4;
 if(/^arm_|^D_BODY_|^bodyH$|^body_neck$/.test(id))return 5;
 return 0;
}
export function contactMap(key,frames,cx,cy,span,unit) {
 const live=key.startsWith('live_'),red=key=='live_xuefeng_3';
 const cfg=fleet[key];
 const faceID=cfg?cfg[0]:live?(red?'ArtMesh39':'face_base'):'face';
 const ears=cfg?cfg[3]:live?(red?['ArtMesh16','ArtMesh17']:['D_HAIR_SIDE_11','D_HAIR_SIDE_12']):['ear_L','ear_R'];
 const buf=Buffer.alloc(frames.length*(4+points*2)*2);
 for(const [i,seq] of frames.entries()){
  const part=seq.find(z=>z.label==faceID);
  if(!part)continue; // invisible during the first frames of one entrance
  const coords=p=>Array.from({length:p.xy.length/2},(_,j)=>[
    .5+(Math.round(p.xy[j*2]*unit)-cx)/span,
    .5+(cy-Math.round(p.xy[j*2+1]*unit))/span]);
  const a=coords(part);
  let outline;
  if(!live){
   // Spine's face quad includes the scalp. Trace eyes, cheeks and chin in
   // local coordinates so the contour follows tilt, translation and mirroring.
   if(a.length!=4)throw Error('Unknown face geometry '+key);
   const at=(u,v)=>a[1].map((x,j)=>x+u*(a[2][j]-x)+v*(a[0][j]-x));
   outline=[[.30,.62],[.45,.605],[.61,.69],[.75,.63],[.92,.62],[.956,.745],
            [.92,.89],[.84,.955],[.64,.993],[.45,.957],[.34,.895],[.294,.765]]
            .map(([u,v])=>at(u,v));
  }else if(cfg){
   if(a.length!==cfg[1])throw Error('Unknown face geometry '+key);
   outline=cfg[2].map(j=>a[j]);
  }else{
   // These vertices lie on the two different Cubism cheek and brow meshes.
   if(a.length!=(red?68:73))throw Error('Unknown Live2D geometry '+key);
   const mid=(l,r,t=.5)=>a[l].map((x,j)=>x+(a[r][j]-x)*t);
   outline=red?[a[29],mid(29,65),a[65],mid(65,52,.65),a[52],a[20],a[17],a[14],a[11],a[4],a[7],a[32]]
              :[a[10],a[54],a[55],a[61],a[49],a[45],a[39],a[68],a[2],a[67],a[20],a[16]];
  }
  const outer=a.concat(seq.filter(z=>ears.includes(z.label)).flatMap(coords));
  const xs=outer.map(p=>p[0]),ys=outer.map(p=>p[1]);
  const margin=(Math.max(...xs)-Math.min(...xs))*(live?.25:.35);
  const fields=[Math.min(...xs)-margin,Math.min(...ys)-margin*.33,
                Math.max(...xs)+margin,Math.max(...ys)+margin*.14,...outline.flat()];
  if(fields.length!==4+points*2||!fields.every(Number.isFinite))throw Error('Invalid contour '+key);
  fields.forEach((v,j)=>buf.writeInt16LE(Math.round(v*8192),2*(i*fields.length+j)));
 }
 return buf.toString('base64');
}
