// R51 host-boundary stage A: named-pipe control/inference test double for
// the future realtime audio host. No real audio devices are opened here.
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>
using namespace std;
#include "../src/host084.hpp"
using namespace host084;

static const uint32_t hostCaps=CapabilityControl|CapabilityCapture|CapabilityRender|
 CapabilityMonitor|CapabilitySend|CapabilityRvc|CapabilityReference|CapabilityEmergency;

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
struct HostState {
 uint64_t session=0,instance=0;
 uint32_t currentRevision=0;
 uint64_t lastCommand=0;
 uint32_t lastRevision=0;
 bool haveLast=false,emergency=false;
 uint32_t startCount=0,routeGeneration=1,nextSeq=1;
 Reply lastReply{};
};
static Reply rejectReply(const Command& c,HostState& s,uint32_t reject){
 Reply r{};r.h.version=protocolVersion;r.h.type=MsgReply;r.h.bytes=sizeof(Reply);
 r.h.session=c.h.session;r.h.instance=c.h.instance;r.h.command=c.h.command;
 r.revision=c.revision;r.status=0;r.reject=reject;r.routeGeneration=s.routeGeneration;
 return r;
}
static void writeBlocks(Ring<16>* ring,HostState& s){
 for(int k=0;k<4;k++){
  Block b{};auto& h=b.header;
  h.version=protocolVersion;h.streamId=7;h.generation=s.routeGeneration;h.seq=s.nextSeq++;
  h.qpc=GetTickCount64();h.rate=48000;h.frames=240;h.channels=1;h.format=1;
  h.sourceFrame=(int64_t)(h.seq-1)*240;
  for(int i=0;i<240;i++)b.samples[i]=0.10f*(float)sin(6.2831853*i/48.0);
  if(!ring->push(b))s.emergency=true;
 }
}
static Reply processCommand(const Command& c,HostState& s,Ring<16>* ring){
 if(s.haveLast&&c.h.command==s.lastCommand){
  if(c.revision==s.lastRevision)return s.lastReply;
  return rejectReply(c,s,RejectCommandConflict);
 }
 if(c.h.command<s.lastCommand)return rejectReply(c,s,RejectStale);
 if(c.revision<s.currentRevision)return rejectReply(c,s,RejectRevision);
 Reply r{};r.h.version=protocolVersion;r.h.type=MsgReply;r.h.bytes=sizeof(Reply);
 r.h.session=c.h.session;r.h.instance=c.h.instance;r.h.command=c.h.command;r.revision=c.revision;
 r.routeGeneration=s.routeGeneration;
 if(c.target==CmdStart){
  if(s.emergency){r.reject=RejectEmergency;r.status=0;return r;}
  s.startCount++;s.routeGeneration++;s.currentRevision=max(s.currentRevision,c.revision);
  r.status=1;r.reject=RejectNone;r.actual=(double)s.startCount;r.effectiveFrame=(int64_t)s.startCount*240;
  writeBlocks(ring,s);r.routeGeneration=s.routeGeneration;
 }else if(c.target==CmdEmergencyOn){
  s.emergency=true;s.routeGeneration++;s.currentRevision=max(s.currentRevision,c.revision);
  r.status=1;r.reject=RejectNone;r.actual=1;r.routeGeneration=s.routeGeneration;
 }else if(c.target==CmdEmergencyOff){
  s.emergency=false;s.routeGeneration++;s.currentRevision=max(s.currentRevision,c.revision);
  r.status=1;r.reject=RejectNone;r.actual=0;r.routeGeneration=s.routeGeneration;
 }else if(c.target==CmdQuery){
  r.status=1;r.reject=RejectNone;r.actual=(double)s.startCount;
 }else{
  r.reject=RejectUnsupported;
 }
 s.lastCommand=c.h.command;s.lastRevision=c.revision;s.lastReply=r;s.haveLast=true;
 return r;
}
static int childRole(const wchar_t* pipeName,uint64_t mapValue){
 HANDLE map=(HANDLE)(uintptr_t)mapValue;
 Ring<16>* ring=(Ring<16>*)MapViewOfFile(map,FILE_MAP_ALL_ACCESS,0,0,sizeof(Ring<16>));
 if(!ring)return 3;
 HANDLE pipe=INVALID_HANDLE_VALUE;
 for(int i=0;i<200;i++){
  pipe=CreateFileW(pipeName,GENERIC_READ|GENERIC_WRITE,0,nullptr,OPEN_EXISTING,0,nullptr);
  if(pipe!=INVALID_HANDLE_VALUE)break;
  Sleep(10);
 }
 if(pipe==INVALID_HANDLE_VALUE)return 4;
 Hello hello{};
 if(!readAll(pipe,&hello,sizeof(Hello))){CloseHandle(pipe);return 5;}
 if(!validHello(hello)){CloseHandle(pipe);return 6;}
 Hello ack=hello;
 ack.h.type=MsgHelloAck;ack.h.bytes=sizeof(Hello);ack.capabilities=hostCaps;
 ack.engineVersion=0x00000804;ack.rate=48000;ack.inChannels=1;ack.outChannels=2;ack.format=1;
 ack.endpoints=CapabilityCapture|CapabilitySend|CapabilityMonitor;
 if(!writeAll(pipe,&ack,sizeof(ack))){CloseHandle(pipe);return 7;}
 HostState state;state.session=hello.h.session;state.instance=hello.h.instance;
 for(;;){
  Header h;if(!readAll(pipe,&h,sizeof(h)))break;
  if(h.version!=protocolVersion||h.type!=MsgCommand||h.bytes!=sizeof(Command))break;
  Command c{};c.h=h;
  if(!readAll(pipe,((char*)&c)+sizeof(Header),sizeof(Command)-sizeof(Header)))break;
  Reply r;
  if(h.session!=state.session||h.instance!=state.instance)r=rejectReply(c,state,RejectSession);
  else r=processCommand(c,state,ring);
  if(!writeAll(pipe,&r,sizeof(r)))break;
 }
 CloseHandle(pipe);return 0;
}

static bool sendCommand(HANDLE pipe,HostState& state,uint32_t id,uint32_t revision,uint32_t target,double value,uint8_t sessionXor=0){
 Command c{};c.h.version=protocolVersion;c.h.type=MsgCommand;c.h.bytes=sizeof(Command);
 c.h.session=state.session^sessionXor;c.h.instance=state.instance;c.h.command=id;
 c.revision=revision;c.target=target;c.value=value;c.applyAtFrame=id*240;
 if(!writeAll(pipe,&c,sizeof(c)))return false;
 Reply r{};if(!readAll(pipe,&r,sizeof(r)))return false;
 if(r.h.version!=protocolVersion||r.h.type!=MsgReply||r.h.bytes!=sizeof(Reply)||r.h.command!=id)return false;
 if(sessionXor==0&&r.reject==RejectNone){
  state.lastCommand=id;state.lastRevision=revision;
 }
 state.lastReply=r;state.haveLast=true;
 return true;
}

static int parentRole(){
 wchar_t temp[MAX_PATH]{};if(!GetTempPathW(MAX_PATH,temp))return 10;
 wstring dir=wstring(temp)+L"host084-"+to_wstring(GetCurrentProcessId())+L"-"+to_wstring(GetTickCount64());
 if(!CreateDirectoryW(dir.c_str(),nullptr)){wprintf(L"CreateDirectory failed %lu\n",GetLastError());return 10;}
 wchar_t self[MAX_PATH]{};if(!GetModuleFileNameW(nullptr,self,MAX_PATH))return 10;
 wstring exe=dir+L"\\VoxMorph.exe";
 if(!CopyFileW(self,exe.c_str(),FALSE)){wprintf(L"CopyFile failed %lu\n",GetLastError());RemoveDirectoryW(dir.c_str());return 10;}
 wstring pipeName=L"\\\\.\\pipe\\host084-"+to_wstring(GetCurrentProcessId())+L"-"+to_wstring(GetTickCount64());
 HANDLE pipe=CreateNamedPipeW(pipeName.c_str(),PIPE_ACCESS_DUPLEX,PIPE_TYPE_BYTE|PIPE_READMODE_BYTE|PIPE_WAIT,1,1<<20,1<<20,0,nullptr);
 if(pipe==INVALID_HANDLE_VALUE){wprintf(L"CreateNamedPipe failed %lu\n",GetLastError());return 11;}
 SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
 HANDLE map=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,0,sizeof(Ring<16>),nullptr);
 if(!map){wprintf(L"CreateFileMapping failed %lu\n",GetLastError());return 11;}
 Ring<16>* ring=(Ring<16>*)MapViewOfFile(map,FILE_MAP_ALL_ACCESS,0,0,sizeof(Ring<16>));
 if(!ring){wprintf(L"MapViewOfFile failed %lu\n",GetLastError());return 11;}
 ZeroMemory(ring,sizeof(Ring<16>));
 wstring cmd=L"\""+exe+L"\" --host-double \""+pipeName+L"\" "+to_wstring((uintptr_t)map);
 STARTUPINFOW si{};si.cb=sizeof(si);PROCESS_INFORMATION pi{};
 if(!CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,TRUE,0,nullptr,dir.c_str(),&si,&pi)){
  wprintf(L"CreateProcess failed %lu\n",GetLastError());return 11;
 }
 BOOL connected=ConnectNamedPipe(pipe,nullptr);
 if(!connected&&GetLastError()!=ERROR_PIPE_CONNECTED){wprintf(L"ConnectNamedPipe failed %lu\n",GetLastError());return 12;}
 Hello hello{};
 hello.h.version=protocolVersion;hello.h.type=MsgHello;hello.h.bytes=sizeof(Hello);
 hello.h.session=0x1122334455667788ull;hello.h.instance=0x99AABBCCDDEEFF00ull;
 hello.capabilities=hostCaps&~CapabilityRvc&~CapabilityReference;
 hello.engineVersion=0x00000804;hello.rate=48000;hello.inChannels=1;hello.outChannels=2;
 hello.format=1;hello.endpoints=CapabilityCapture|CapabilitySend|CapabilityMonitor;hello.timebase=GetTickCount64();
 bool ok=validHello(hello);
 Hello bad=hello;bad.format=2;if(validHello(bad))ok=false;
 Block block{};auto& bh=block.header;bh.version=protocolVersion;bh.streamId=1;bh.generation=1;bh.seq=1;bh.rate=48000;bh.frames=240;bh.channels=1;bh.format=1;
 for(int i=0;i<240;i++)block.samples[i]=0.1f;
 if(!validBlock(block))ok=false;
 block.samples[0]=NAN;if(validBlock(block))ok=false;
 SequenceWindow sw;
 if(sw.accept(1)!=SequenceWindow::Accept||sw.accept(1)!=SequenceWindow::Duplicate||sw.accept(3)!=SequenceWindow::Gap||sw.accept(2)!=SequenceWindow::Accept)ok=false;
 if(!ok){printf("FAIL host protocol pure validation\n");return 1;}
 ok=writeAll(pipe,&hello,sizeof(hello));Hello ack{};if(ok)ok=readAll(pipe,&ack,sizeof(ack));
 if(!ok||ack.h.type!=MsgHelloAck||ack.h.bytes!=sizeof(Hello)||ack.h.session!=hello.h.session||ack.h.instance!=hello.h.instance
  ||(ack.capabilities&hostCaps)!=hostCaps||ack.rate!=48000||ack.inChannels!=1||ack.outChannels!=2||ack.format!=1)
  {printf("FAIL host protocol hello/ack\n");return 1;}
 printf("PASS host protocol: hello, format and block validators\n");
 HostState state;state.session=hello.h.session;state.instance=hello.h.instance;
 ok=sendCommand(pipe,state,1,1,CmdStart,1);if(!ok)return 1;
 Reply r=state.lastReply;
 if(r.status!=1||r.reject!=RejectNone||r.actual!=1)return 1;
 for(uint32_t i=1;i<=4;i++){Block b;if(!ring->pop(b)||!validBlock(b)||b.header.seq!=i){printf("FAIL host protocol start block %u\n",i);return 1;}}
 printf("PASS host protocol: start applied and four ring blocks valid\n");
 ok=sendCommand(pipe,state,1,1,CmdStart,1);if(!ok||state.lastReply.status!=1||state.lastReply.actual!=1)return 1;
 Block extra;if(ring->pop(extra)){printf("FAIL host protocol duplicate wrote audio\n");return 1;}
 printf("PASS host protocol: duplicate command id returned cached result\n");
 ok=sendCommand(pipe,state,2,1,CmdQuery,0);if(!ok||state.lastReply.actual!=1)return 1;
 ok=sendCommand(pipe,state,3,1,CmdEmergencyOn,0);if(!ok||state.lastReply.status!=1)return 1;
 ok=sendCommand(pipe,state,4,1,CmdStart,1);if(!ok||state.lastReply.reject!=RejectEmergency)return 1;
 printf("PASS host protocol: emergency blocked pending start\n");
 ok=sendCommand(pipe,state,5,1,CmdEmergencyOff,0);if(!ok||state.lastReply.status!=1)return 1;
 ok=sendCommand(pipe,state,6,0,CmdStart,1);if(!ok||state.lastReply.reject!=RejectRevision)return 1;
 printf("PASS host protocol: stale revision rejected\n");
 ok=sendCommand(pipe,state,7,2,CmdStart,1);if(!ok||state.lastReply.status!=1||state.lastReply.actual!=2)return 1;
 for(uint32_t i=5;i<=8;i++){Block b;if(!ring->pop(b)||!validBlock(b)||b.header.seq!=i)return 1;}
 printf("PASS host protocol: post-emergency new start applied\n");
 ok=sendCommand(pipe,state,8,2,CmdQuery,0,1);if(!ok||state.lastReply.reject!=RejectSession)return 1;
 printf("PASS host protocol: identity mismatch rejected\n");
 CloseHandle(pipe);
 WaitForSingleObject(pi.hProcess,3000);
 TerminateProcess(pi.hProcess,0);
 CloseHandle(pi.hThread);CloseHandle(pi.hProcess);
 UnmapViewOfFile(ring);CloseHandle(map);
 DeleteFileW(exe.c_str());RemoveDirectoryW(dir.c_str());
 return 0;
}
int main(){
 int argc=0;LPWSTR* argv=CommandLineToArgvW(GetCommandLineW(),&argc);
 if(!argv)return 2;int rc;
 if(argc>=4&&wcscmp(argv[1],L"--host-double")==0)rc=childRole(argv[2],wcstoull(argv[3],nullptr,10));
 else rc=parentRole();
 LocalFree(argv);return rc;
}
