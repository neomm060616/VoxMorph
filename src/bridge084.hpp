#pragma once
// Parent side of the R51 stage-1 inference stream boundary.
// The child is a separate process; this header owns handle creation, job
// ownership, handshake timeout, single-outstanding request/ack and cleanup.
#include <windows.h>
#include <atomic>
#include <algorithm>
#include <string>
#include <vector>
#include <cstdint>
#include "stream084.hpp"
namespace isolated084 {
struct Handle {
 HANDLE h=nullptr;
 ~Handle(){if(h)CloseHandle(h);}
 Handle()=default;
 Handle(const Handle&)=delete;
};
struct View {
 Frame* p=nullptr;
 ~View(){if(p)UnmapViewOfFile(p);}
};
struct Attrs {
 LPPROC_THREAD_ATTRIBUTE_LIST list=nullptr;
 ~Attrs(){if(list)DeleteProcThreadAttributeList(list);}
};
struct Cancelled{};
struct Failure{int code;};
inline void spawn084(const wstring& root,const wstring& exe,wstring cmd,Handle& file,Handle& request,Handle& response,Handle& owner,Handle& job,Handle& process){
  HANDLE handles[]={file.h,request.h,response.h,owner.h};
  for(auto h:handles)cmd+=L" "+to_wstring(reinterpret_cast<uintptr_t>(h));
  SIZE_T bytes=0;InitializeProcThreadAttributeList(nullptr,1,0,&bytes);
  vector<unsigned char> mem(bytes);Attrs attrs;
  auto list=reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(mem.data());
  if(!InitializeProcThreadAttributeList(list,1,0,&bytes))throw Failure{6};
  attrs.list=list;
  if(!UpdateProcThreadAttribute(list,0,PROC_THREAD_ATTRIBUTE_HANDLE_LIST,handles,sizeof(handles),nullptr,nullptr))throw Failure{6};
  STARTUPINFOEXW si{};si.StartupInfo.cb=sizeof(si);si.lpAttributeList=list;
  PROCESS_INFORMATION pi{};
  job.h=CreateJobObjectW(nullptr,nullptr);
  JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
  limits.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
  if(!job.h||!SetInformationJobObject(job.h,JobObjectExtendedLimitInformation,&limits,sizeof(limits)))throw Failure{6};
  if(!CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,TRUE,EXTENDED_STARTUPINFO_PRESENT|CREATE_NO_WINDOW|CREATE_SUSPENDED,nullptr,root.c_str(),&si.StartupInfo,&pi))throw Failure{6};
  process.h=pi.hProcess;Handle starter;starter.h=pi.hThread;
  for(auto h:handles)SetHandleInformation(h,HANDLE_FLAG_INHERIT,0);
  if(!AssignProcessToJobObject(job.h,process.h)||ResumeThread(starter.h)==DWORD(-1))throw Failure{6};
}
struct Bridge {
 Handle file,request,response,owner,process,job;
 View view;
 bool gpu=false;int hop=0,future=0,alignment=0;
 atomic<bool>& cancelled;
 unsigned seq=0;
 explicit Bridge(atomic<bool>& q):cancelled(q){}
 Bridge(const Bridge&)=delete;
 ~Bridge(){
  if(!process.h)return;
  if(view.p&&request.h){view.p->stop=1;SetEvent(request.h);}
  if(WaitForSingleObject(process.h,250)!=WAIT_OBJECT_0)TerminateProcess(process.h,7);
 }
 void wait(DWORD timeout){
  HANDLE events[]={process.h,response.h};
  auto started=GetTickCount64();
  for(;;){
   if(cancelled)throw Cancelled{};
   auto r=WaitForMultipleObjects(2,events,FALSE,20);
   if(r==WAIT_OBJECT_0+1){
    if(view.p->error)throw Failure{view.p->error};
    if(view.p->ack!=seq||view.p->magic!=version||view.p->bytes!=sizeof(Frame))throw Failure{7};
    return;
   }
   if(r!=WAIT_TIMEOUT)throw Failure{view.p->error?view.p->error:(seq?7:6)};
   if(GetTickCount64()-started>=timeout)throw Failure{seq?8:6};
  }
 }
 void controls(){
  auto& f=*view.p;
  for(int j=0;j<ControlCount;j++)f.controls[j]=knobs[j];
  f.shift=modelShift;f.blend=blendMs;f.gate=gateDb;
 }
 void start(const wstring& runtime,const wstring& dir){
  if(dir.size()>=32768||featuresFile.size()>=32768||dir.empty())throw Failure{6};
  SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
  file.h=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Frame),nullptr);
  request.h=CreateEventW(&sa,FALSE,FALSE,nullptr);response.h=CreateEventW(&sa,FALSE,FALSE,nullptr);
  owner.h=OpenProcess(SYNCHRONIZE,TRUE,GetCurrentProcessId());
  if(!file.h||!request.h||!response.h||!owner.h)throw Failure{6};
  view.p=(Frame*)MapViewOfFile(file.h,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
  if(!view.p)throw Failure{6};
  auto& f=*view.p;f.magic=version;f.bytes=sizeof(Frame);f.ref=useReference;f.chunk=chunkMs;
  if(f.ref)copy_n(identityVector,256,f.identity);
  copy(dir.begin(),dir.end(),f.dir);copy(featuresFile.begin(),featuresFile.end(),f.index);controls();
  auto slash=runtime.find_last_of(L"\\/");
  if(slash==wstring::npos)throw Failure{6};
  auto root=runtime.substr(0,slash),exe=root+L"\\VoxMorph.exe";
  wstring cmd=L"\""+exe+L"\" --stream-084";
  spawn084(root,exe,cmd,file,request,response,owner,job,process);
  wait(60000);
  hop=f.hop;future=f.future;gpu=f.backend!=0;
  if(hop<240||hop>6720||hop%240||future<0||future>16000)throw Failure{6};
 }
 void convert(float* in,float* out){
  auto& f=*view.p;controls();copy_n(in,hop,f.in);
  f.seq=++seq;
  if(!SetEvent(request.h))throw Failure{7};
  wait(max(500,hop/48*4));
  if(f.hop!=hop||!all_of(f.out,f.out+hop,[](float v){return isfinite(v);}))throw Failure{7};
  alignment=f.alignment;copy_n(f.out,hop,out);
 }
};
}
