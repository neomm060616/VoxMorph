#pragma once
#include <string>
// One control writer (UI); audio parameters sampled per callback.
enum Control {InputOff,EffectOff,PostGain,Eq,Bass,Mid,Treble,Gate,Floor,Compressor,Knee,Ratio,Limiter,Ceiling,Formant,Loudness,InNoise,OutNoise,Backend,Threads,Context,PitchAlgo,RetrievalKey,Water,Flow,Reserve,ControlCount};
atomic<float> knobs[ControlCount]{};
atomic<bool> useReference{false};
float identityVector[256]{};
wstring featuresFile;
int opt(int key,int fallback){int v=int(knobs[key].load());return v?v:fallback;}
API int configure(float* p,const float* spk,const wchar_t* index){
 for(int i=0;i<ControlCount;i++)knobs[i]=isfinite(p[i])?p[i]:0;
 if(!active){
  featuresFile=index?index:L"";
  useReference=spk!=nullptr;
  if(spk)copy_n(spk,256,identityVector);
 }
 return 1;
}
struct Channel {
 float lp=0,body=0,envelope=0,dyn=1,ng=1;
 DSP::Band moved[3],base[3];
 void run(float* data,int n,float inputLevel){
  float v[ControlCount];for(int j=0;j<ControlCount;j++)v[j]=knobs[j];
  auto db=[](float a){return powf(10.f,clamp(a,-90.f,24.f)/20);};
  float fg=db(v[PostGain]),bass=db(v[Bass]),mid=db(v[Mid]),treble=db(v[Treble]);
  float th=db(v[Knee]),lim=db(v[Ceiling]),gate=db(v[Floor]),shift=exp2f(v[Formant]/12);
  float slope=1/max(1.f,v[Ratio])-1;
  for(int i=0;i<n;i++){
   float y=data[i];
   if(v[Formant]){
    float d=0;
    for(int j=0;j<3;j++){float f=.0785f+.137f*j;d+=moved[j].run(y,f*shift)-base[j].run(y,f);}
    y+=.85f*d;
   }
   if(v[Eq]){
    lp+=.032f*(y-lp);body+=.376f*(y-body);
    y=lp*bass+(body-lp)*mid+(y-body)*treble;
   }
   envelope=max(abs(y),envelope*.9995f);
   float gain=fg;
   if(v[Loudness])gain*=powf(clamp(inputLevel/(.0005f+envelope),.1f,4.f),v[Loudness]/100);
   if(v[Compressor]&&envelope>th)gain*=powf(envelope/th,slope);
   if(v[Gate]&&envelope<gate)gain=0;
   if(v[OutNoise])gain*=min(1.f,envelope/db(v[OutNoise]));
   dyn+=(gain-dyn)*(gain<dyn?.012f:.002f);
   y*=dyn;
   if(v[Limiter])y=clamp(y,-lim,lim);
   data[i]=v[EffectOff]?0.f:y;
  }
 }
 void clean(float* x,int n){
  float db=knobs[InNoise];if(!db)return;
  float threshold=powf(10.f,db/20);
  for(int i=0;i<n;i++){ng=max(abs(x[i]),ng*.9994f);x[i]*=min(1.f,ng/threshold);}
 }
};
Channel channel;
float inputFollower=0;
