#pragma once
// Standalone push-to-preview. The UI cannot start the graph while holding.
struct Take {
 ma_device device{};
 float samples[48000*15]{};
 atomic<int> used{0};
 bool open=false,hostTake=false;
 static void capture(ma_device*,void*,const void* in,ma_uint32 n);
} takeClip;
void Take::capture(ma_device*,void*,const void* in,ma_uint32 n){
 int at=takeClip.used.load(),count=min<int>(n,48000*15-at);
 if(in&&count>0){copy_n((const float*)in,count,takeClip.samples+at);takeClip.used=at+count;}
}
// In live mode tap the processed stream, never a second capture device.
atomic<bool> tapping{false};
atomic<int> tapWriters{0};
void tapWet(const float* x,int n){
 tapWriters++;
 if(tapping)Take::capture(nullptr,nullptr,x,n);
 tapWriters--;
}
API int wetBegin(){
 if(!active||takeClip.open||tapping||!locked||monitor||fault||mute)return 0;
 takeClip.used=0;tapping=true;return 1;
}
API int wetEnd(float* dest,int size){
 tapping=false;
 while(tapWriters.load())Sleep(1);
 int n=max(0,min(size,takeClip.used.load()));
 if(dest&&n)copy_n(takeClip.samples,n,dest);
 SecureZeroMemory(takeClip.samples,sizeof(takeClip.samples));takeClip.used=0;return n;
}
#include <mmdeviceapi.h>
#include <audiopolicy.h>
#include <objbase.h>
// Query the selected capture endpoint only. A session does not imply delivery.
template<class T> struct SessionPtr{
 T* p=nullptr;
 ~SessionPtr(){if(p)p->Release();}
};
inline int readerMerge084(int current,DWORD pid){
 if(current<0||pid==GetCurrentProcessId())return current;
 if(!pid)return -1;
 return current&&current!=int(pid)?-2:int(pid);
}
struct ComScope084 {
 HRESULT hr;
 ComScope084():hr(CoInitializeEx(nullptr,COINIT_MULTITHREADED)){}
 ~ComScope084(){if(hr==S_OK||hr==S_FALSE)CoUninitialize();}
 bool usable()const{return SUCCEEDED(hr)||hr==RPC_E_CHANGED_MODE;}
};
API int readerPid(const wchar_t* endpointId){
 if(!endpointId||!*endpointId)return -1;
 ComScope084 com;if(!com.usable())return -1;
 SessionPtr<IMMDeviceEnumerator> list;SessionPtr<IMMDevice> dev;
 SessionPtr<IAudioSessionManager2> mgr;SessionPtr<IAudioSessionEnumerator> sessions;
 int count=0;
 if(FAILED(CoCreateInstance(__uuidof(MMDeviceEnumerator),nullptr,CLSCTX_ALL,IID_PPV_ARGS(&list.p)))||
 FAILED(list.p->GetDevice(endpointId,&dev.p))||
 FAILED(dev.p->Activate(__uuidof(IAudioSessionManager2),CLSCTX_ALL,nullptr,(void**)&mgr.p))||
 FAILED(mgr.p->GetSessionEnumerator(&sessions.p))||FAILED(sessions.p->GetCount(&count)))return -1;
 int reader=0;
 for(int i=0;i<count;i++){
  SessionPtr<IAudioSessionControl> base;SessionPtr<IAudioSessionControl2> ctl;
  AudioSessionState state;DWORD pid=0;
  if(FAILED(sessions.p->GetSession(i,&base.p))||FAILED(base.p->GetState(&state)))return -1;
  if(state!=AudioSessionStateActive)continue;
  if(FAILED(base.p->QueryInterface(IID_PPV_ARGS(&ctl.p)))||ctl.p->GetProcessId(&pid)!=S_OK)return -1;
  reader=readerMerge084(reader,pid);
 }
 return reader;
}
