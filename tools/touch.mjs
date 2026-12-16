// Contact points are baked with the pose. One record contains a head rectangle
// and a 12-point face contour in canvas coordinates, using signed Q13 values.
const points=12;
export function contactMap(key,frames,cx,cy,span,unit) {
 const live=key.startsWith('live_'),red=key=='live_xuefeng_3';
 const faceID=live?(red?'ArtMesh39':'face_base'):'face';
 const ears=live?(red?['ArtMesh16','ArtMesh17']:['D_HAIR_SIDE_11','D_HAIR_SIDE_12']):['ear_L','ear_R'];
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