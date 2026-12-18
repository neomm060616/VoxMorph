#pragma once
// Windows adaptation of mobile-rvc rvc_engine.cpp (MIT, see vendor/mobile-rvc).
#define ORT_API_MANUAL_INIT
#include "../vendor/ort/onnxruntime_cxx_api.h"
#include "../vendor/mobile-rvc/pitch.hpp"
#include <dxgi.h>
#include <random>
#include <memory>
#include <cstring>
#include <string>

#include "retrieval.hpp"
namespace vc {
constexpr int window=9680, frame=400;
inline HMODULE runtimeHandle=nullptr;
inline int nvidia(){
 IDXGIFactory* factory=nullptr;
 if(FAILED(CreateDXGIFactory(__uuidof(IDXGIFactory),(void**)&factory)))return -1;
 int index=-1;IDXGIAdapter* adapter=nullptr;
 for(UINT i=0;factory->EnumAdapters(i,&adapter)==S_OK;i++){
  DXGI_ADAPTER_DESC desc{};
  if(SUCCEEDED(adapter->GetDesc(&desc))&&desc.VendorId==0x10de){
   index=i;
   fprintf(stderr,"DirectML device %d %ls\n",index,desc.Description);
  }
  adapter->Release();if(index>=0)break;
 }
 factory->Release();return index;
}
inline void loadRuntime(const std::wstring& path){
 static HMODULE module=nullptr;
 if(module)return;
 HMODULE h=LoadLibraryExW(path.c_str(),nullptr,LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR|LOAD_LIBRARY_SEARCH_SYSTEM32);
 if(!h)throw std::runtime_error("onnxruntime.dll");
 auto entry=(decltype(&OrtGetApiBase))GetProcAddress(h,"OrtGetApiBase");
 auto api=entry?entry()->GetApi(ORT_API_VERSION):nullptr;
 if(!api){FreeLibrary(h);throw std::runtime_error("ORT 1.22.1");}
 Ort::InitApi(api);module=runtimeHandle=h;
}
struct Model {
 Ort::Env env{ORT_LOGGING_LEVEL_ERROR,"VoxMorph"};
 Ort::SessionOptions opts;
 Ort::Session enc{nullptr},gen{nullptr};
 Ort::MemoryInfo mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
 std::vector<float> history=std::vector<float>(window*3+48),samples=std::vector<float>(window);
 std::vector<int64_t> mask=std::vector<int64_t>(window,1);
 std::vector<float> features=std::vector<float>(60*768),noise=std::vector<float>(60*192),src=std::vector<float>(9600);
 float tail[800]{},kernel[49]{};
 bool gpu=false;
 int hop=6720,future=2880,alignment=0;
 double phase=0;
 float envelope=0,gate=0;
 std::mt19937 rng{772};
 std::normal_distribution<float> normal;
 Retrieval index;
 Model(const std::wstring& dir){
  opts.SetIntraOpNumThreads(opt(Threads,6));opts.SetInterOpNumThreads(1);
  opts.AddConfigEntry("session.intra_op.allow_spinning","0");
  opts.SetGraphOptimizationLevel(GraphOptimizationLevel::ORT_ENABLE_ALL);
  int id=knobs[Backend]==1?-1:nvidia();
  if(id<0&&knobs[Backend]==2)throw runtime_error("no NVIDIA adapter");
  if(id>=0){
   gpu=true;hop=chunkMs?chunkMs.load()*48:4320;future=1920;
   using Append=OrtStatus*(__stdcall*)(OrtSessionOptions*,int);
   auto append=(Append)GetProcAddress(runtimeHandle,"OrtSessionOptionsAppendExecutionProvider_DML");
   if(!append)throw std::runtime_error("DML unavailable");
   opts.DisableMemPattern();opts.SetExecutionMode(ExecutionMode::ORT_SEQUENTIAL);
   try{Ort::ThrowOnError(append(opts,id));}catch(const Ort::Exception&){throw runtime_error("DML unavailable");}
  }
  Ort::ThrowOnError(Ort::GetApi().AddFreeDimensionOverrideByName(opts,"batch",1));
  Ort::ThrowOnError(Ort::GetApi().AddFreeDimensionOverrideByName(opts,"time",9680));
  enc=Ort::Session(env,(dir+L"\\content.onnx").c_str(),opts);
  gen=Ort::Session(env,(dir+L"\\voice.onnx").c_str(),opts);
  if(enc.GetInputCount()!=2||gen.GetInputCount()!=4)throw std::runtime_error("model inputs");
  double sum=0;
  for(int k=-24;k<=24;k++){
   double w=.5+.5*cos(k*3.14159265359/24);
   sum+=kernel[k+24]=float(w*(k?sin(k*.31*3.14159265359)/(k*3.14159265359):.31));
  }
  for(auto &v:kernel)v/=float(sum);
 }
 template<typename T> Ort::Value tensor(T* p,std::initializer_list<int64_t> shape){
  size_t n=1;for(auto d:shape)n*=d;
  return Ort::Value::CreateTensor<T>(mem,p,n,shape.begin(),shape.size());
 }
 static float* result(Ort::Value& v,std::vector<int64_t> shape){
  auto info=v.GetTensorTypeAndShapeInfo();
  if(info.GetElementType()!=ONNX_TENSOR_ELEMENT_DATA_TYPE_FLOAT||info.GetShape()!=shape)throw std::runtime_error("shape");
  return v.GetTensorMutableData<float>();
 }
 void convert(const float* in,float* out){
  // 48 kHz capture -> filtered 16 kHz context, 30 ContentVec frames.
  memmove(history.data(),history.data()+hop,(history.size()-hop)*sizeof(float));
  std::copy_n(in,hop,history.end()-hop);
  for(int i=0;i<window;i++){
   float a=0;for(int k=0;k<49;k++)a+=history[3*i+k]*kernel[k];
   samples[i]=a;
  }
  int keep=opt(Context,605)*16;
  if(keep<window)fill_n(samples.data(),window-max(keep,4000),0.f);
  std::vector<double> x(samples.begin(),samples.end());
  rvc::PitchAcParams cfg;cfg.time_step=.010;cfg.pitch_floor=60;
  double first=0;
  bool alt=knobs[PitchAlgo]>0;
  decltype(rvc::pitch_ac(x.data(),x.size(),16000,cfg,&first)) f;
  if(!alt)f=rvc::pitch_ac(x.data(),x.size(),16000,cfg,&first);
  float ratio=exp2f(modelShift.load()/12.f),threshold=powf(10.f,gateDb.load()/10.f);
  int64_t pitch[60];float hz[60];
  for(int i=0;i<60;i++){
   int at=(int)std::round((i*.01+.005-first)*100);
   hz[i]=alt?yin(samples.data()+clamp(i*160-214,0,window-588)):f.empty()?0:float(f[std::clamp(at,0,(int)f.size()-1)]);
   hz[i]*=ratio; // Pitch conditioning only, +4 semitones by default
   float mel=1127*log1pf(hz[i]/700);
   const float lo=1127*log1pf(50.f/700),hi=1127*log1pf(1100.f/700);
   pitch[i]=(int64_t)std::nearbyint(std::clamp((mel-lo)*254/(hi-lo)+1,1.f,255.f));
  }
  const char* cn[]={"input_values","attention_mask"},*co[]={"hidden_states"};
  Ort::Value ci[]={tensor(samples.data(),{1,window}),tensor(mask.data(),{1,window})};
  auto hidden=enc.Run(Ort::RunOptions{nullptr},cn,ci,2,co,1);
  float* h=result(hidden[0],{1,30,768});
  for(int i=0;i<30;i++){index.apply(h+i*768);for(int j=0;j<2;j++)copy_n(h+i*768,768,features.data()+(2*i+j)*768);}
  // Preserve excitation phase at next hop. Speaker and NSF merge weights live in the ONNX graph.
  double p=phase;
  for(int i=0;i<24;i++){
   double step=hz[i+36]/40000.;
   for(int j=0;j<frame;j++){
    p+=step;p-=floor(p);
    src[i*frame+j]=step?float(.1*sin(6.283185307*p)+.003*normal(rng)):normal(rng)/30;
   }
   if(i+1==hop/480)phase=p;
  }
  for(auto& a:noise)a=normal(rng);
  const char* gn[]={"phone","pitch","noise","source"},*go[]={"audio"};
  Ort::Value gi[]={tensor(features.data(),{1,60,768}),tensor(pitch,{1,60}),tensor(noise.data(),{1,192,60}),tensor(src.data(),{1,1,9600})};
  auto wave=gen.Run(Ort::RunOptions{nullptr},gn,gi,4,go,1);
  auto y=result(wave[0],{1,1,9600});
  for(int j=0;j<9600;j++)if(!std::isfinite(y[j]))throw std::runtime_error("non-finite");
  // Keep the full decoder context, 10-20 ms overlap, 10 ms SOLA search.
  int left=9600-(hop+future)*5/6;
  y+=left;
  int blend=std::clamp(blendMs.load()*40,0,800);
  int best=0;double score=-1e30;
  for(int k=0;k<=400;k++){
   double num=0,den=1e-8;
   for(int j=0;j<blend;j++){double z=y[k+j];num+=z*tail[j];den+=z*z;}
   double s=num/sqrt(den);if(s>score){score=s;best=k;}
  }
  alignment=best*6/5;
  y+=best;
  for(int i=0;i<blend;i++){
   float w=.5f-.5f*cosf(3.14159265f*i/(blend-1));y[i]=tail[i]*(1-w)+y[i]*w;
  }
  std::copy_n(y+hop*5/6,800,tail);
  int offset=9600-(hop+future)/3-320;
  double energy=0;
  for(int j=offset;j<offset+480;j++)energy+=samples[j]*samples[j];
  for(int i=0;i<hop;i++){
   int j=i*5/6;float t=(i*5%6)/6.f;
   // Use the aligned input envelope only to suppress hallucinations in silent blocks.
   if(i%3==0){
    int k=i/3;
    energy+=samples[offset+480+k]*samples[offset+480+k]-samples[offset+k]*samples[offset+k];
    envelope=std::max(float(energy/480),envelope*.994f);
   }
   float goal=std::clamp((envelope-threshold)/(threshold*3),0.f,1.f);
   gate+=(goal>gate?.007f:.0015f)*(goal-gate);
   out[i]=gate*std::clamp(y[j]+t*(y[j+1]-y[j]),-.99f,.99f);
  }
 }
};
}




