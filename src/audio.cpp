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
   y=(x+(y-x)*v.wet)*exp2f(v.gain/6.0206f);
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
Queue<Packet,256> files;
atomic<bool> active{false};
#include "channel.hpp"
#include "mixer.hpp"
#include "ai_worker.hpp"
struct Output {
 Queue<Packet,16> fifo;Packet item{};int index=0;float volume=1,phase=0,x=0,y=0;bool ready=false;
 atomic<int> under{0},high{0},ppm{0},minimum{16};atomic<i64> cursor{0};
 atomic<i64> frames{0},tick{0};
 bool take(float &v){
  if(index>=item.n){if(!fifo.get(item))return false;index=0;cursor=item.pts;}
  v=item.data[index++];return true;
 }
 int render(float* out,int n){
  int level=fifo.size();high=max(level,high.load());minimum=min(level,minimum.load());
  if(!ready){if(level<opt(Water,4))return 0;ready=take(x)&&take(y);phase=0;}
  int adjust=clamp((level-opt(Water,4)+1)*160,-800,800);ppm=adjust;
  for(int i=0;i<n;i++){
   while(phase>=1){x=y;if(!take(y)){ready=false;under++;return i;}phase-=1;}
   out[i]=x+(y-x)*phase;phase+=1+adjust*.000001f;
  }
  return n;
 }
};
Output *phones=nullptr,*cable=nullptr;
DSP *dsp=nullptr;
ma_context ctx;ma_device mic,devP,devC;bool init=false,m=false,p=false,c=false;
ma_device_info *ins,*outs;ma_uint32 ni,no;
i64 openedAt=0;
int publishIndex=-1;
bool nameHas(const char* s,const char* part){
 auto size=strlen(part);
 for(;*s;s++)if(!_strnicmp(s,part,size))return true;
 return false;
}
bool virtualDevice(const char* s){
 return nameHas(s,"CABLE Input")||nameHas(s,"CABLE Output")||nameHas(s,"VB-Audio Virtual Cable")||nameHas(s,"Voicemeeter");
}
bool cableDevice(const char* s){return nameHas(s,"CABLE Input")&&!nameHas(s,"Voicemeeter");}
bool sendBlocked(){return sourceMuted()||sendOff||!preGain||!sendGain;}

void notifyDevice(const ma_device_notification* e){
 if(active&&(e->type==ma_device_notification_type_stopped||e->type==ma_device_notification_type_rerouted||e->type==ma_device_notification_type_interruption_began))fault=1;
}
#ifdef VOX_TRACE
using Trace=void(*)(i64,i64,const float*,int);
Trace trace=nullptr;
API void attachTrace(Trace t){trace=t;}
#endif
void callback(ma_device* d,void* out,const void* in,ma_uint32 count){
 if(out)memset(out,0,count*sizeof(float));
 if(!active||fault)return;
 if(out){
  auto o=(Output*)d->pUserData;
  o->tick=GetTickCount64();
  auto blocked=[&]{return o==phones?(mute||!monitor||!listenGain||!preGain||knobs[InputOff]||(!compareRaw&&knobs[EffectOff])):sendBlocked();};
  if(blocked()){meters[o==phones?3:2].reset();o->fifo.clear();o->ready=false;o->index=o->item.n;return;}
  int done=o->render((float*)out,count);
  float target=o==phones?listenGain.load():sendGain.load();
  auto data=(float*)out;
  for(unsigned i=0;i<count;i++){
   o->volume+=(target-o->volume)*.004f;
   if(abs(data[i]*o->volume)>=1.f)meters[o==phones?3:2].peak=1.f;
   data[i]=clamp(data[i]*o->volume,-1.f,1.f);
  }
  if(fault||blocked())memset(out,0,count*sizeof(float));
  else o->frames+=done;
  meters[o==phones?3:2].push(data,count);
  if(o==cable)checkLoop.add(data,count);
  return;
 }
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
  Block block{packet.pts,n,adjusted,packet.data};
  if(ai){if(!ai->process(block))return;}
  else if(!dsp->process(block)){fault=2;return;}
  channel.run(packet.data,n,inputFollower);
#ifdef VOX_TRACE
  if(trace)trace(packet.pts,ai?ai->current.pts+ai->position-n:packet.pts,packet.data,n);
#endif
  bool silent=mute||knobs[InputOff]||!preGain;
  for(int j=0;j<n;j++){
   if(silent)packet.data[j]=0;
   a=max(a,abs(src[j]));b=max(b,abs(packet.data[j]));
  }
  meters[1].push(packet.data,n);
  if(checkLoop.collecting){
   if(meters[0].rms>.001f)checkLoop.inputSeen=true;
   if(meters[1].rms>.0001f)checkLoop.engineSeen=true;
  }
  busy=1;
  if(recording&&!files.put(packet)){drops++;gap=packet.pts;}
  busy=0;
  if(cable){
   // Muting only the send bus must not stop monitoring. On resumption discard
   // any delayed audio that originated while this bus was muted.
   if(sendBlocked()){if(sendAfter>=0)sendAfter=packet.pts+n;}
   else{
    i64 source=ai?ai->current.pts+ai->position-n:packet.pts-1156;
    if((sendAfter<0||source>=sendAfter)&&!cable->fifo.put(packet)){gap=packet.pts;fault=3;}
   }
  }
  if(phones&&monitor&&listenGain&&!silent&&(!knobs[EffectOff]||compareRaw)){
   if(compareRaw)copy_n(adjusted,n,packet.data);
   if(!phones->fifo.put(packet))gap=packet.pts;
  }
  pts+=n;src+=n;count-=n;
 }
 peakIn=max(peakIn.load()*.92f,a);peakOut=max(peakOut.load()*.92f,b);
 cost=chrono::duration<float,milli>(chrono::steady_clock::now()-t).count();
 histogram[min(200,int(cost.load()*100))]++;if(cost>10&&++overloads>=3)fault=4;
}
thread writer;
void header(FILE* f,int n){
 unsigned h[]={0x46464952u,unsigned(36+n*2),0x45564157u,0x20746d66u,16,65537,48000,96000,1048578,0x61746164u,unsigned(n*2)};
 rewind(f);fwrite(h,1,44,f);
}
API void finish(){
 recording=0;while(busy)Sleep(1);if(writer.joinable())writer.join();
}
API int record(const wchar_t* name){
 finish();FILE* f=_wfopen(name,L"wbx");if(!f)return 0;
 header(f,0);files.clear();recFrames=0;diskError=0;recording=1;
 writer=thread([f]{
  Packet z;short samples[480];i64 expected=-1;
  while(recording||busy||files.size()){
   if(!files.get(z)){Sleep(3);continue;}
   if(expected>=0&&expected!=z.pts)gap=z.pts;
   expected=z.pts+z.n;
   for(int i=0;i<z.n;i++)samples[i]=short(clamp(z.data[i],-1.f,1.f)*32767);
   if(fwrite(samples,2,z.n,f)!=size_t(z.n)||recFrames>2000000000){diskError=1;recording=0;break;}
   recFrames+=z.n;
  }
  header(f,recFrames);if(fclose(f))diskError=1;
 });
 return 1;
}
API int beginCheck(){
 if(!active||!c||sendBlocked()||fault||publishIndex<0||!cableDevice(outs[publishIndex].name))return 0;
 for(unsigned i=0;i<ni;i++)if(nameHas(ins[i].name,"CABLE Output")){
  checkLoop.begin(&ctx,ins[i].id);return 1;
 }
 return 0;
}
API void halt(){
 active=false;checkLoop.stop();
 if(m)ma_device_uninit(&mic);
 if(p)ma_device_uninit(&devP);
 if(c)ma_device_uninit(&devC);
 m=p=c=false;publishIndex=-1;finish();delete ai;ai=nullptr;delete dsp;delete phones;delete cable;dsp=nullptr;phones=cable=nullptr;
}
API int scan(){
 if(active)return -1;
 if(!init){ma_backend backend=ma_backend_wasapi;if(ma_context_init(&backend,1,nullptr,&ctx)!=MA_SUCCESS)return -1;init=true;}
 ni=no=0;return ma_context_get_devices(&ctx,&outs,&no,&ins,&ni);
}
API int endpoint(int input,unsigned i,wchar_t* buf,int id){
 if(i>=(input?ni:no))return 0;auto& info=input?ins[i]:outs[i];
 if(id)lstrcpynW(buf,info.id.wasapi,512);else MultiByteToWideChar(CP_UTF8,0,info.name,-1,buf,512);
 return 1;
}
bool openDevice(ma_device& dev,int id,Output* o){
 auto cfg=ma_device_config_init(o?ma_device_type_playback:ma_device_type_capture);
 auto& ioID=o?outs[id].id:ins[id].id;
 if(o){cfg.playback.pDeviceID=&ioID;cfg.playback.format=ma_format_f32;cfg.playback.channels=1;}
 else{cfg.capture.pDeviceID=&ioID;cfg.capture.format=ma_format_f32;cfg.capture.channels=1;}
 if(o&&o==cable&&cableDevice(outs[id].name)){cfg.playback.shareMode=ma_share_mode_exclusive;cfg.wasapi.noAutoConvertSRC=MA_TRUE;}
 cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 cfg.pUserData=o;cfg.notificationCallback=notifyDevice;cfg.dataCallback=callback;
 if(ma_device_init(&ctx,&cfg,&dev)==MA_SUCCESS)return true;
 if(!o||o!=cable||cfg.playback.shareMode!=ma_share_mode_exclusive)return false;
 cfg.playback.shareMode=ma_share_mode_shared;cfg.wasapi.noAutoConvertSRC=MA_FALSE;
 return ma_device_init(&ctx,&cfg,&dev)==MA_SUCCESS;
}
API int startEngine(int input,int head,int virt,Params* par,const wchar_t* runtime,const wchar_t* dir){
 halt();for(auto& sample:histogram)sample=0;fault=0;pts=0;gap=-1;overloads=drops=0;mute=monitor=compareRaw=0;peakIn=peakOut=cost=0;diskError=0;
 channel=Channel{};inputFollower=0;sendAfter=sendOff||!sendGain?0:-1;lastTick=0;recFrames=0;
 for(auto& meter:meters)meter.reset();preNow=preGain;
 if(head>=0&&head<int(no)&&(head==virt||virtualDevice(outs[head].name)))head=-1;
 if(unsigned(input)>=ni||head>=int(no)||virt>=int(no))return 1;
 if(virtualDevice(ins[input].name))return 1;
 if(virt>=0&&!virtualDevice(outs[virt].name))return 3;
 if(dir){try{ai=new AiWorker(runtime,dir);}catch(...){return 5;}}
 else{dsp=new DSP;dsp->v=dsp->target=*par;}
 if(!(m=openDevice(mic,input,nullptr))){halt();return 1;}
 if(head>=0&&!(p=openDevice(devP,head,phones=new Output))){halt();return 2;}
 if(p)phones->volume=listenGain;
 if(virt>=0&&!(c=openDevice(devC,virt,cable=new Output))){halt();return 3;}
 if(c)cable->volume=sendGain;
 publishIndex=virt;openedAt=GetTickCount64();active=true;
 if((p&&ma_device_start(&devP))||(c&&ma_device_start(&devC))||ma_device_start(&mic)){halt();return 4;}
 return 0;
}
API int start(int i,int h,int v,Params* par){return startEngine(i,h,v,par,nullptr,nullptr);}
API void change(Params* par,int muted,int listen,int raw){
 mute=muted;monitor=listen;compareRaw=raw;
 if(muted)invalidateCheck();
 if(dsp&&!dsp->commands.put(*par))fault=5;
}
// Samples accepted by each WASAPI callback. A frame count does not imply
// speech, successful CABLE readback or delivery to any remote application.
API int routeState(double* data){
 const i64 now=GetTickCount64();
 int mask=0;
 auto measure=[&](int i,i64 frames,i64 tick){
  data[i]=frames;data[i+3]=tick?max<i64>(0,now-tick):-1;
  if(frames>0)mask|=1<<i;
 };
 measure(0,active?pts.load():0,active?lastTick.load():0);
 measure(1,c?cable->frames.load():0,c?cable->tick.load():0);
 measure(2,p?phones->frames.load():0,p?phones->tick.load():0);
 if(c){mask|=16;if(devC.playback.shareMode==ma_share_mode_exclusive)mask|=8;}
 if(p)mask|=32;
 return mask;
}
API void stats(double* a){
 if(active&&!fault){
  const i64 now=GetTickCount64();
  auto stale=[&](i64 tick){return now-(tick?tick:openedAt)>1800;};
  if(stale(lastTick))fault=pts?1:9;
  else if(c&&stale(cable->tick))fault=10;
  else if(p&&stale(phones->tick))fault=11;
 }
 unsigned sum=0;for(auto& sample:histogram)sum+=sample.load();unsigned cum=0;a[22]=a[23]=0;for(int i=0;i<=200&&sum;i++){cum+=histogram[i];if(cum*2<sum)a[22]=(i+1)*.01;if(cum*100<sum*95)a[23]=(i+1)*.01;}
 a[0]=peakIn;a[1]=peakOut;a[2]=cost;a[3]=pts;a[4]=fault;a[5]=drops;a[6]=gap;a[7]=recFrames;a[8]=diskError;a[9]=overloads;
 int j=10;for(auto o:{phones,cable}){
 if(o){a[j]=o->under;a[j+1]=o->fifo.size();a[j+2]=o->high;a[j+3]=o->ppm;a[j+4]=o->minimum;a[j+5]=o->cursor;}j+=6;}
}





#include "preview.hpp"
