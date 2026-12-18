#pragma once
#include <string>
struct PreviewClipHeader {
 uint32_t magic=0x50525631u,version=1,frames=0,channels=1,rate=48000,reserved=0;
};
struct PreviewPlayHostState {
 HANDLE mapping=nullptr,job=nullptr,process=nullptr;
 void* view=nullptr;
};
static PreviewPlayHostState previewPlayHost;
API void stopPreview(){
 if(previewPlayHost.process){
  if(WaitForSingleObject(previewPlayHost.process,0)!=WAIT_OBJECT_0){
   TerminateProcess(previewPlayHost.process,0);
   WaitForSingleObject(previewPlayHost.process,500);
  }
  CloseHandle(previewPlayHost.process);previewPlayHost.process=nullptr;
 }
 if(previewPlayHost.job){CloseHandle(previewPlayHost.job);previewPlayHost.job=nullptr;}
 if(previewPlayHost.view){UnmapViewOfFile(previewPlayHost.view);previewPlayHost.view=nullptr;}
 if(previewPlayHost.mapping){CloseHandle(previewPlayHost.mapping);previewPlayHost.mapping=nullptr;}
}
API int playPreview(int index,const float* samples,int n,float gain){
 stopPreview();
 constexpr int kMaxPreviewFrames=48000*120;
 if(unsigned(index)>=no||n<1||n>kMaxPreviewFrames||!samples||!isfinite(gain)||index==publishIndex||virtualDevice(outs[index].name))return 0;
 wchar_t self[1024]{};if(!GetModuleFileNameW(nullptr,self,1024))return 0;
 std::wstring exe(self);auto slash=exe.find_last_of(L"\\/");
 if(slash==std::wstring::npos)return 0;
 exe=exe.substr(0,slash+1)+L"VoxMorph.exe";
 uint64_t bytes=sizeof(PreviewClipHeader)+uint64_t(n)*sizeof(float);
 SECURITY_ATTRIBUTES sa{sizeof(sa),nullptr,TRUE};
 previewPlayHost.mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,&sa,PAGE_READWRITE,
  DWORD(bytes>>32),DWORD(bytes&0xFFFFFFFFull),nullptr);
 if(!previewPlayHost.mapping){stopPreview();return 0;}
 previewPlayHost.view=MapViewOfFile(previewPlayHost.mapping,FILE_MAP_ALL_ACCESS,0,0,(SIZE_T)bytes);
 if(!previewPlayHost.view){stopPreview();return 0;}
 auto* header=(PreviewClipHeader*)previewPlayHost.view;header->frames=(uint32_t)n;
 float* dst=(float*)(header+1);
 for(int i=0;i<n;i++)dst[i]=clamp(samples[i]*gain,-1.f,1.f);
 previewPlayHost.job=CreateJobObjectW(nullptr,nullptr);
 JOBOBJECT_EXTENDED_LIMIT_INFORMATION limits{};
 limits.BasicLimitInformation.LimitFlags=JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
 if(!previewPlayHost.job||!SetInformationJobObject(previewPlayHost.job,JobObjectExtendedLimitInformation,&limits,sizeof(limits))){stopPreview();return 0;}
 std::wstring cmd=L"\""+exe+L"\" --preview-play \""+std::wstring(outs[index].id.wasapi)
  +L"\" "+to_wstring((uintptr_t)previewPlayHost.mapping);
 SIZE_T attrBytes=0;InitializeProcThreadAttributeList(nullptr,1,0,&attrBytes);
 std::vector<unsigned char> attrMem(attrBytes);
 auto attrList=reinterpret_cast<LPPROC_THREAD_ATTRIBUTE_LIST>(attrMem.data());
 if(!InitializeProcThreadAttributeList(attrList,1,0,&attrBytes)){stopPreview();return 0;}
 struct AttrCleanup{LPPROC_THREAD_ATTRIBUTE_LIST list;~AttrCleanup(){if(list)DeleteProcThreadAttributeList(list);}} attrCleanup{attrList};
 HANDLE inheritHandles[]{previewPlayHost.mapping};
 if(!UpdateProcThreadAttribute(attrList,0,PROC_THREAD_ATTRIBUTE_HANDLE_LIST,inheritHandles,sizeof(inheritHandles),nullptr,nullptr)){stopPreview();return 0;}
 STARTUPINFOEXW si{};si.StartupInfo.cb=sizeof(si);si.lpAttributeList=attrList;PROCESS_INFORMATION pi{};
 if(!CreateProcessW(exe.c_str(),cmd.data(),nullptr,nullptr,TRUE,EXTENDED_STARTUPINFO_PRESENT|CREATE_NO_WINDOW|CREATE_SUSPENDED,nullptr,nullptr,&si.StartupInfo,&pi)){
  stopPreview();return 0;
 }
 SetHandleInformation(previewPlayHost.mapping,HANDLE_FLAG_INHERIT,0);
 previewPlayHost.process=pi.hProcess;
 if(!AssignProcessToJobObject(previewPlayHost.job,previewPlayHost.process)||ResumeThread(pi.hThread)==DWORD(-1)){
  TerminateProcess(previewPlayHost.process,0);CloseHandle(pi.hThread);stopPreview();return 0;
 }
 CloseHandle(pi.hThread);return 1;
}
struct PreviewPlayCtx {
 const float* data=nullptr;uint32_t frames=0;
 std::atomic<uint32_t> pos{0};
};
static void previewPlayCallback(ma_device* d,void* out,const void*,ma_uint32 n){
 auto* c=(PreviewPlayCtx*)d->pUserData;float* dst=(float*)out;
 for(ma_uint32 i=0;i<n;i++){
  uint32_t p=c->pos.load(std::memory_order_relaxed);
  if(p<c->frames){dst[i]=c->data[p];c->pos.store(p+1,std::memory_order_relaxed);}else dst[i]=0;
 }
}
API int previewPlay084(const wchar_t* outputId,HANDLE map){
 if(!outputId||!map)return 0;
 void* view=MapViewOfFile(map,FILE_MAP_ALL_ACCESS,0,0,0);
 if(!view){CloseHandle(map);return 0;}
 struct Cleanup{void* view;HANDLE map;~Cleanup(){if(view)UnmapViewOfFile(view);if(map)CloseHandle(map);}} cleanup{view,map};
 MEMORY_BASIC_INFORMATION mbi{};
 if(!VirtualQuery(view,&mbi,sizeof(mbi))||mbi.RegionSize<sizeof(PreviewClipHeader))return 2;
 auto* header=(PreviewClipHeader*)view;
 if(header->magic!=0x50525631u||header->version!=1||header->frames<1||header->frames>48000u*120||
    header->channels!=1||header->rate!=48000)return 2;
 uint64_t need=sizeof(PreviewClipHeader)+uint64_t(header->frames)*sizeof(float);
 if(need>mbi.RegionSize)return 2;
 ma_context context{};ma_backend backend=ma_backend_wasapi;
 if(ma_context_init(&backend,1,nullptr,&context)!=MA_SUCCESS)return 3;
 struct ContextCleanup{ma_context* c;~ContextCleanup(){if(c)ma_context_uninit(c);}} contextCleanup{&context};
 ma_device_info* outsInfo=nullptr;ma_uint32 outCount=0;
 if(ma_context_get_devices(&context,&outsInfo,&outCount,nullptr,nullptr)!=MA_SUCCESS||!outsInfo)return 4;
 int found=-1;for(ma_uint32 i=0;i<outCount;i++)if(wcscmp(outsInfo[i].id.wasapi,outputId)==0){found=(int)i;break;}
 if(found<0)return 4;
 PreviewPlayCtx ctx;ctx.data=(const float*)(header+1);ctx.frames=header->frames;
 auto cfg=ma_device_config_init(ma_device_type_playback);
 cfg.playback.pDeviceID=&outsInfo[found].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=1;
 cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 cfg.dataCallback=previewPlayCallback;cfg.pUserData=&ctx;
 ma_device dev{};
 if(ma_device_init(&context,&cfg,&dev)!=MA_SUCCESS)return 5;
 if(ma_device_start(&dev)!=MA_SUCCESS){ma_device_uninit(&dev);return 6;}
 while(ctx.pos.load(std::memory_order_relaxed)<ctx.frames)Sleep(10);
 ma_uint32 rate=dev.sampleRate?dev.sampleRate:48000;
 ma_uint32 bufferFrames=0;
 #ifdef MA_SUPPORT_WASAPI
 bufferFrames=dev.wasapi.actualBufferSizeInFramesPlayback;
 #endif
 if(!bufferFrames)bufferFrames=dev.playback.internalPeriodSizeInFrames*(dev.playback.internalPeriods?dev.playback.internalPeriods:1);
 ma_uint32 waitMs=ma_uint32((uint64_t(bufferFrames+240)*1000+rate-1)/rate);
 if(waitMs<60)waitMs=60;
 if(waitMs>2000)waitMs=2000;
 Sleep(waitMs);
 ma_device_uninit(&dev);
 return 0;
}
