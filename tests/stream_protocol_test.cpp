// R51 stage-1 protocol baseline test. The same executable acts as the parent
// using the production inference084::Bridge, and as a protocol test double
// when launched as VoxMorph.exe --stream-084 with the four inherited handles.
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <atomic>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <stdexcept>
#include <string>
#include <vector>
using namespace std;

#include "../src/stream084.hpp"
enum { ControlCount = isolated084::controlSlots };
atomic<float> knobs[ControlCount]{};
atomic<bool> useReference{false};
float identityVector[256]{};
wstring featuresFile;
atomic<int> chunkMs{0};
atomic<float> modelShift{4},gateDb{-54};
atomic<int> blendMs{20};
#include "../src/bridge084.hpp"

using namespace isolated084;

static int childRole(int argc,wchar_t** argv){
 if(argc<6)return 6;
 HANDLE file=(HANDLE)(uintptr_t)wcstoull(argv[2],nullptr,10);
 HANDLE request=(HANDLE)(uintptr_t)wcstoull(argv[3],nullptr,10);
 HANDLE response=(HANDLE)(uintptr_t)wcstoull(argv[4],nullptr,10);
 HANDLE owner=(HANDLE)(uintptr_t)wcstoull(argv[5],nullptr,10);
 View view;view.p=(Frame*)MapViewOfFile(file,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
 if(!view.p)return 6;
 auto& f=*view.p;
 if(f.magic!=version||f.bytes!=sizeof(Frame))return 6;
 wchar_t buffer[64]{};DWORD n=GetEnvironmentVariableW(L"VOX_TEST_STREAM_BEHAVIOR",buffer,64);
 wstring behavior=n?wstring(buffer):wstring(L"ack");
 const int hop=240;
 f.backend=0;f.hop=hop;f.future=0;f.alignment=0;
 auto stopLoop=[&]()->int{
  for(;;){
   if(WaitForSingleObject(owner,50)==WAIT_OBJECT_0)return 0;
   if(f.stop)return 0;
   if(WaitForSingleObject(request,0)==WAIT_OBJECT_0&&f.stop)return 0;
  }
 };
 if(behavior==L"error"){f.error=12;SetEvent(response);return stopLoop();}
 if(behavior==L"badack"){f.ack=1;SetEvent(response);return stopLoop();}
 if(!SetEvent(response))return 7;
 if(behavior==L"stall"){
  for(;;){
   if(WaitForSingleObject(owner,50)==WAIT_OBJECT_0)return 0;
   if(f.stop)return 0;
   WaitForSingleObject(request,0);
  }
 }
 unsigned expected=1;
 for(;;){
  HANDLE events[]={owner,request};
  DWORD r=WaitForMultipleObjects(2,events,FALSE,INFINITE);
  if(r==WAIT_OBJECT_0)return 0;
  if(r!=WAIT_OBJECT_0+1)return 6;
  if(f.stop)return 0;
  if(f.magic!=version||f.bytes!=sizeof(Frame)||f.hop!=hop){f.error=7;SetEvent(response);return stopLoop();}
  if(f.seq!=expected){f.error=7;SetEvent(response);return stopLoop();}
  if(behavior==L"badseq"){f.ack=expected+1;SetEvent(response);return stopLoop();}
  for(int i=0;i<hop;i++)f.out[i]=f.in[i]*0.5f;
  f.alignment=0;f.ack=expected;
  if(!SetEvent(response))return 7;
  expected++;
 }
}

static void behavior(const wchar_t* name){SetEnvironmentVariableW(L"VOX_TEST_STREAM_BEHAVIOR",name);}
static bool failure(const Failure& f,int code){return f.code==code;}
static int parentRole(){
 wchar_t temp[MAX_PATH]{};if(!GetTempPathW(MAX_PATH,temp))return 10;
 wstring dir=wstring(temp)+L"r51-stream-"+to_wstring(GetCurrentProcessId())+L"-"+to_wstring(GetTickCount64());
 if(!CreateDirectoryW(dir.c_str(),nullptr)){wprintf(L"CreateDirectory failed %lu\n",GetLastError());return 10;}
 wchar_t self[MAX_PATH]{};if(!GetModuleFileNameW(nullptr,self,MAX_PATH))return 10;
 wstring exe=dir+L"\\VoxMorph.exe";
 if(!CopyFileW(self,exe.c_str(),FALSE)){wprintf(L"CopyFile failed %lu\n",GetLastError());RemoveDirectoryW(dir.c_str());return 10;}
 wstring runtime=dir+L"\\onnxruntime.dll";
 atomic<bool> cancelled{false};
 int failures=0;
 behavior(L"ack");
 try{
  {Bridge b(cancelled);b.start(runtime,L"test");vector<float> in(b.hop,0.125f),out(b.hop);b.convert(in.data(),out.data());
   if(out.size()!=in.size()||fabsf(out[0]-0.0625f)>1e-7f)throw runtime_error("unexpected output");}
  printf("PASS stream protocol: handshake + one finite block\n");
 }catch(const Failure& f){printf("FAIL ack Failure %d\n",f.code);failures++;}
 catch(...){printf("FAIL ack unexpected exception\n");failures++;}
 behavior(L"error");
 try{
  {Bridge b(cancelled);b.start(runtime,L"test");}
  printf("FAIL error handshake accepted\n");failures++;
 }catch(const Failure& f){if(failure(f,12))printf("PASS stream protocol: handshake error code 12 rejected\n");else{printf("FAIL error handshake code %d\n",f.code);failures++;}}
 catch(...){printf("FAIL error handshake exception\n");failures++;}
 behavior(L"badack");
 try{
  {Bridge b(cancelled);b.start(runtime,L"test");}
  printf("FAIL bad ack accepted\n");failures++;
 }catch(const Failure& f){if(failure(f,7))printf("PASS stream protocol: bad handshake ack rejected\n");else{printf("FAIL bad ack code %d\n",f.code);failures++;}}
 catch(...){printf("FAIL bad ack exception\n");failures++;}
 behavior(L"stall");
 try{
  Bridge b(cancelled);b.start(runtime,L"test");vector<float> in(b.hop,0.125f),out(b.hop);
  b.convert(in.data(),out.data());
  printf("FAIL stall convert accepted\n");failures++;
 }catch(const Failure& f){if(failure(f,8))printf("PASS stream protocol: stalled child rejected with timeout code 8\n");else{printf("FAIL stall code %d\n",f.code);failures++;}}
 catch(...){printf("FAIL stall exception\n");failures++;}
 behavior(L"badseq");
 try{
  {Bridge b(cancelled);b.start(runtime,L"test");vector<float> in(b.hop,0.125f),out(b.hop);b.convert(in.data(),out.data());}
  printf("FAIL bad sequence accepted\n");failures++;
 }catch(const Failure& f){if(failure(f,7))printf("PASS stream protocol: bad ack sequence rejected\n");else{printf("FAIL bad sequence code %d\n",f.code);failures++;}}
 catch(...){printf("FAIL bad sequence exception\n");failures++;}
 SetEnvironmentVariableW(L"VOX_TEST_STREAM_BEHAVIOR",nullptr);
 DeleteFileW(exe.c_str());RemoveDirectoryW(dir.c_str());
 return failures?1:0;
}

int main(){
 int argc=0;LPWSTR* argv=CommandLineToArgvW(GetCommandLineW(),&argc);
 if(!argv)return 2;
 int rc;
 if(argc>=2&&wcscmp(argv[1],L"--stream-084")==0)rc=childRole(argc,argv);
 else rc=parentRole();
 LocalFree(argv);
 return rc;
}
