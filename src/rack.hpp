#pragma once
#include <cstdint>
// Fixed storage per side. Controls change at block boundaries; no allocator or OS calls here.
constexpr int stripSize=18;
struct Pair { float l=0,r=0; };
inline Pair scale(Pair s,float x){return {s.l*x,s.r*x};}
inline Pair sumPair(Pair a,Pair b){return {a.l+b.l,a.r+b.r};}
inline float dbamp(float x){return x<=-60?0.f:exp2f(x/6.0205999f);}
inline float bound(float x){return isfinite(x)?clamp(x,-1.f,1.f):0.f;}
struct BandFilter {
 float x1=0,x2=0,y1=0,y2=0;
 float run(float x,const float* c){
  float y=c[0]*x+c[1]*x1+c[2]*x2-c[3]*y1-c[4]*y2;
  x2=x1;x1=x;y2=y1;y1=isfinite(y)?y:0;return y1;
 }
};
struct FxCoeffs {
 float hp,lp,gate,reverb,echo,ratio,agc,ess,e[5];
 int lag;
 void set(const float* v){
  hp=v[6]>0?1-expf(-.0001308997f*v[6]):0;
  lp=v[7]>=20000?1:1-expf(-.0001308997f*v[7]);
  float w=.0001308997f*v[8],a=sinf(w)/(2*max(.2f,v[9])),A=powf(10,v[10]/40),den=1+a/A;
  e[0]=(1+a*A)/den;e[1]=e[3]=-2*cosf(w)/den;e[2]=(1-a*A)/den;e[4]=(1-a/A)/den;
  agc=v[11];ess=v[12]*.01f;reverb=v[13]*.01f;
  lag=clamp(int(v[14]*48),48,47999);echo=v[15]*.01f;
  gate=v[16]<=-80?0:exp2f(v[16]/6.0205999f);ratio=v[17];
 }
};
struct FxSide {
 float low=0,high=0,sibilant=0,env=0,trim=1,gate=1;
 float delay[48000]{},room1[1583]{},room2[1999]{},room3[2333]{};
 uint64_t pos=0;unsigned valid=0;
 void reset(){
  valid=0;low=high=sibilant=env=0;trim=gate=1;eq=BandFilter{};
 }
 BandFilter eq;
 float run(float x,const FxCoeffs& c){
  low+=c.hp*(x-low);if(c.hp)x-=low;
  high+=c.lp*(x-high);x=eq.run(high,c.e);
  sibilant+=.52f*(x-sibilant);
  float hiss=x-sibilant;
  x-=hiss*c.ess*min(1.f,abs(hiss)*12);
  env=max(fabsf(x),env*.99965f);
  float target=c.gate>0&&env<c.gate?0.f:1.f;
  gate+=(target-gate)*(target>gate?.02f:.001f);
  float g=c.agc>0&&env>.003f?clamp(.19f/env,.35f,3.f):1.f;
  if(c.ratio>1&&env>.20f)g*=powf(env/.20f,1/c.ratio-1);
  trim+=(g-trim)*(g<trim?.005f:.00008f);x*=trim*gate;
  int i=pos%48000,j=pos%1583,k=pos%1999,m=pos%2333;
  float d=valid>=unsigned(c.lag)?delay[(i+48000-c.lag)%48000]:0.f;
  delay[i]=x+.28f*d;
  float a=valid>=1583?room1[j]:0,b=valid>=1999?room2[k]:0,h=valid>=2333?room3[m]:0;
  valid=min(48000u,valid+1);
  room1[j]=x+.65f*b;room2[k]=x-.58f*h;room3[m]=x+.54f*a;
  pos++;
  return bound(x+c.echo*d+c.reverb*(a+b+h)*.24f);
 }
};
struct StripFx {
 FxSide left,right;
 FxCoeffs coeff;
 float gain=0,pan=0,dryWet=0;
 void process(Pair* data,int n,const float* v,bool mono){
  float target=dbamp(v[0]),balance=v[1]/100.f;
  bool enabled=v[5]!=0&&target>0&&!v[2];
  if(!enabled&&dryWet>0){left.reset();right.reset();}
  if(enabled)coeff.set(v);
  for(int j=0;j<n;j++){
   Pair x=data[j];
   gain+=(target-gain)*.004f;pan+=(balance-pan)*.004f;
   x=scale(x,target==0||v[2]?0:gain);
   if(enabled){
    float a=left.run(x.l,coeff),b=mono?a:right.run(x.r,coeff);
    dryWet+=(1-dryWet)*.005f;
    x={x.l+(a-x.l)*dryWet,x.r+(b-x.r)*dryWet};
   }else dryWet=0;
   if(v[2]||!target)x={};
   // Mic is mono until it has fed the selected engine.
   if(!mono){x.l*=min(1.f,1-pan);x.r*=min(1.f,1+pan);}
   data[j]=x;
  }
 }
};
