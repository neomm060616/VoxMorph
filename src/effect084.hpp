#pragma once
#include <pluginterfaces/vst/ivstaudioprocessor.h>
namespace fx084 {
using namespace Steinberg;
using namespace Steinberg::Vst;
using isolated084::Handle;
constexpr unsigned hop=240, slots=16, lead=6;
struct Frame {
 wchar_t path[32768];
 atomic<unsigned> stop,ready,w,r,error,latency;
 float input[slots][hop],output[slots][hop];
};
static_assert(atomic<unsigned>::is_always_lock_free);
struct Mapping {
 Frame* f=nullptr;
 ~Mapping(){if(f)UnmapViewOfFile(f);}
};
struct Host: FUnknown {
 tresult PLUGIN_API queryInterface(const TUID id,void** ptr) override{
  *ptr=nullptr;if(memcmp(id,FUnknown_iid,16))return kNoInterface;
  *ptr=this;return kResultOk;
 }
 uint32 PLUGIN_API addRef()override{return 1;}
 uint32 PLUGIN_API release()override{return 1;}
};
struct Effect {
 Host host;
 HMODULE module=nullptr;
 IPluginFactory* factory=nullptr;
 IComponent* component=nullptr;
 IAudioProcessor* processor=nullptr;
 bool loaded=false,init=false,on=false,processing=false;
 int channels=0;
 using Init=bool(*)();
 ~Effect(){
  if(processing)processor->setProcessing(false);
  if(on)component->setActive(false);
  if(processor)processor->release();
  if(init)component->terminate();
  if(component)component->release();
  if(factory)factory->release();
  if(module){
   auto exit=(Init)GetProcAddress(module,"ExitDll");if(loaded&&exit)exit();
   FreeLibrary(module);
  }
 }
 bool load(const wchar_t* path){
  module=LoadLibraryExW(path,nullptr,0x900);if(!module)return false;
  auto entry=(Init)GetProcAddress(module,"InitDll");
  if(entry&&!entry())return false;
  loaded=true;
  auto get=(IPluginFactory*(*)())GetProcAddress(module,"GetPluginFactory");
  if(!get||!(factory=get()))return false;
  int n=factory->countClasses();if(n<1||n>512)return false;
  for(int i=0;i<n;i++){
   PClassInfo info{};
   if(factory->getClassInfo(i,&info)!=kResultOk)return false;
   if(!strncmp(info.category,kVstAudioEffectClass,sizeof(info.category))){
    if(factory->createInstance(info.cid,IComponent_iid,(void**)&component)!=kResultOk)return false;
    break;
   }
  }
  if(!component||component->initialize(&host)!=kResultOk)return false;
  init=true;
  if(component->queryInterface(IAudioProcessor_iid,(void**)&processor)!=kResultOk||!processor||
     processor->canProcessSampleSize(kSample32)!=kResultOk||
     component->getBusCount(kAudio,kInput)!=1||component->getBusCount(kAudio,kOutput)!=1)return false;
  for(int c:{1,2}){
   SpeakerArrangement in=c==1?SpeakerArr::kMono:SpeakerArr::kStereo,out=in;
   if(processor->setBusArrangements(&in,1,&out,1)!=kResultOk)continue;
   BusInfo a{},b{};
   if(component->getBusInfo(kAudio,kInput,0,a)==kResultOk&&component->getBusInfo(kAudio,kOutput,0,b)==kResultOk&&a.channelCount==c&&b.channelCount==c){channels=c;break;}
  }
  ProcessSetup setup{kRealtime,kSample32,hop,48000.};
  if(!channels||processor->setupProcessing(setup)!=kResultOk||
     component->activateBus(kAudio,kInput,0,true)!=kResultOk||
     component->activateBus(kAudio,kOutput,0,true)!=kResultOk||
     component->setActive(true)!=kResultOk)return false;
  on=true;processing=processor->setProcessing(true)==kResultOk;
  return processing;
 }
 bool run(const float* in,float* out){
  float a[2][hop],b[2][hop]={};float* src[]={a[0],a[1]},*dst[]={b[0],b[1]};
  for(int c=0;c<channels;c++)copy_n(in,hop,src[c]);
  AudioBusBuffers input,output;
  input.numChannels=output.numChannels=channels;input.channelBuffers32=src;output.channelBuffers32=dst;
  ProcessData data;data.processMode=kRealtime;data.symbolicSampleSize=kSample32;
  data.numInputs=data.numOutputs=1;data.inputs=&input;data.outputs=&output;data.numSamples=hop;
  if(processor->process(data)!=kResultOk)return false;
  for(unsigned i=0;i<hop;i++){
   float y=channels==1?b[0][i]:(b[0][i]+b[1][i])*.5f;
   if(!isfinite(y))return false;
   out[i]=clamp(y,-1.f,1.f);
  }
  return true;
 }
};
API int effectChild084(HANDLE file,HANDLE request,HANDLE response,HANDLE owner){
 SetErrorMode(3);
 Mapping map;map.f=(Frame*)MapViewOfFile(file,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
 if(!map.f)return 1;
 Frame& f=*map.f;
 try{
  Effect plugin;
  if(!plugin.load(f.path)){f.error=1;return 2;}
  unsigned latency=plugin.processor->getLatencySamples();
  if(latency>48000){f.error=2;return 3;}
  f.latency=latency;f.ready=1;SetEvent(response);
  HANDLE events[]={owner,request};
  unsigned seq=0;
  SetThreadPriority(GetCurrentThread(),THREAD_PRIORITY_ABOVE_NORMAL);
  while(WaitForMultipleObjects(2,events,FALSE,INFINITE)==WAIT_OBJECT_0+1&&!f.stop){
   while(seq!=f.w&&!f.stop){
    if(!plugin.run(f.input[seq%slots],f.output[seq%slots])||plugin.processor->getLatencySamples()!=latency){
     f.error=3;return 4;
    }
    f.r=++seq;
   }
  }
  return 0;
 }catch(...){f.error=4;return 5;}
}
struct Rack {
 Handle file,request,response,owner,process,job;
 Mapping map;
 ULONGLONG started=0;
 unsigned index=0,seq=0;
 bool ready=false;
 ~Rack(){
  if(map.f)map.f->stop=1;
  if(request.h)SetEvent(request.h);
  if(process.h&&WaitForSingleObject(process.h,250)!=WAIT_OBJECT_0)TerminateProcess(process.h,1);
 }
 void launch(const wstring& path,const wstring& exe){
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  file.h=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Frame),nullptr);
  request.h=CreateEventW(&sa,FALSE,FALSE,nullptr);response.h=CreateEventW(&sa,FALSE,FALSE,nullptr);
  owner.h=OpenProcess(SYNCHRONIZE,TRUE,GetCurrentProcessId());
  if(!file.h||!request.h||!response.h||!owner.h)throw 1;
  map.f=(Frame*)MapViewOfFile(file.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
  if(!map.f)throw 1;
  new(map.f)Frame{};copy(path.begin(),path.end(),map.f->path);
  isolated084::spawn084(exe.substr(0,exe.find_last_of(L"\\/")),exe,L"\""+exe+L"\" --effect-084",file,request,response,owner,job,process);
  started=GetTickCount64();
 }
 bool apply(Packet& p){
  Frame& f=*map.f;
  if(f.error||WaitForSingleObject(process.h,0)!=WAIT_TIMEOUT)return false;
  if(!f.ready){fill_n(p.data,p.n,0.f);return GetTickCount64()-started<8000;}
  for(int i=0;i<p.n;i++){
   if(!index&&seq>=lead&&f.r<=seq-lead)return false;
   f.input[seq%slots][index]=p.data[i];
   float y=seq<lead?0:f.output[(seq-lead)%slots][index];
   if(!isfinite(y)||abs(y)>1.f)return false;
   p.data[i]=y;
   if(++index==hop){
    index=0;f.w=++seq;SetEvent(request.h);
   }
  }
  return true;
 }
};
static Rack* rack=nullptr;
static wstring selected,program;
API int effectSelect084(const wchar_t* path,const wchar_t* exe){
 if(active||!exe||!path||wcslen(path)>=32768)return 0;
 selected=path;program=exe;return 1;
}
inline void close(){delete rack;rack=nullptr;}
inline bool open(){
 if(selected.empty())return true;
 try{rack=new Rack;rack->launch(selected,program);return true;}catch(...){close();return false;}
}
inline unsigned delay(){return rack?lead*hop+min(48000u,rack->map.f->latency.load()):0;}
API int effectState084(){return !rack?0:rack->map.f->ready?int(delay()):-1;}
}
