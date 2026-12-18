#pragma once
#include <string>
// One control writer (UI); audio parameters sampled per callback.
enum Control {InputOff,EffectOff,PostGain,Eq,Bass,Mid,Treble,Gate,Floor,Compressor,Knee,Ratio,Limiter,Ceiling,Formant,Loudness,InNoise,OutNoise,Backend,Threads,Context,PitchAlgo,RetrievalKey,Water,Flow,Reserve,ControlCount};
atomic<float> knobs[ControlCount]{};
inline constexpr float controlLow[ControlCount]={0,0,-18,0,-12,-12,-12,0,-80,0,-48,1,0,-18,-8,0,-80,-80,0,1,250,0,0,2,1,0};
inline constexpr float controlHigh[ControlCount]={1,1,12,1,12,12,12,1,-15,1,-3,12,1,0,8,100,0,0,2,12,605,1,100,10,3,200};
atomic<bool> useReference{false};
float identityVector[256]{};
wstring featuresFile;
int opt(int key,int fallback){int v=int(knobs[key].load());return v?v:fallback;}
void invalidateCheck();
bool sourceMuted(){return mute||knobs[InputOff]||knobs[EffectOff];}
API int configure(float* p,const float* spk,const wchar_t* index){
 if(!p)return 0;
 for(int i=0;i<ControlCount;i++)if(!isfinite(p[i])||(p[i]!=0&&(p[i]<controlLow[i]||p[i]>controlHigh[i])))return 0;
 for(int i=0;i<ControlCount;i++)knobs[i]=p[i]!=0?clamp(p[i],controlLow[i],controlHigh[i]):0;
 if(sourceMuted())invalidateCheck();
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
 void run(float* data,int n,float inputLevel,const float* draft=nullptr){
  float v[ControlCount];for(int j=0;j<ControlCount;j++)v[j]=knobs[j];
  if(draft)copy_n(draft,12,v+PostGain);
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
   data[i]=v[EffectOff]||!isfinite(y)?0.f:clamp(y,-1.f,1.f);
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
