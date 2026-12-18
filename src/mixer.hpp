#pragma once
#include <vector>
#include <cstring>
#include <cstdint>
// One writer per tap. UI reads last RMS and the peak accumulated since its last poll.
struct Tap {
 atomic<float> rms{0},peak{0},scopePeak{0};
 void push(const float* x,int n){
  double sum=0;float top=0;
  for(int i=0;i<n;i++){sum+=x[i]*x[i];top=max(top,abs(x[i]));}
  rms=float(sqrt(sum/max(1,n)));
  float window=scopePeak;
  while(window<top&&!scopePeak.compare_exchange_weak(window,top)){}
  float prev=peak;
  while(prev<top&&!peak.compare_exchange_weak(prev,top)){}
 }
 void reset(){rms=0;peak=0;scopePeak=0;}
};
Tap meters[4];
atomic<float> preGain{1},sendGain{1},listenGain{1},modelShift{4},gateDb{-54};
atomic<int> chunkMs{0},blendMs{20};
atomic<bool> sendOff{false};
atomic<i64> sendAfter{-1};
float preNow=1;
API void mixSettings(float* values,int off){
 if(!values)return;
 for(int i=0;i<7;i++)if(!isfinite(values[i]))return;
 auto gain=[](float db){return db<=-60?0.f:powf(10.f,clamp(db,-60.f,12.f)/20.f);};
 preGain=gain(values[0]);sendGain=gain(values[1]);listenGain=gain(values[2]);sendOff=off!=0;
 if(sendOff||!sendGain||!preGain)invalidateCheck();
 if(active&&(sendOff||!sendGain))sendAfter=pts.load();
 modelShift=clamp(values[3],-24.f,24.f);gateDb=clamp(values[4],-80.f,-20.f);
 int h=int(clamp(values[5],-1.f,500.f));chunkMs=(h==90||h==110||h==140)?h:0;
 blendMs=clamp(int(clamp(values[6],10.f,20.f)),10,20);
}
API void readMeters(float* out){
 for(int i=0;i<4;i++){out[2*i]=meters[i].rms;out[2*i+1]=meters[i].peak.exchange(0.f);}
}
// Captures only when requested. Compare a high-energy reference with a separate
// WASAPI capture of CABLE Output. Never open the default microphone as fallback.
struct LoopCheck {
 bool fileMode=false;
 static constexpr int capacity=48000*4;
 float sent[capacity]{},received[capacity]{};
 atomic<int> ns{0},nr{0},status{0};
 atomic<bool> collecting{false},cancel{false},inputSeen{false},engineSeen{false};
 atomic<int> producing{0};
 atomic<float> similarity{0};
 atomic<i64> completedAt{0};
 thread job;
 static void append(float* dst,atomic<int>& used,const float* src,int n){
  int at=used;n=min(n,capacity-at);
  if(n>0){copy_n(src,n,dst+at);used=at+n;}
 }
 void add(const float* x,int n){
  if(!collecting)return;
  producing++;
  if(collecting)append(sent,ns,x,n);
  producing--;
 }
 void addReceived(const float* x,int n){
  if(!collecting)return;
  producing++;
  if(collecting)append(received,nr,x,n);
  producing--;
 }
 static void capture(ma_device* d,void*,const void* x,ma_uint32 count){
  auto t=static_cast<LoopCheck*>(d->pUserData);
  if(t->collecting&&x)append(t->received,t->nr,(const float*)x,count);
 }
 void invalidate(){cancel=true;collecting=false;status=0;}
 void stop(){
  invalidate();if(job.joinable())job.join();
  while(producing)Sleep(1);
  SecureZeroMemory(sent,sizeof sent);SecureZeroMemory(received,sizeof received);
  status=0;
 }
 void run(ma_context* context,ma_device_id id){
  ma_device dev{};auto cfg=ma_device_config_init(ma_device_type_capture);
  cfg.capture.pDeviceID=&id;cfg.capture.channels=1;cfg.capture.format=ma_format_f32;
  cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
  cfg.pUserData=this;cfg.dataCallback=capture;
  if(ma_device_init(context,&cfg,&dev)!=MA_SUCCESS){status=-1;return;}
  if(ma_device_start(&dev)!=MA_SUCCESS){ma_device_uninit(&dev);status=-1;return;}
  if(!cancel)collecting=true;
  for(int k=0;k<350&&!cancel;k++)Sleep(10);
  collecting=false;ma_device_uninit(&dev);
  while(producing)Sleep(1);
  if(cancel)return;
  analyze();
 }
 void analyze(){
  constexpr int width=2400;
  int best=0;double power=0;
  for(int k=0;k+width<ns-24000;k+=width){
   double e=0;for(int j=0;j<width;j++)e+=sent[k+j]*sent[k+j];
   if(e>power){power=e;best=k;}
  }
  if(power<width*1e-8||nr<width){status=3;return;}
  double ref=0,score=0;
  for(int j=0;j<width;j+=6)ref+=sent[best+j]*sent[best+j];
  if(ref<=1e-7){status=3;return;}
  for(int k=max(0,best-4800);k<=min(nr.load()-width,best+24000)&&!cancel;k++){
   double dot=0,den=0;
   for(int j=0;j<width;j+=6){float x=received[k+j];dot+=x*sent[best+j];den+=x*x;}
   if(den>1e-7)score=max(score,dot/sqrt(den*ref));
  }
  similarity=float(min(1.,score));completedAt=GetTickCount64();
  status=score>.75&&(fileMode||(inputSeen&&engineSeen))?2:3;
 }
 void runHost(){
  if(!cancel)collecting=true;
  for(int k=0;k<350&&!cancel;k++)Sleep(10);
  collecting=false;
  while(producing)Sleep(1);
  if(cancel)return;
  analyze();
 }
 void begin(ma_context* context,ma_device_id id){
  stop();ns=nr=0;similarity=0;cancel=inputSeen=engineSeen=false;status=1;
  try{job=thread([this,context,id]{
   run(context,id);
   SecureZeroMemory(sent,sizeof sent);SecureZeroMemory(received,sizeof received);
  });}catch(...){status=-1;}
 }
 void beginHost(){
  stop();ns=nr=0;similarity=0;cancel=inputSeen=engineSeen=false;status=1;
  try{job=thread([this]{
   runHost();
   SecureZeroMemory(sent,sizeof sent);SecureZeroMemory(received,sizeof received);
  });}catch(...){status=-1;}
 }
};
LoopCheck checkLoop;
void invalidateCheck(){checkLoop.invalidate();}
API int checkState(float* data){
 int state=checkLoop.status;
 if(checkLoop.cancel||fault||(state==2&&GetTickCount64()-checkLoop.completedAt>=60000)){
  fill_n(data,3,0.f);return 0;
 }
 data[0]=checkLoop.inputSeen?1:0;data[1]=checkLoop.engineSeen?1:0;data[2]=checkLoop.similarity;
 return state;
}
