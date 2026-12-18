#include "match90.h"
#include "../vendor/Stretch/signalsmith-stretch.h"
#include <chrono>
#include <atomic>
#include <memory>
using namespace std;
#define EXPORT90 extern "C" __declspec(dllexport)
// Layout: 9 controls, source F0 anchors, 3 relative pitch offsets, 64 residual dB, confidence.
struct Match90 {
 signalsmith::stretch::SignalsmithStretch<float> stretch{907};
 float p[80]{},ring[2048]{},delay[4096]{},lp[16]{},coef[16]{},gain[17]{};
 int pos=0,latency=0;unsigned noise=321;
 float pitch=0,voiced=0,env=0,comp=1,amount=0;
 atomic<long long> frames{0},peakNs{0},late{0},calls{0};
 explicit Match90(const float* v){
  copy_n(v,80,p);
  for(float x:p)if(!isfinite(x)||abs(x)>1000)throw 1;
  if(p[9]<50||p[11]>650||p[9]>p[10]||p[10]>p[11]||p[8]<0||p[8]>100)throw 1;
  stretch.configure(1,1440,256,false);
  latency=stretch.inputLatency()+stretch.outputLatency();
  if(latency<1||latency>=4096)throw 2;
  for(int i=0;i<16;i++)coef[i]=1-expf(-6.2831853f*100*powf(100,(i+.5f)/16)/48000);
  fill_n(gain,17,1.f);
 }
 void track(){
  // 8 kHz decimated, normalized periodicity. Prefer the first strong local maximum.
  float a[304],corr[136]{};
  for(int i=0;i<304;i++){
   float x=0;for(int j=0;j<6;j++)x+=ring[(pos-1-6*i-j)&2047];
   a[i]=x/6;
  }
  float best=0;int lag=0;
  for(int l=13;l<=134;l++){
   float dot=0,xx=0,yy=0;
   for(int j=0;j<160;j++){dot+=a[j]*a[j+l];xx+=a[j]*a[j];yy+=a[j+l]*a[j+l];}
   corr[l]=xx>.00016f?dot/sqrtf(xx*yy+1e-15f):0;
   best=max(best,corr[l]);
  }
  for(int l=14;l<134;l++)if(corr[l]>=max(.48f,best*.91f)&&corr[l]>=corr[l-1]&&corr[l]>corr[l+1]){lag=l;break;}
  float c=lag?clamp((corr[lag]-.48f)*2.6f,0.f,1.f):0;
  voiced+=.35f*(c-voiced);
  float f0=lag?8000.f/lag:p[10];
  float d=12*log2f(f0/p[10]),offset=0;
  if(p[9]+1<p[10]&&p[10]+1<p[11]){
   int j=d<0?0:2;
   offset=p[13]+clamp(d/(12*log2f(p[9+j]/p[10])),0.f,1.f)*(p[12+j]-p[13]);
  }
  float protect=1-p[7]*.01f*(1-voiced);
  float target=p[8]*.01f;
  amount+=.32f*(target-amount);
  float shift=clamp(p[0]+voiced*(offset*p[79]+(p[2]*.01f-1)*d),-12.f,12.f);
  pitch+=.4f*(shift*amount*protect-pitch);
  stretch.setTransposeSemitones(pitch);
  stretch.setFormantSemitones(p[1]*amount*protect,true);
  stretch.setFormantBase(f0/48000);
  for(int i=0;i<=16;i++){
   float tilt=(i-8)/8.f;
   float db=clamp(p[15+min(63,i*4)]*p[3]*.01f+tilt*(p[4]*.055f+p[6]*.04f*voiced),-9.f,9.f);
   gain[i]+=.3f*(exp2f(db*amount*(i>8?protect:1)/6.0206f)-gain[i]);
  }
 }
 bool run(const float* in,float* out,int n){
  auto t=chrono::steady_clock::now();
  for(int i=0;i<n;i++){
   ring[pos&2047]=in[i];delay[pos&4095]=in[i];pos=(pos+1)&4095;
  }
  track();const float* input[]={in};float* output[]={out};
  stretch.process(input,n,output,n);
  float raw=0,wet=0;
  for(int i=0;i<n;i++){
   float x=out[i],previous=0,y=0;
   for(int j=0;j<16;j++){
    lp[j]+=coef[j]*(x-lp[j]);y+=(lp[j]-previous)*gain[j];previous=lp[j];
   }
   y+=(x-previous)*gain[16];
   env+=.01f*(abs(y)-env);noise=1664525u*noise+1013904223u;
   y+=((noise>>8)/8388608.f-1)*env*p[5]*.002f*voiced*amount;
   raw+=x*x;wet+=y*y;comp+=.0008f*(clamp(sqrtf((raw+.00001f)/(wet+.00001f)),.67f,1.5f)-comp);
   y*=comp;
   if(!isfinite(y))return false;
   if(abs(y)>.85f)y=copysignf(.85f+.14f*tanhf((abs(y)-.85f)/.14f),y);
   out[i]=p[8]==0?delay[(pos-n+i-latency)&4095]:y;
  }
  long long ns=chrono::duration_cast<chrono::nanoseconds>(chrono::steady_clock::now()-t).count();
  if(ns>peakNs)peakNs=ns;
  if(ns>n*1000000000LL/48000)++late;
  frames+=n;++calls;return true;
 }
 void stats(double* s){
  s[0]=stretch.inputLatency();s[1]=stretch.outputLatency();s[2]=frames;s[3]=peakNs/1e6;s[4]=late;s[5]=calls;
 }
};
Match90* match90=nullptr;
Match90* create90(const float* p){try{return p?new Match90(p):nullptr;}catch(...){return nullptr;}}
void destroy90(Match90* m){delete m;}
int latency90(Match90* m){return m?m->latency:1156;}
bool safe90(Match90* m){
 if(!m)return false;
 auto p=m->p;
 if(!(p[8]>0))return false;
 float amount=clamp(p[8]*.01f,0.f,1.f);
 float primary=max(abs(p[0]),abs(p[1]));
 // Shape controls are normalized to an approximate semitone-equivalent
 // offset so EQ, breath, pitch curve and formant tilt count as audible
 // changes even when global transpose and formant stay near zero.
 float shape=abs(p[2]-100.f)*.05f;
 shape=max(shape,abs(p[3])*.02f);
 shape=max(shape,abs(p[4])*.02f);
 shape=max(shape,abs(p[5])*.02f);
 shape=max(shape,abs(p[6])*.02f);
 shape=max(shape,max(abs(p[12]),max(abs(p[13]),abs(p[14])))*clamp(p[79],0.f,1.f));
 return amount*max(primary,shape)>=.05f;
}
bool process90(Match90* m,const float* in,float* out,int n){
 try{
  if(!m||n<1||n>480)return false;
  for(int i=0;i<n;i+=240)if(!m->run(in+i,out+i,min(n-i,240)))return false;
  return true;
 }catch(...){return false;}
}
EXPORT90 void stats90(double* data){if(match90)match90->stats(data);}
EXPORT90 int render90(const float* src,int n,const float* params,float* result,double* stats){
 unique_ptr<Match90> m(create90(params));if(!m||n<=0||n>720000)return 0;
 float in[240],out[240];
 for(int i=0;i<n+m->latency;i+=240){
  for(int k=0;k<240;k++)in[k]=i+k<n?src[i+k]:0;
  if(!process90(m.get(),in,out,240))return 0;
  for(int k=0;k<240;k++){int j=i+k-m->latency;if(j>=0&&j<n)result[j]=out[k];}
 }
 m->stats(stats);return 1;
}
