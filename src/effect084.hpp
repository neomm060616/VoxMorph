#pragma once
#include <pluginterfaces/vst/ivstaudioprocessor.h>
#include <map>
#include <pluginterfaces/base/ibstream.h>
#include <pluginterfaces/vst/ivsteditcontroller.h>
#include <pluginterfaces/vst/ivstparameterchanges.h>
#include <pluginterfaces/vst/ivsthostapplication.h>
#include <pluginterfaces/gui/iplugview.h>
namespace fx084 {
using namespace Steinberg;
using namespace Steinberg::Vst;
using isolated084::Handle;
constexpr unsigned hop=240, slots=16, lead=6;
#include "effect_controller084.hpp"
#include "effect_state084.hpp"
struct Frame {
 StateTransfer084 state;
 Panel panel;
 wchar_t path[32768];
 atomic<unsigned> stop,ready,w,r,error,latency;
 float input[slots][hop],output[slots][hop];
};
static_assert(atomic<unsigned>::is_always_lock_free);
struct Mapping {
 Frame* f=nullptr;
 ~Mapping(){if(f)UnmapViewOfFile(f);}
};
struct Effect {
 Host host;Controller controller;Changes changes;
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
  controller.shutdown();
  if(processor)processor->release();
  if(init)component->terminate();
  if(component)component->release();
  if(factory)factory->release();
  if(module){
   auto exit=(Init)GetProcAddress(module,"ExitDll");if(loaded&&exit)exit();
   FreeLibrary(module);
  }
 }
 bool load(const wchar_t* path,Panel& panel,StateTransfer084& state){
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
    memcpy(panel.cid,info.cid,16);
    if(factory->createInstance(info.cid,IComponent_iid,(void**)&component)!=kResultOk)return false;
    break;
   }
  }
  if(!component||component->initialize(&host)!=kResultOk)return false;
  init=true;
  if(component->queryInterface(IAudioProcessor_iid,(void**)&processor)!=kResultOk||!processor||
     processor->canProcessSampleSize(kSample32)!=kResultOk||
     component->getBusCount(kAudio,kInput)!=1||component->getBusCount(kAudio,kOutput)!=1)return false;
  controller.setup(component,factory,host,panel);
  if(state.command==3){if(!state.restore(component,controller))return false;state.command=0;}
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
  changes.pull(*controller.panel);data.inputParameterChanges=&changes;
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
  if(!plugin.load(f.path,f.panel,f.state)){f.error=1;return 2;}
  unsigned latency=plugin.processor->getLatencySamples();
  if(latency>48000){f.error=2;return 3;}
  f.latency=latency;f.ready=1;SetEvent(response);
  HANDLE events[]={owner,request};
  atomic<bool> done{false};
  thread audio([&]{
   try{
    unsigned seq=0;
    SetThreadPriority(GetCurrentThread(),THREAD_PRIORITY_ABOVE_NORMAL);
    while(WaitForMultipleObjects(2,events,FALSE,INFINITE)==WAIT_OBJECT_0+1&&!f.stop){
     while(seq!=f.w&&!f.stop){
      if(!plugin.run(f.input[seq%slots],f.output[seq%slots])||plugin.processor->getLatencySamples()!=latency){
       f.error=3;f.stop=1;break;
      }
      f.r=++seq;
     }
    }
   }catch(...){f.error=4;}
   done=true;
  });
  try{
   while(!done&&!f.stop){
    MsgWaitForMultipleObjects(1,&owner,FALSE,10,QS_ALLINPUT);
    MSG msg;
    for(int i=0;i<100&&PeekMessageW(&msg,nullptr,0,0,PM_REMOVE);i++){
     TranslateMessage(&msg);DispatchMessageW(&msg);
    }
    plugin.controller.tick();
    if(f.state.command==1)f.state.command=f.state.save(plugin.component,plugin.controller)?2:-1;
   }
  }catch(...){f.error=4;}
  f.stop=1;SetEvent(request);audio.join();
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
 void launch(const wstring& path,const wstring& exe,const vector<unsigned char>& saved){
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  file.h=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Frame),nullptr);
  request.h=CreateEventW(&sa,FALSE,FALSE,nullptr);response.h=CreateEventW(&sa,FALSE,FALSE,nullptr);
  owner.h=OpenProcess(SYNCHRONIZE,TRUE,GetCurrentProcessId());
  if(!file.h||!request.h||!response.h||!owner.h)throw 1;
  map.f=(Frame*)MapViewOfFile(file.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
  if(!map.f)throw 1;
  new(map.f)Frame{};copy(path.begin(),path.end(),map.f->path);
  if(!saved.empty()){
   auto& transfer=map.f->state;
   memcpy(transfer.cid,saved.data(),16);
   memcpy(&transfer.componentSize,saved.data()+16,4);
   transfer.editorSize=int(saved.size())-20-transfer.componentSize;
   if(!transfer.valid())throw 1;
   memcpy(transfer.bytes,saved.data()+20,saved.size()-20);
   transfer.command=3;
  }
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
// Control-thread changes only while the audio graph is stopped. No allocation in applyChain.
constexpr int maxChain=4;
static Rack* chain[maxChain]{};
static Rack*& rack=chain[0];
static vector<wstring> selected;
static wstring program;
static int focus=0;
static vector<unsigned char> startupState084[maxChain];
API int fxStartupState084(int index,const unsigned char* bytes,int size){
 if(active||rack||index<0||index>=int(selected.size())||!bytes||size<=20||size>maxState084+20)return 0;
 int n;memcpy(&n,bytes+16,4);if(n<=0||n>size-20)return 0;
 startupState084[index].assign(bytes,bytes+size);return 1;
}
API int effectSelect084(const wchar_t* path,const wchar_t* exe){
 if(active||rack||!exe||!path||wcslen(path)>=32768)return 0;
 for(auto& state:startupState084)state.clear();
 selected.clear();focus=0;program=exe;
 if(*path)selected.emplace_back(path);
 return 1;
}
API int effectAppend084(const wchar_t* path){
 if(active||rack||selected.empty()||selected.size()>=maxChain||!path||!*path||wcslen(path)>=32768)return 0;
 selected.emplace_back(path);return 1;
}
API int fxFocus084(int index){
 if(index<0||index>=int(selected.size()))return 0;
 focus=index;return 1;
}
inline void close(){
 for(auto& slot:chain){delete slot;slot=nullptr;}
}
inline bool open(){
 if(rack)return false;
 try{
  for(size_t i=0;i<selected.size();i++){
   chain[i]=new Rack;chain[i]->launch(selected[i],program,startupState084[i]);
  }
  return true;
 }catch(...){close();return false;}
}
inline unsigned delay(){
 unsigned frames=0;
 for(auto slot:chain)if(slot)frames+=lead*hop+min(48000u,slot->map.f->latency.load());
 return frames;
}
inline bool healthy(Rack* slot){
 auto f=slot->map.f;
 return !f->error&&!f->stop&&WaitForSingleObject(slot->process.h,0)==WAIT_TIMEOUT;
}
API int effectState084(){
 for(auto slot:chain)if(slot&&(!healthy(slot)||!slot->map.f->ready))return -1;
 return int(delay());
}
inline bool applyChain(Packet& p){
 bool ready=true;
 for(auto slot:chain)if(slot){
  if(!healthy(slot))return false;
  if(!slot->map.f->ready){
   if(GetTickCount64()-slot->started>=8000)return false;
   ready=false;
  }
 }
 if(!ready){fill_n(p.data,p.n,0.f);return true;}
 for(auto slot:chain)if(slot&&!slot->apply(p))return false;
 return true;
}
inline Panel* panel(){
 auto slot=chain[focus];
 return slot&&healthy(slot)&&slot->map.f->ready?&slot->map.f->panel:nullptr;
}
API int fxRequestState084(){
 if(!panel())return 0;
 auto& t=chain[focus]->map.f->state;
 if(t.command==1)return 0;
 t.command=1;return 1;
}
API int fxReadState084(unsigned char* dst,int capacity){
 if(!panel())return -1;
 auto& t=chain[focus]->map.f->state;
 if(t.command==1)return 0;
 if(t.command!=2)return -1;
 int a=t.componentSize,b=t.editorSize;
 if(a<=0||a>maxState084||b<0||b>maxState084-a)return -1;
 if(!dst)return 20+a+b;
 if(capacity<20+a+b)return -1;
 memcpy(dst,t.cid,16);memcpy(dst+16,&a,4);memcpy(dst+20,t.bytes,a+b);
 return 20+a+b;
}
API int fxCount084(unsigned char* cid){
 auto p=panel();if(!p)return -1;
 if(cid)memcpy(cid,p->cid,16);return clamp(p->count,0,maxParams);
}
API int fxParam084(int i,wchar_t* label,unsigned* id,int* steps,int* reset){
 auto p=panel();if(!p||i<0||i>=clamp(p->count,0,maxParams))return -1;
 auto& s=p->slot[i];
 if(label){copy_n(s.title,128,label);label[128]=0;}
 if(id)*id=s.id;if(steps)*steps=s.steps;if(reset)*reset=s.reset;
 return s.current.load();
}
API int fxWrite084(int i,int value){
 auto p=panel();if(!p||i<0||i>=clamp(p->count,0,maxParams)||value<0||value>scale)return 0;
 auto& s=p->slot[i];
 if(s.receipt==1)return 0;
 s.receipt=1;s.request=value;return 1;
}
API int fxReceipt084(int i){
 auto p=panel();if(!p||i<0||i>=clamp(p->count,0,maxParams))return -2;
 return p->slot[i].receipt.load();
}
API int fxLaneMode084(){
 auto p=panel();return p?p->lane.mode.load():-2;
}
API int fxLaneStop084(){
 auto p=panel();if(!p)return 0;
 auto& mode=p->lane.mode;
 int m=mode.load();
 for(;;){
  if(m!=1&&m!=2&&m!=3&&m!=4)return 0;
  int next=m==2?7:8;
  if(mode.compare_exchange_weak(m,next))return 1;
 }
}
API int fxLaneStart084(int index,const int* data,int n){
 auto p=panel();if(!p||index<0||index>=min(maxParams,p->count))return 0;
 auto& lane=p->lane;
 if(p->slot[index].receipt==1)return 0;
 if(data){
  if(n<3||n>1+2*laneCapacity||n%2!=1||data[0]<1||data[0]>720000||data[1]!=0)return 0;
  for(int j=1;j<n;j+=2)
   if(data[j]<0||data[j]>=data[0]||(j>1&&data[j]<=data[j-2])||data[j+1]<0||data[j+1]>scale)return 0;
 }else if(n!=0)return 0;
 int expected=lane.mode.load();
 for(;;){
  if(expected==1||expected==2||expected==3||expected==4||expected==7||expected==8||expected==9)return 0;
  if(lane.mode.compare_exchange_weak(expected,9,std::memory_order_acq_rel,std::memory_order_acquire))break;
 }
 lane.index=index;lane.count=0;lane.duration=0;
 if(data){
  lane.duration=data[0];
  for(int j=1;j<n;j+=2){lane.time[lane.count]=data[j];lane.value[lane.count++]=data[j+1];}
 }
 lane.mode=data?3:1;return 1;
}
API int fxLaneRead084(int* data,int capacity){
 auto p=panel();if(!p||p->lane.mode!=5||!data)return 0;
 auto& lane=p->lane;int count=lane.count;
 if(count<1||count>laneCapacity||capacity<1+count*2)return 0;
 data[0]=lane.duration;
 for(int i=0;i<count;i++){data[1+2*i]=lane.time[i];data[2+2*i]=lane.value[i];}
 return 1+count*2;
}
API int fxEditor084(int cmd){
 auto p=panel();if(!p)return 0;
 if(cmd&&p->editor>0)p->command=cmd;
 return p->editor.load();
}
}
