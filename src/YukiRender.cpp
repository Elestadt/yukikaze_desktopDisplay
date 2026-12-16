// Yukikaze / compact skeletal mesh renderer. Single owner, called on the UI thread.
#include <windows.h>
#include <algorithm>
#include <vector>
#include <cstring>
#include <cmath>
#include <cstdint>
#include <immintrin.h>
using namespace std;
#define API extern "C" __declspec(dllexport)
using U=uint32_t;
struct R {
 const unsigned char *p; size_t n;
 template<class T>T get(){if(n<sizeof(T))throw 1;T a;memcpy(&a,p,sizeof(T));p+=sizeof(T);n-=sizeof(T);return a;}
 int count(int mx){auto a=get<U>();if(a>(U)mx)throw 1;return (int)a;}
 template<class T>vector<T> vec(size_t k){if(k>n/sizeof(T))throw 1;vector<T> x(k);memcpy(x.data(),p,k*sizeof(T));n-=k*sizeof(T);p+=k*sizeof(T);return x;}
};
struct Texture {int w,h;vector<U> pixels;};
struct UV{float u,v;};
struct Pt{short x,y;};
struct G{int tex,blend;vector<int> masks;vector<UV> uv;vector<unsigned short> tri;};
struct Piece{int id;float alpha;vector<Pt> xy;};
struct Clip{vector<G> gs;vector<vector<Piece>> frames;float secs,cx,cy,span;};
struct V{float x,y,u,v;};
static vector<Texture> atlas;
static Clip clip;
static vector<U> mask,hi;
static vector<V> verts;
API int Atlas(const unsigned char *data,int len){
 try{
  R r{data,size_t(len)};int count=r.count(32);if(!count)return 0;
  vector<Texture> textures(count);
  for(auto &t:textures){t.w=r.count(8192);t.h=r.count(8192);if(t.w<2||t.h<2)throw 1;t.pixels=r.vec<U>(size_t(t.w)*t.h);}
  atlas.swap(textures);return count;
 }catch(...){return 0;}
}
API int Motion(const unsigned char *data,int len){
 try{
  R r{data,size_t(len)};if(r.get<U>()!=0x314b5559 ||atlas.empty())throw 1;
  int n=r.count(8192),nf=r.count(9000);Clip a;
  a.secs=r.get<float>();a.cx=r.get<float>();a.cy=r.get<float>();a.span=r.get<float>();
  if(!(a.secs>0&&a.secs<=120&&a.span>0&&isfinite(a.cx+a.cy+a.span))||!n||!nf)throw 1;
  a.gs.resize(n);
  for(G &g:a.gs){
   g.tex=r.count(int(atlas.size())-1);int nv=r.count(64000),ni=r.count(400000);if(ni%3)throw 1;
   g.blend=r.count(3);int masks=r.count(64);while(masks--)g.masks.push_back(r.count(n-1));
   g.uv=r.vec<UV>(nv);g.tri=r.vec<unsigned short>(ni);
   for(auto id:g.tri)if(id>=nv)throw 1;
  }
  a.frames.resize(nf);
  for(auto &frame:a.frames){
   frame.resize(r.count(8192));
   for(auto &part:frame){
    part.id=r.count(n-1);part.alpha=r.get<float>();
    part.xy=r.vec<Pt>(a.gs[part.id].uv.size());
   }
  }
  if(r.n)throw 1;
  clip=move(a);return nf;
 }catch(...){return 0;}
}
static inline __m128 unpack(U a){return _mm_cvtepi32_ps(_mm_cvtepu8_epi32(_mm_cvtsi32_si128(a)));}
static inline U pack(__m128 x){
 __m128i v=_mm_cvtps_epi32(x);v=_mm_packs_epi32(v,v);
 return (U)_mm_cvtsi128_si32(_mm_packus_epi16(v,v));
}
static inline __m128 lerp(__m128 a,__m128 b,float k){return _mm_add_ps(a,_mm_mul_ps(_mm_sub_ps(b,a),_mm_set1_ps(k)));}
static inline __m128 sampleAt(const Texture &t,float u,float v){
 u=min(float(t.w-1),max(0.f,u));v=min(float(t.h-1),max(0.f,v));
 int x=min(int(u),t.w-2),y=min(int(v),t.h-2);const U* p=t.pixels.data()+y*t.w+x;
 return lerp(lerp(unpack(p[0]),unpack(p[1]),u-x),lerp(unpack(p[t.w]),unpack(p[t.w+1]),u-x),v-y);
}
static inline __m128 alpha(__m128 c){return _mm_mul_ps(_mm_shuffle_ps(c,c,255),_mm_set1_ps(1.f/255.f));}
static void renderPiece(const Piece& part,int w,U* dest,const U* stencil,bool isMask){
 auto &g=clip.gs[part.id]; auto &t=atlas[g.tex];int mode=isMask?0:g.blend;
 float sc=w/clip.span;
 verts.resize(part.xy.size());
 for(size_t i=0;i<part.xy.size();i++){
  auto p=part.xy[i];auto uv=g.uv[i];
  verts[i]={(p.x-clip.cx)*sc+w*.5f-.5f,(clip.cy-p.y)*sc+w*.5f-.5f,uv.u*t.w-.5f,uv.v*t.h-.5f};
 }
 for(size_t j=0;j<g.tri.size();j+=3){
  V a=verts[g.tri[j]],b=verts[g.tri[j+1]],c=verts[g.tri[j+2]];
  if(b.y<a.y)swap(a,b);
  if(c.y<a.y)swap(a,c);
  if(c.y<b.y)swap(b,c);
  int y0=max(0,(int)ceilf(a.y)),y1=min(w,(int)ceilf(c.y));
  if(y0>=y1||c.y-a.y<1.e-5f)continue;
  float bx=b.x-a.x,by=b.y-a.y,cx=c.x-a.x,cy=c.y-a.y,det=bx*cy-cx*by;
  if(abs(det)<.0001f)continue;
  float ux=((b.u-a.u)*cy-(c.u-a.u)*by)/det,uy=((c.u-a.u)*bx-(b.u-a.u)*cx)/det;
  float vx=((b.v-a.v)*cy-(c.v-a.v)*by)/det,vy=((c.v-a.v)*bx-(b.v-a.v)*cx)/det;
  float k=cx/cy,k1=by?bx/by:0,k2=c.y>b.y?(c.x-b.x)/(c.y-b.y):0;
  for(int y=y0;y<y1;y++){
   float xa=a.x+(y-a.y)*k,xb=y<b.y?a.x+(y-a.y)*k1:b.x+(y-b.y)*k2;
   int left=max(0,int(ceilf(min(xa,xb)))),right=min(w,int(ceilf(max(xa,xb))));
   float u=a.u+(left-a.x)*ux+(y-a.y)*uy,v=a.v+(left-a.x)*vx+(y-a.y)*vy;
   for(int x=left;x<right;x++,u+=ux,v+=vx){
    const int i=y*w+x;float opacity=part.alpha;
    if(stencil)opacity*=float(stencil[i]>>24)/255.f;
    if(opacity<.001f)continue;
    __m128 s=_mm_mul_ps(sampleAt(t,u,v),_mm_set1_ps(opacity));
    __m128 d=unpack(dest[i]);
    __m128 blend=_mm_sub_ps(d,_mm_mul_ps(d,alpha(s)));
    if(mode==2)s=_mm_mul_ps(_mm_mul_ps(s,d),_mm_set1_ps(1.f/255.f));
    if(mode==1)blend=d;
    dest[i]=pack(_mm_add_ps(s,blend));
   }
  }
 }
}
API int Paint(int frame,int width,int aa,U* out){
 try{
  if(!out||frame<0||frame>=(int)clip.frames.size()||width<32||width>2048||(aa!=1&&aa!=2))return 0;
  int w=width*aa;
  if(aa>1)hi.resize(w*w);
  U* dst=aa>1?hi.data():out;memset(dst,0,w*w*sizeof(U));
  auto &list=clip.frames[frame];
  for(auto &part:list){
   G& g=clip.gs[part.id];if(g.tex>=(int)atlas.size())return 0;
   if(g.masks.empty())renderPiece(part,w,dst,nullptr,false);
   else{
    mask.assign(w*w,0);
    for(int which:g.masks)for(auto &src:list)if(src.id==which&&clip.gs[which].tex<(int)atlas.size())renderPiece(src,w,mask.data(),nullptr,true);
    renderPiece(part,w,dst,mask.data(),false);
   }
  }
  if(aa==2)for(int j=0;j<width;j++)for(int i=0;i<width;i++){
    const U* p=dst+2*(j*w+i);
    out[j*width+i]=pack(_mm_mul_ps(_mm_set1_ps(.25f),_mm_add_ps(_mm_add_ps(unpack(p[0]),unpack(p[1])),_mm_add_ps(unpack(p[w]),unpack(p[w+1])))));
  }
  return 1;
 }catch(...){return 0;}
}


// Query only on press. Test the visible triangle and sampled atlas opacity,
// so moving accessories and overlapping hands follow the actual painted pose.
static float hitAlpha(const Piece& part, float px, float py) {
 const auto &g=clip.gs[part.id];
 if(g.tex>=(int)atlas.size())return 0;
 const auto &t=atlas[g.tex];
 for(size_t i=0;i<g.tri.size();i+=3){
  auto a=g.tri[i],b=g.tri[i+1],c=g.tri[i+2];
  Pt A=part.xy[a],B=part.xy[b],C=part.xy[c];
  if(px<min(A.x,min(B.x,C.x))||px>max(A.x,max(B.x,C.x))||
     py<min(A.y,min(B.y,C.y))||py>max(A.y,max(B.y,C.y)))continue;
  float bx=B.x-A.x,by=B.y-A.y,cx=C.x-A.x,cy=C.y-A.y;
  float det=bx*cy-by*cx;
  if(abs(det)<.0001f)continue;
  float v=((px-A.x)*cy-(py-A.y)*cx)/det;
  float w=(bx*(py-A.y)-by*(px-A.x))/det, u=1.f-v-w;
  if(min(u,min(v,w))<-.0001f)continue;
  float x=(u*g.uv[a].u+v*g.uv[b].u+w*g.uv[c].u)*t.w-.5f;
  float y=(u*g.uv[a].v+v*g.uv[b].v+w*g.uv[c].v)*t.h-.5f;
  return _mm_cvtss_f32(alpha(sampleAt(t,x,y)))*part.alpha;
 }
 return 0;
}
API int Pick(int frame,float x,float y){
 if(frame<0||frame>=(int)clip.frames.size()||!(x>=0&&x<=1&&y>=0&&y<=1))return -1;
 const auto &parts=clip.frames[frame];
 float px=clip.cx+(x-.5f)*clip.span,py=clip.cy+(.5f-y)*clip.span;
 for(auto it=parts.rbegin();it!=parts.rend();++it){
  const auto &g=clip.gs[it->id];
  if(g.blend||it->alpha<.12f)continue;
  float opacity=hitAlpha(*it,px,py);
  if(opacity<.12f)continue;
  if(!g.masks.empty()){
   float coverage=0;
   for(int id:g.masks)for(auto &maskPart:parts)if(maskPart.id==id)
      coverage+=hitAlpha(maskPart,px,py)*(1-coverage);
   if(opacity*coverage<.12f)continue;
  }
  return it->id;
 }
 return -1;
}
// Make only the transparent background of this layered window selectable.
// Alpha 1 is kept separate from the model and is removed by the next Paint.
API void PadBlank(U *out,int width){
 if(!out||width<32||width>2048)return;
 for(int i=0;i<width*width;i++)if(!out[i])out[i]=0x01000000;
}
