#define NOMINMAX
#include "../vendor/miniaudio.h"
#include <windows.h>
#include <atomic>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <thread>
#include <chrono>
using namespace std;
#define API extern "C" __declspec(dllexport)
using i64=long long;
struct Block { i64 pts; int n; const float* in; float* out; };
struct Processor { virtual bool process(Block)=0; virtual ~Processor()=default; };
struct Params { float pitch,formant,wet,hp,gate,gain,limit; };
template<class T,int N> struct Queue {
 T data[N]; atomic<unsigned> w{0},r{0};
 unsigned size(){unsigned a=r;return w-a;}
 bool put(T x){unsigned a=w;if(a-r>=N)return false;data[a%N]=x;w.store(a+1,memory_order_release);return true;}
 bool get(T& x){unsigned a=r;if(w==a)return false;x=data[a%N];r.store(a+1,memory_order_release);return true;}
 void clear(){r=w.load();}
};
atomic<bool> forceWet{false};
struct DSP:Processor {
 Params target{},v{}; Queue<Params,128> commands;
 float ring[4096]{},phase=0,low=0,env=0,gate=0,fade=0;
 int pos=0;
 // Three parallel moving resonances shape the vocal envelope.
 struct Band {float a=0,b=0;
 float run(float x,float f){float high=x-a-.26f*b;b+=f*high;a+=f*b;return .26f*b;}
 } band[3],base[3];
 float tap(float t){float k=t*1152+4;int n=int(k);float u=k-n;return ring[(pos-n)&4095]*(1-u)+ring[(pos-n-1)&4095]*u;}
 bool process(Block b) override {
  Params next;for(int j=0;j<128&&commands.get(next);j++)target=next;
  for(int i=0;i<b.n;i++){
   #define S(x) v.x+=(target.x-v.x)*.002f
   S(pitch);S(formant);S(wet);S(hp);S(gate);S(gain);S(limit);
   float x=b.in[i];low+=.0117f*(x-low);x-=low*v.hp;
   env=max(fabs(x),env*.9994f);gate+=.004f*(min(1.f,env*145)-gate);
   x*=1-v.gate*(1-gate);
   ring[pos]=x;
   phase+=(1-exp2f(v.pitch/12))/1152;phase-=floorf(phase);
   float q=phase+.5f;q-=floorf(q);
   float w=.5f-.5f*cosf(6.2831853f*phase);
   float y=tap(phase)*w+tap(q)*(1-w);
   pos=(pos+1)&4095;
   float f=exp2f(v.formant/12),delta=0;
   for(int j=0;j<3;j++){
    float center=.0785f+.137f*j;
    delta+=band[j].run(y,center*f)-base[j].run(y,center);
   }
   y+=.85f*delta;
   y=(forceWet?y:(x+(y-x)*v.wet))*exp2f(v.gain/6.0206f);
   if(!isfinite(y))return false;
   if(fabs(y)>.7f)y+=v.limit*(copysignf(.7f+.28f*tanhf((fabs(y)-.7f)/.28f),y)-y);
   fade=min(1.f,fade+.002f);b.out[i]=clamp(y,-1.f,1.f)*fade;
  }return true;
 }
};
struct Packet {i64 pts;int n;float data[480];};
atomic<int> fault{0},mute{0},monitor{0},compareRaw{0},recording{0},diskError{0},busy{0};
atomic<i64> pts{0},gap{-1},lastTick{0},recFrames{0};
atomic<unsigned> histogram[201]{};
atomic<int> drops{0},overloads{0};
atomic<float> peakIn{0},peakOut{0},cost{0};

atomic<bool> active{false};
#include "channel.hpp"
#include "mixer.hpp"
bool micStripOff=false;
#include "ai_worker.hpp"
#include "output_host084.hpp"
#include "effect084.hpp"
#include "match90.h"
#include "buses.hpp"
DSP *dsp=nullptr;
ma_context ctx;ma_device mic;bool init=false,m=false;
ma_device_info *ins,*outs;ma_uint32 ni,no;
i64 openedAt=0;
int publishIndex=-1;
bool virtualDevice(const char* s);
#include "local_preview.hpp"
bool nameHas(const char* s,const char* part){
 auto size=strlen(part);
 for(;*s;s++)if(!_strnicmp(s,part,size))return true;
 return false;
}
bool virtualDevice(const char* s){
 return nameHas(s,"CABLE Input")||nameHas(s,"CABLE Output")||nameHas(s,"VB-Audio Virtual Cable")||nameHas(s,"Voicemeeter");
}
bool cableDevice(const char* s){return nameHas(s,"CABLE Input")&&!nameHas(s,"Voicemeeter");}


void notifyDevice(const ma_device_notification* e){
 if(active&&(e->type==ma_device_notification_type_stopped||e->type==ma_device_notification_type_rerouted||e->type==ma_device_notification_type_interruption_began))fault=1;
}
#ifdef VOX_TRACE
using Trace=void(*)(i64,i64,const float*,int);
Trace trace=nullptr;
API void attachTrace(Trace t){trace=t;}
#endif
void callback(ma_device* d,void* out,const void* in,ma_uint32 count){
 if(!active||fault)return;
 if(!in||!count)return;
 auto t=chrono::steady_clock::now();lastTick=GetTickCount64();
 const float *src=(const float*)in;
 float a=0,b=0;
 while(count){
  int n=min(480,(int)count);Packet packet;packet.pts=pts;packet.n=n;
  float adjusted[480];float target=preGain;
  for(int i=0;i<n;i++){
   preNow+=(target-preNow)*.004f;
   adjusted[i]=mute||knobs[InputOff]||!target||!isfinite(src[i])?0.f:clamp(src[i]*preNow,-1.f,1.f);
   inputFollower=max(abs(adjusted[i]),inputFollower*.9998f);
  }
  meters[0].push(adjusted,n);
  channel.clean(adjusted,n);
  prepareVoice(adjusted,n);
  micStripOff=matrix.strips[0][2]||matrix.strips[0][0]<=-60;
  Block block{packet.pts,n,adjusted,packet.data};
  if(ai){
   // A transient empty packet queue yields silence. sendBlocked() gates all
   // virtual outputs until fresh model output arrives. A fault latches mute.
   if(!ai->process(block)){silenceSend();return;}
  }
  else if(match90){
   if(!process90(match90,block.in,block.out,n)){fault=2;silenceSend();return;}
   dspTransition=!safe90(match90);
  }
  else{
   if(!dsp->process(block)){fault=2;return;}
   dspTransition=(abs(dsp->v.pitch)<.05f&&abs(dsp->v.formant)<.05f);
  }
  if(fx084::rack&&!fx084::applyChain(packet)){
   fault=15;silenceSend();return;
  }
  bool preview=ear084.prepare(packet,inputFollower);
  channel.run(packet.data,n,inputFollower);
#ifdef VOX_TRACE
  if(trace)trace(packet.pts,ai?ai->current.pts+ai->position-n:packet.pts,packet.data,n);
#endif
  bool silent=mute||knobs[InputOff]||!preGain||matrix.strips[0][2]||matrix.strips[0][0]<=-60;
  for(int j=0;j<n;j++){
   if(silent)packet.data[j]=0;
   a=max(a,abs(src[j]));b=max(b,abs(packet.data[j]));
  }
  if(tapping.load())tapWet(packet.data,n);
  meters[1].push(packet.data,n);
  if(checkLoop.collecting){
   if(meters[0].rms>.001f)checkLoop.inputSeen=true;
   if(meters[1].rms>.0001f)checkLoop.engineSeen=true;
  }
  scope084.push(adjusted,packet.data,n,packet.pts);
  distribute(packet,silent,preview);
  pts+=n;src+=n;count-=n;
 }
 peakIn=max(peakIn.load()*.92f,a);peakOut=max(peakOut.load()*.92f,b);
 cost=chrono::duration<float,milli>(chrono::steady_clock::now()-t).count();
 histogram[min(200,int(cost.load()*100))]++;if(cost>10&&++overloads>=3)fault=4;
}
thread writer;
void header(FILE* f,int n){
 unsigned h[]={0x46464952u,unsigned(36+n*4),0x45564157u,0x20746d66u,16,131073,48000,192000,1048580,0x61746164u,unsigned(n*4)};
 rewind(f);fwrite(h,1,44,f);
}
API void finish(){
 recording=0;while(busy)Sleep(1);if(writer.joinable())writer.join();
}
API int record(const wchar_t* name){
 finish();FILE* f=_wfopen(name,L"wbx");if(!f)return 0;
 header(f,0);stereoFiles.clear();recFrames=0;diskError=0;recording=1;
 try{writer=thread([f]{
  StereoBlock z;short samples[960];i64 expected=-1;
  while(recording||busy||stereoFiles.size()){
   if(!stereoFiles.get(z)){Sleep(3);continue;}
   if(expected>=0&&expected!=z.pts)gap=z.pts;
   expected=z.pts+z.n;
   for(int i=0;i<z.n;i++){samples[i*2]=short(bound(z.data[i].l)*32767);samples[2*i+1]=short(bound(z.data[i].r)*32767);}
   if(recFrames>1073700000||fwrite(samples,4,z.n,f)!=size_t(z.n)){diskError=1;recording=0;break;}
   recFrames+=z.n;
  }
  header(f,recFrames);if(fclose(f))diskError=1;
 });}catch(...){recording=0;fclose(f);return 0;}
 return 1;
}
#include "capture_host084.hpp"
#include "preview_host084.hpp"
#include "endpoints.hpp"
#include "preview.hpp"
#include "preview_play_host084.hpp"
#include "verification.hpp"
#include "plot084.hpp"
#include "budget084.hpp"
