#pragma once
// R51 stage 3B-1: capture-host prototype. Optional until wiring is validated;
// input capture can be moved to a child process while output devices remain
// in VoiceCore. This header is included from audio.cpp after callback().
#include "host084.hpp"
#include "output_host084.hpp"
#include <string>
#include <atomic>
#include <thread>
#include <algorithm>
#include <functional>
namespace cap084 {
using namespace host084;
static bool writeAll(HANDLE h,const void* p,size_t n){
 const char* c=(const char*)p;
 while(n){DWORD w=0;if(!WriteFile(h,c,(DWORD)n,&w,nullptr)||!w)return false;c+=w;n-=w;}
 return true;
}
static bool readAll(HANDLE h,void* p,size_t n){
 char* c=(char*)p;
 while(n){DWORD r=0;if(!ReadFile(h,c,(DWORD)n,&r,nullptr)||!r)return false;c+=r;n-=r;}
 return true;
}
static bool readAllTimed(HANDLE h,void* p,size_t n,DWORD timeoutMs){
 char* c=(char*)p;ULONGLONG start=GetTickCount64();
 while(n){
  DWORD avail=0;if(!PeekNamedPipe(h,nullptr,0,nullptr,&avail,nullptr))return false;
  if(avail){
   DWORD r=0,take=(DWORD)min<size_t>(n,avail);
   if(!ReadFile(h,c,take,&r,nullptr)||!r)return false;c+=r;n-=r;
  }else{
   if(GetTickCount64()-start>timeoutMs)return false;
   Sleep(1);
  }
 }
 return true;
}
struct HostCaptureContext {
 Ring<16>* ring=nullptr;
 std::atomic<uint32_t>* seq=nullptr;
 std::atomic<uint64_t>* progress=nullptr;
 uint32_t streamId=1;
 uint32_t channels=1;
 uint32_t generation=1;
};
static void hostCaptureCallback(ma_device* d,void*,const void* input,ma_uint32 count){
 auto* c=(HostCaptureContext*)d->pUserData;
 if(!c||!c->ring||!c->seq||!input||!count||!c->channels)return;
 if(c->progress)c->progress->store(GetTickCount64(),std::memory_order_relaxed);
 uint32_t offset=0,maxFramesForChannel=maxFrames/c->channels;
 while(count&&maxFramesForChannel){
  uint32_t n=min(count,maxFramesForChannel);
  host084::Block b{};
  b.header.version=protocolVersion;b.header.streamId=c->streamId;b.header.generation=c->generation;
  b.header.seq=c->seq->fetch_add(1);b.header.qpc=GetTickCount64();
  b.header.rate=48000;b.header.frames=n;b.header.channels=c->channels;b.header.format=1;
  b.header.sourceFrame=(int64_t)(b.header.seq-1)*n;
  copy_n((const float*)input+offset*c->channels,n*c->channels,b.samples);
  c->ring->push(b);
  offset+=n;count-=n;
 }
}
static void pushStereoFeed(Feed& feed,const host084::Block& b){
 if(b.header.channels!=2||b.header.frames>maxFrames/2)return;
 StereoBlock s;s.n=(int)b.header.frames;s.generation=0;
 for(uint32_t i=0;i<b.header.frames;i++)s.data[i]={b.samples[2*i],b.samples[2*i+1]};
 if(!feed.fifo.put(s))feed.over++;
}
struct HostOutputPlayer {
 hostout084::OutputBridge* bridge=nullptr;
  std::atomic<uint64_t>* progress=nullptr;
 host084::Block cur{},x{},y{};
 int water=4,extra=0;
 uint32_t idx=0,gen=0;
 bool have=false,ready=false;
 Pair xp{},yp{};float phase=0;
 void reset(){have=false;ready=false;phase=0;idx=0;}
 bool take(Pair& v,uint32_t want){
  while(!have||idx>=cur.header.frames||cur.header.generation!=want){
   if(!bridge->ring.pop(cur))return false;
   have=true;idx=0;
   if(cur.header.channels!=2||cur.header.frames>240||cur.header.generation!=want){
    have=false;return false;
   }
  }
  v={cur.samples[2*idx],cur.samples[2*idx+1]};idx++;return true;
 }
 void render(ma_device* d,void* raw,ma_uint32 count){
  float* dst=(float*)raw;fill_n(dst,2*count,0.f);
  auto* p=(HostOutputPlayer*)d->pUserData;
  if(!p||!p->bridge)return;
  if(p->progress)p->progress->store(GetTickCount64(),std::memory_order_relaxed);
  p->bridge->tick.store(GetTickCount64(),memory_order_release);
  uint32_t want=p->bridge->generation.load(memory_order_acquire);
  if(!p->bridge->gate.load(memory_order_acquire)||want!=p->gen){
   p->reset();
   host084::Block stale;
   while(p->bridge->ring.pop(stale)){}
   p->extra=0;p->gen=want;return;
  }
  int level=(int)p->bridge->ring.size();
  int target=min(10,p->water+p->extra);
  if(!p->ready){
   if(level<target)return;
   if(!p->take(p->xp,want)||!p->take(p->yp,want)){
    p->bridge->under.fetch_add(1);p->reset();return;
   }
   p->phase=0;p->ready=true;
  }
  int adjust=clamp((level-target+1)*160,-800,800);
  p->bridge->ppm.store(int32_t(adjust),memory_order_relaxed);
  for(ma_uint32 j=0;j<count;j++){
   while(p->phase>=1){
    p->xp=p->yp;
    if(!p->take(p->yp,want)){p->ready=false;p->extra=min(2,p->extra+1);p->bridge->under.fetch_add(1);fill_n(dst,2*count,0.f);return;}
    p->phase-=1;
   }
   auto v=sumPair(scale(p->xp,1-p->phase),scale(p->yp,p->phase));
   dst[2*j]=v.l;dst[2*j+1]=v.r;p->phase+=1+adjust*.000001f;
  }
  if(!p->bridge->gate.load(memory_order_acquire)||want!=p->bridge->generation.load(memory_order_acquire)){fill_n(dst,2*count,0.f);p->reset();return;}
  p->bridge->frames.fetch_add(count);
  p->bridge->lastWrite.store(GetTickCount64(),memory_order_release);
 }
};
static void hostOutputCallback(ma_device* d,void* raw,const void*,ma_uint32 count){
 auto* p=(HostOutputPlayer*)d->pUserData;
 if(p)p->render(d,raw,count);
}
struct CaptureHost {
 Ring<16>* ring=nullptr;
 hostout084::OutputHostMap* out=nullptr;
 HANDLE mapping=nullptr,outMapping=nullptr,pipe=INVALID_HANDLE_VALUE,job=nullptr,process=nullptr;
 std::thread reader;
 std::atomic<bool> stopReader{false};
 std::atomic<bool> hostUnresponsive{false};
 std::atomic<bool> updateGlobalFault{true};
 std::atomic<int> localFault{0};
 std::function<void(const float*,uint32_t)> onPrimary;
 bool running=false;
 DWORD pid=0,threadId=0;
 uint32_t sequence=0,lastId=0,lastTarget=0;
 uint64_t session=0,instance=0;
 uint32_t nextId(){return ++sequence;}
 void markHostFault(){
  hostUnresponsive=true;
  if(updateGlobalFault.load(std::memory_order_relaxed))fault=1;
  else localFault.store(1,std::memory_order_release);
 }
 bool sendCommand(uint32_t id,uint32_t target,bool& ok,DWORD timeoutMs=1500,bool markFault=true){
  if(pipe==INVALID_HANDLE_VALUE)return false;
  Command c{};c.h.version=protocolVersion;c.h.type=MsgCommand;c.h.bytes=sizeof(Command);
  c.h.session=session;c.h.instance=instance;c.h.command=id;c.revision=1;c.target=target;c.value=1;
  lastId=id;lastTarget=target;
  if(!writeAll(pipe,&c,sizeof(c)))return false;
  Reply r{};if(!readAllTimed(pipe,&r,sizeof(r),timeoutMs)){
   if(markFault)markHostFault();
   return false;
  }
  ok=r.status!=0&&r.h.command==id;
  return true;
 }
 bool startCheck(){
  if(pipe==INVALID_HANDLE_VALUE)return false;
  bool ok=false;
  return sendCommand(nextId(),CmdBeginCheck,ok)&&ok;
 }
 bool replayLast(bool& ok){
  if(pipe==INVALID_HANDLE_VALUE||!lastId)return false;
  return sendCommand(lastId,lastTarget,ok);
 }
 void shutdown(bool graceful){
  stopReader=true;
  if(reader.joinable())reader.join();
  if(graceful&&!hostUnresponsive.load()&&pipe!=INVALID_HANDLE_VALUE&&process){
   try{bool ok=false;sendCommand(nextId(),CmdStop,ok,1500,false);}catch(...){}
  }
  if(pipe!=INVALID_HANDLE_VALUE){CloseHandle(pipe);pipe=INVALID_HANDLE_VALUE;}
  if(process){
   DWORD waitMs=hostUnresponsive.load()?100:1000;
   if(WaitForSingleObject(process,waitMs)!=WAIT_OBJECT_0)TerminateProcess(process,0);
   CloseHandle(process);process=nullptr;
  }
  if(job){CloseHandle(job);job=nullptr;}
  hostout084::retireActiveMap(out);
  if(out){UnmapViewOfFile(out);out=nullptr;}
  if(outMapping){CloseHandle(outMapping);outMapping=nullptr;}
  if(ring){UnmapViewOfFile(ring);ring=nullptr;}
  if(mapping){CloseHandle(mapping);mapping=nullptr;}
  running=false;
  pid=0;
  threadId=0;
  hostUnresponsive=false;
 }
 bool start(const wchar_t* deviceId,bool exclusive,const wchar_t* auxId,int loopKind,const wchar_t* loopId,
  const hostout084::OutputHostConfig& outputs){
  if(running)return true;
  session=(uint64_t)GetCurrentProcessId()<<32|GetTickCount64();
  instance=(uint64_t)(uintptr_t)this;
  wchar_t self[1024]{};if(!GetModuleFileNameW(nullptr,self,1024))return false;
  std::wstring exe(self);auto slash=exe.find_last_of(L"\\/");
  if(slash==std::wstring::npos)return false;
  exe=exe.substr(0,slash+1)+L"VoxMorph.exe";
  std::wstring pipeName=L"\\\\.\\pipe\\voxcap-"+to_wstring(GetCurrentProcessId())+L"-"+to_wstring(GetTickCount64());
  pipe=CreateNamedPipeW(pipeName.c_str(),PIPE_ACCESS_DUPLEX,PIPE_TYPE_BYTE|PIPE_READMODE_BYTE|PIPE_WAIT,1,1<<20,1<<20,0,nullptr);
  if(pipe==INVALID_HANDLE_VALUE){shutdown(false);return false;}
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Ring<16>),nullptr);
  if(!mapping){shutdown(false);return false;}
  ring=(Ring<16>*)MapViewOfFile(mapping,FILE_MAP_ALL_ACCESS,0,0,sizeof(Ring<16>));
  if(!ring){shutdown(false);return false;}
  ZeroMemory(ring,sizeof(Ring<16>));
  outMapping=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(hostout084::OutputHostMap),nullptr);
  if(!outMapping){shutdown(false);return false;}
  out=(hostout084::OutputHostMap*)MapViewOfFile(outMapping,FILE_MAP_ALL_ACCESS,0,0,sizeof(hostout084::OutputHostMap));
  if(!out){shutdown(false);return false;}
  ZeroMemory(out,sizeof(hostout084::OutputHostMap));
  for(int b=0;b<5;b++)if(outputs.cfg[b].present)out->cfg[b]=outputs.cfg[b];
  std::wstring cmd=L"\""+exe+L"\" --audio-host \""+pipeName+L"\" "+to_wstring((uintptr_t)mapping)
   +L" \""+std::wstring(deviceId)+L"\" "+(exclusive?L"1":L"0")
   +L" \""+std::wstring(auxId?auxId:L"")+L"\" "+to_wstring(loopKind)
   +L" \""+std::wstring(loopId?loopId:L"")+L"\" "+to_wstring((uintptr_t)outMapping);
  job=CreateJobObjectW(nullptr,nullptr);
  JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
  limits.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
  if(!job||!SetInformationJobObject(job,JobObjectExtendedLimitInformation,&limits,sizeof(limits))){shutdown(false);return false;}
  STARTUPINFOW si{};si.cb=sizeof(si);PROCESS_INFORMATION pi{};
  if(!CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,TRUE,CREATE_NO_WINDOW|CREATE_SUSPENDED,nullptr,nullptr,&si,&pi)){
   shutdown(false);return false;
  }
  process=pi.hProcess;
  pid=pi.dwProcessId;
  threadId=pi.dwThreadId;
  if(!AssignProcessToJobObject(job,process)||ResumeThread(pi.hThread)==DWORD(-1)){
   TerminateProcess(process,0);CloseHandle(pi.hThread);shutdown(false);return false;
  }
  CloseHandle(pi.hThread);
  BOOL connected=ConnectNamedPipe(pipe,nullptr);
  if(!connected&&GetLastError()!=ERROR_PIPE_CONNECTED){shutdown(false);return false;}
  Hello hello{};hello.h.version=protocolVersion;hello.h.type=MsgHello;hello.h.bytes=sizeof(Hello);
  hello.h.session=session;hello.h.instance=instance;hello.capabilities=CapabilityControl|CapabilityCapture|CapabilityEmergency;
  hello.engineVersion=0x00000804;hello.rate=48000;hello.inChannels=1;hello.outChannels=2;hello.format=1;
  hello.endpoints=CapabilityCapture;hello.timebase=GetTickCount64();
  if(!writeAll(pipe,&hello,sizeof(hello))){shutdown(false);return false;}
  Hello ack{};if(!readAll(pipe,&ack,sizeof(ack))||ack.h.type!=MsgHelloAck||ack.h.bytes!=sizeof(Hello)
   ||ack.h.session!=session||ack.h.instance!=instance||(ack.capabilities&(CapabilityControl|CapabilityCapture))
    !=(CapabilityControl|CapabilityCapture)||ack.rate!=48000||ack.inChannels!=1||ack.format!=1){
   shutdown(false);return false;
  }
  bool started=false;if(!sendCommand(nextId(),CmdStart,started)||!started){shutdown(false);return false;}
  if(out)hostout084::publishActiveMap(out);
  hostUnresponsive=false;
  stopReader=false;
  reader=std::thread([this]{
   while(!stopReader){
    if(process&&WaitForSingleObject(process,0)==WAIT_OBJECT_0){markHostFault();break;}
    if(out){
     uint64_t hb=out->heartbeat.load(memory_order_acquire);
     if(hb&&GetTickCount64()-hb>1200){markHostFault();break;}
    }
    host084::Block b;
    if(ring->pop(b)){
     if(!validCaptureBlock(b))continue;
     if(b.header.streamId==1){if(onPrimary)onPrimary(b.samples,b.header.frames);else callback(nullptr,nullptr,b.samples,b.header.frames);}
     else if(b.header.streamId==2)pushStereoFeed(auxFeed,b);
     else if(b.header.streamId==3)pushStereoFeed(loopFeed,b);
     else if(b.header.streamId==4)checkLoop.addReceived(b.samples,b.header.frames);
    }else Sleep(1);
   }
  });
  running=true;return true;
 }
};
static CaptureHost* activeHost=nullptr;
static bool captureHostEnabled(){
 wchar_t v[16]{};DWORD n=GetEnvironmentVariableW(L"VOX_CAPTURE_HOST",v,16);
 // The primary microphone is owned by the capture host by default. Set
 // VOX_CAPTURE_HOST=0 as the explicit rollback to the old in-process capture.
 if(n>0&&v[0]==L'0')return false;
 return true;
}
static bool startCaptureHost(const wchar_t* deviceId,bool exclusive,const wchar_t* auxId,int loopKind,const wchar_t* loopId,
 const hostout084::OutputHostConfig& outputs){
 if(activeHost)return false;
 auto* h=new CaptureHost();
 if(!h->start(deviceId,exclusive,auxId,loopKind,loopId,outputs)){h->shutdown(false);delete h;return false;}
 activeHost=h;return true;
}
static void stopCaptureHost(){
 if(!activeHost)return;
 activeHost->shutdown(true);delete activeHost;activeHost=nullptr;
}
static bool startCheckHost(){
 return activeHost&&activeHost->startCheck();
}
}
API uint32_t audioHostPid084(){return cap084::activeHost?cap084::activeHost->pid:0;}
API uint32_t audioHostThreadId084(){return cap084::activeHost?cap084::activeHost->threadId:0;}
API int audioHostReplay084(){
 if(!cap084::activeHost)return 0;
 bool ok=false;return cap084::activeHost->replayLast(ok)&&ok?1:0;
}
API uint32_t audioHostApplied084(){return cap084::activeHost&&cap084::activeHost->out?cap084::activeHost->out->applied.load():0;}
API int audioHost084(const wchar_t* pipeName,HANDLE ringHandle,const wchar_t* primaryId,int exclusive,
 const wchar_t* auxId,int loopKind,const wchar_t* loopId,HANDLE outRingHandle){
 using namespace host084;
 using namespace cap084;
 HANDLE pipe=INVALID_HANDLE_VALUE;
 for(int i=0;i<300;i++){
  pipe=CreateFileW(pipeName,GENERIC_READ|GENERIC_WRITE,0,nullptr,OPEN_EXISTING,0,nullptr);
  if(pipe!=INVALID_HANDLE_VALUE)break;
  Sleep(10);
 }
 if(pipe==INVALID_HANDLE_VALUE)return 3;
 Ring<16>* ring=(Ring<16>*)MapViewOfFile(ringHandle,FILE_MAP_ALL_ACCESS,0,0,sizeof(Ring<16>));
 if(!ring){CloseHandle(pipe);return 4;}
 hostout084::OutputHostMap* outBridge=nullptr;
 auto cleanupViews=[&](){
  if(outBridge){UnmapViewOfFile(outBridge);outBridge=nullptr;}
  if(ring){UnmapViewOfFile(ring);ring=nullptr;}
  if(pipe!=INVALID_HANDLE_VALUE){CloseHandle(pipe);pipe=INVALID_HANDLE_VALUE;}
 };
 if(outRingHandle){
  outBridge=(hostout084::OutputHostMap*)MapViewOfFile(outRingHandle,FILE_MAP_ALL_ACCESS,0,0,sizeof(hostout084::OutputHostMap));
  if(!outBridge){cleanupViews();return 4;}
 }
 Hello hello{};
 if(!readAll(pipe,&hello,sizeof(hello))||hello.h.version!=protocolVersion||hello.h.type!=MsgHello||hello.h.bytes!=sizeof(Hello)
  ||hello.h.session==0||hello.h.instance==0||hello.rate!=48000||hello.inChannels!=1||hello.outChannels!=2||hello.format!=1
  ||(hello.capabilities&(CapabilityControl|CapabilityCapture))!=(CapabilityControl|CapabilityCapture)){
  cleanupViews();return 5;
 }
 Hello ack=hello;ack.h.type=MsgHelloAck;ack.h.bytes=sizeof(Hello);
 ack.capabilities=CapabilityControl|CapabilityCapture|CapabilityEmergency;
 ack.engineVersion=0x00000804;ack.rate=48000;ack.inChannels=1;ack.outChannels=2;ack.format=1;
 ack.endpoints=CapabilityCapture;
 if(!writeAll(pipe,&ack,sizeof(ack))){cleanupViews();return 6;}
 std::atomic<bool> heartbeatStop{false};
 std::thread heartbeat;
 std::atomic<uint64_t> progress{GetTickCount64()};
 if(outBridge)heartbeat=std::thread([&]{
  while(!heartbeatStop) {outBridge->heartbeat.store(progress.load(memory_order_relaxed),memory_order_release);Sleep(100);}
 });
 ma_context capCtx{};ma_device primaryDev{},auxDev{},loopDev{},checkDev{},outDev[5]{};
 ma_device_info* capIns=nullptr;ma_device_info* capOuts=nullptr;
 ma_uint32 capInCount=0,capOutCount=0;
 bool ctxReady=false,primaryOpen=false,auxOpen=false,loopOpen=false,checkOpen=false,emergency=false;
 bool outputOpen[5]{};
 HostOutputPlayer outputPlayer[5];
 std::atomic<uint32_t> seq{1};
 HostCaptureContext primaryCtx,auxCtx,loopCtx,checkCtx;
 primaryCtx.ring=ring;primaryCtx.seq=&seq;primaryCtx.progress=&progress;primaryCtx.streamId=1;primaryCtx.channels=1;
 auxCtx.ring=ring;auxCtx.seq=&seq;auxCtx.progress=&progress;auxCtx.streamId=2;auxCtx.channels=2;
 loopCtx.ring=ring;loopCtx.seq=&seq;loopCtx.progress=&progress;loopCtx.streamId=3;loopCtx.channels=2;
 checkCtx.ring=ring;checkCtx.seq=&seq;checkCtx.progress=&progress;checkCtx.streamId=4;checkCtx.channels=1;
 int busWater[5]={4,4,4,4,4};
 if(outBridge)for(int b=0;b<5;b++){
  outputPlayer[b].bridge=&outBridge->bus[b];
  outputPlayer[b].progress=&progress;
  if(outBridge->cfg[b].present)busWater[b]=outputPlayer[b].water=clamp(int(outBridge->cfg[b].water),2,10);
 }
 // Capture negotiation follows the send bus (CABLE, bus 3) when present.
 int streamWater=4;
 if(outBridge){
  if(outBridge->cfg[3].present)streamWater=busWater[3];
  else for(int b=0;b<5;b++)if(outBridge->cfg[b].present){streamWater=busWater[b];break;}
 }
 auto ensureContext=[&]()->bool{
  if(ctxReady)return true;
  ma_backend backend=ma_backend_wasapi;
  if(ma_context_init(&backend,1,nullptr,&capCtx)!=MA_SUCCESS)return false;
  if(ma_context_get_devices(&capCtx,&capOuts,&capOutCount,&capIns,&capInCount)!=MA_SUCCESS){
   ma_context_uninit(&capCtx);return false;
  }
  ctxReady=true;return true;
 };
 auto refreshDevices=[&]()->bool{
  return ctxReady&&ma_context_get_devices(&capCtx,&capOuts,&capOutCount,&capIns,&capInCount)==MA_SUCCESS;
 };
 auto findInput=[&](const wchar_t* id)->int{
  if(!id||!*id)return -1;
  for(ma_uint32 i=0;i<capInCount;i++)if(wcscmp(capIns[i].id.wasapi,id)==0)return (int)i;
  return -1;
 };
 auto findOutput=[&](const wchar_t* id)->int{
  if(!id||!*id)return -1;
  for(ma_uint32 i=0;i<capOutCount;i++)if(wcscmp(capOuts[i].id.wasapi,id)==0)return (int)i;
  return -1;
 };
 auto openDevice=[&](ma_device& dev,ma_device_type type,const ma_device_id* id,uint32_t channels,
  bool excl,HostCaptureContext* ctx)->bool{
  auto cfg=ma_device_config_init(type);
  cfg.capture.pDeviceID=id;cfg.capture.format=ma_format_f32;cfg.capture.channels=channels;
  cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
  if(excl)cfg.capture.shareMode=ma_share_mode_exclusive;
  cfg.dataCallback=hostCaptureCallback;cfg.pUserData=ctx;
  if(openStream90(&capCtx,cfg,&dev,streamWater)!=MA_SUCCESS)return false;
  if(ma_device_start(&dev)!=MA_SUCCESS){ma_device_uninit(&dev);return false;}
  return true;
 };
 auto stopCapture=[&](){
  for(int b=0;b<5;b++)if(outputOpen[b]){ma_device_uninit(&outDev[b]);outputOpen[b]=false;}
  if(checkOpen){ma_device_uninit(&checkDev);checkOpen=false;}
  if(loopOpen){ma_device_uninit(&loopDev);loopOpen=false;}
  if(auxOpen){ma_device_uninit(&auxDev);auxOpen=false;}
  if(primaryOpen){ma_device_uninit(&primaryDev);primaryOpen=false;}
 };
 auto openOutput=[&]()->bool{
  if(!outBridge)return true;
  if(!ensureContext()||!refreshDevices())return false;
  for(int b=0;b<5;b++){
   if(!outBridge->cfg[b].present)continue;
   wchar_t id[512];copy_n(outBridge->cfg[b].id,512,id);id[511]=0;
   int oi=findOutput(id);
   if(oi<0)return false;
   auto cfg=ma_device_config_init(ma_device_type_playback);
   cfg.playback.pDeviceID=&capOuts[oi].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=2;
   cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
   if(outBridge->cfg[b].exclusive){cfg.playback.shareMode=ma_share_mode_exclusive;cfg.wasapi.noAutoConvertSRC=MA_TRUE;}
   cfg.dataCallback=hostOutputCallback;cfg.pUserData=&outputPlayer[b];
   if(openStream90(&capCtx,cfg,&outDev[b],outputPlayer[b].water)!=MA_SUCCESS){
    if(!outBridge->cfg[b].exclusive)return false;
    cfg.playback.shareMode=ma_share_mode_shared;cfg.wasapi.noAutoConvertSRC=MA_FALSE;
    if(openStream90(&capCtx,cfg,&outDev[b],outputPlayer[b].water)!=MA_SUCCESS)return false;
   }
   if(ma_device_start(&outDev[b])!=MA_SUCCESS){ma_device_uninit(&outDev[b]);return false;}
   outputOpen[b]=true;
  }
  return true;
 };
 auto openCheck=[&]()->bool{
  if(checkOpen)return true;
  if(!ensureContext()||!refreshDevices())return false;
  int ci=-1;
  for(ma_uint32 i=0;i<capInCount;i++)if(strstr(capIns[i].name,"CABLE Output")){ci=(int)i;break;}
  if(ci<0)return false;
  if(!openDevice(checkDev,ma_device_type_capture,&capIns[ci].id,1,false,&checkCtx))return false;
  checkOpen=true;return true;
 };
 auto startCapture=[&]()->bool{
  if(primaryOpen||auxOpen||loopOpen)return primaryOpen;
  if(!ensureContext()||!refreshDevices())return false;
  int pi=findInput(primaryId);
  if(pi<0)return false;
  if(!openDevice(primaryDev,ma_device_type_capture,&capIns[pi].id,1,exclusive,&primaryCtx)){
   stopCapture();return false;
  }
  primaryOpen=true;
  if(auxId&&*auxId){
   int ai=findInput(auxId);
   if(ai<0||!openDevice(auxDev,ma_device_type_capture,&capIns[ai].id,2,false,&auxCtx)){
    stopCapture();return false;
   }
   auxOpen=true;
  }
  if(loopKind&&loopId&&*loopId){
   int li=-1;const ma_device_id* id=nullptr;ma_device_type type=ma_device_type_capture;
   if(loopKind==1){
    li=findInput(loopId);if(li>=0)id=&capIns[li].id;
   }else if(loopKind==2){
    li=findOutput(loopId);if(li>=0){id=&capOuts[li].id;type=ma_device_type_loopback;}
   }
   if(li<0||!openDevice(loopDev,type,id,2,false,&loopCtx)){
    stopCapture();return false;
  }
   loopOpen=true;
  }
  if(!openOutput()){stopCapture();return false;}
  return true;
 };
 int rc=0;
 bool haveCache=false;uint64_t cacheId=0;uint32_t cacheRevision=0,cacheTarget=0;Reply cacheReply{};
 for(;;){
  Header h;if(!readAll(pipe,&h,sizeof(h)))break;
  progress.store(GetTickCount64(),memory_order_relaxed);
  if(h.version!=protocolVersion||h.type!=MsgCommand||h.bytes!=sizeof(Command)){rc=7;break;}
  Command c{};c.h=h;
  if(!readAll(pipe,((char*)&c)+sizeof(Header),sizeof(Command)-sizeof(Header))){rc=7;break;}
  Reply r{};r.h.version=protocolVersion;r.h.type=MsgReply;r.h.bytes=sizeof(Reply);
  r.h.session=h.session;r.h.instance=h.instance;r.h.command=h.command;r.revision=c.revision;
  bool applied=false;
  if(h.session!=hello.h.session||h.instance!=hello.h.instance){
   r.reject=RejectSession;r.status=0;
  }else if(haveCache&&h.command==cacheId){
   if(c.revision==cacheRevision&&c.target==cacheTarget)r=cacheReply;
   else{r.status=0;r.reject=RejectCommandConflict;}
  }else if(haveCache&&h.command<cacheId){
   r.status=0;r.reject=RejectStale;
  }else{
   if(c.target==CmdStart){
    if(emergency){r.reject=RejectEmergency;r.status=0;}
    else{r.status=startCapture()?1:0;r.reject=r.status?RejectNone:RejectFormat;r.actual=primaryOpen?1:0;}
   }else if(c.target==CmdStop){
    stopCapture();r.status=1;r.reject=RejectNone;r.actual=0;
   }else if(c.target==CmdEmergencyOn){
    stopCapture();emergency=true;r.status=1;r.reject=RejectNone;r.actual=1;
   }else if(c.target==CmdEmergencyOff){
    emergency=false;r.status=1;r.reject=RejectNone;r.actual=0;
   }else if(c.target==CmdQuery){
    r.status=1;r.reject=RejectNone;r.actual=primaryOpen?1:0;
   }else if(c.target==CmdBeginCheck){
    r.status=openCheck()?1:0;r.reject=r.status?RejectNone:RejectFormat;r.actual=checkOpen?1:0;
   }else{
    r.reject=RejectUnsupported;r.status=0;
   }
   applied=true;
  }
  if(applied){
   haveCache=true;cacheId=h.command;cacheRevision=c.revision;cacheTarget=c.target;cacheReply=r;
   if(outBridge)outBridge->applied.fetch_add(1,std::memory_order_relaxed);
  }
  progress.store(GetTickCount64(),memory_order_relaxed);
  if(!writeAll(pipe,&r,sizeof(r))){rc=8;break;}
 }
 stopCapture();
 heartbeatStop=true;if(heartbeat.joinable())heartbeat.join();
 if(ctxReady)ma_context_uninit(&capCtx);
 cleanupViews();return rc;
}
