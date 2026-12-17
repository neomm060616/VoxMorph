#pragma once
#ifdef __MINGW32__
#define _stdcall __stdcall
#undef _Check_return_
#undef _In_reads_
#undef _Inout_updates_
#undef _Out_writes_
#undef _Inout_updates_all_
#undef _Out_writes_bytes_all_
#undef _Out_writes_all_
#undef _Success_
#undef _Outptr_result_buffer_maybenull_
#endif
#include "rvc.hpp"
#include "reference.hpp"
#include "inference084.hpp"
static_assert(ControlCount==isolated084::controlSlots,"stream084 control layout");

void silenceSend();
inline bool modelFilePresent084(const wstring& path){
 if(path.empty())return false;
 DWORD attr=GetFileAttributesW(path.c_str());
 return attr!=INVALID_FILE_ATTRIBUTES&&(attr&FILE_ATTRIBUTE_DIRECTORY)==0;
}
inline bool modelFilesPresent084(const wstring& dir){
 if(dir.empty())return false;
 if(useReference)
  return modelFilePresent084(dir+L"\\speaker.onnx")&&modelFilePresent084(dir+L"\\dit_40ms.onnx")&&
   modelFilePresent084(dir+L"\\content_80ms.onnx")&&modelFilePresent084(dir+L"\\vocoder.onnx");
 if(!modelFilePresent084(dir+L"\\content.onnx")||!modelFilePresent084(dir+L"\\voice.onnx"))return false;
 return featuresFile.empty()||modelFilePresent084(featuresFile);
}
struct AiWorker {
 Queue<Packet,128> input,output;
 atomic<bool> quit{false};
 atomic<int> state{1},runs{0};atomic<DWORD> processId{0};
 bool gpu=false;
 int hop=6720,preload=400;
 atomic<float> lastMs{0};
 thread worker;
 Packet current{};
 int position=0;
 i64 consumed=0,discardUntil=0;
 int stalled=0;
 bool playing=false;
 explicit AiWorker(wstring runtime,wstring dir){
  worker=thread([this,runtime,dir]{
   try{
    isolated084::Bridge model(quit);model.start(runtime,dir);
    auto stream=[&](auto& model){
    SetThreadPriority(GetCurrentThread(),THREAD_PRIORITY_ABOVE_NORMAL);
    processId=GetProcessId(model.process.h);
    gpu=model.gpu;hop=model.hop;preload=(useReference?220:gpu?hop/48+70:400)+int(knobs[Reserve]);
    vector<float> in(hop),out(hop);
    state=2;
    int used=0;i64 startAt=0;
    ULONGLONG nextModelCheck=0;
    while(!quit&&!fault){
     auto now=GetTickCount64();
     if(now>=nextModelCheck){
      nextModelCheck=now+1000;
      if(!modelFilesPresent084(dir))throw isolated084::Failure{14};
     }
     Packet a;if(!input.get(a)){if(WaitForSingleObject(model.process.h,1)==WAIT_OBJECT_0)throw isolated084::Failure{7};continue;}
     for(int j=0;j<a.n;j++){
      if(!used)startAt=a.pts+j;
      in[used++]=a.data[j];
      if(used!=hop)continue;
      used=0;
      auto t=chrono::steady_clock::now();
      model.convert(in.data(),out.data());
      lastMs=chrono::duration<float,milli>(chrono::steady_clock::now()-t).count();
      runs++;
      if(quit)return;
      for(int k=0;k<hop;k+=240){
       Packet b;b.n=240;b.pts=startAt+k-model.future+model.alignment;
       copy_n(out.data()+k,240,b.data);
       if(!output.put(b)){fault=8;return;}
      }
     }
    }
    };
    stream(model);
   }catch(const isolated084::Cancelled&){return;}
   catch(const isolated084::Failure& failure){if(!quit)fault=failure.code;}
   catch(...){if(!quit)fault=state==1?6:7;}
  });
 }
 ~AiWorker(){quit=true;if(worker.joinable())worker.join();}
 bool process(Block b){
  fill_n(b.out,b.n,0.f);
  if(state==1)return true;
  Packet a;a.pts=b.pts;a.n=b.n;
  if(sourceMuted()||!preGain||micStripOff){fill_n(a.data,b.n,0.f);discardUntil=b.pts+b.n;}
  else copy_n(b.in,b.n,a.data);
  if(!input.put(a)){fault=8;return false;}
  consumed+=b.n;
  // Keep silence on a brief scheduler stall. Limit cumulative extra delay
  // to one hop and fail closed if inference keeps falling behind.
  if(!playing){
   if(consumed<preload*48||output.size()<unsigned(hop/240))return true;
   playing=true;state=3;
  }
  bool waiting=state!=3;
  for(int i=0;i<b.n;i++){
   if(position>=current.n){
    if(!output.get(current)){
     gap=b.pts+i;stalled+=b.n-i;
     if(state.exchange(2)==3)silenceSend();
     discardUntil=max(discardUntil,b.pts+b.n);
     fill_n(b.out,b.n,0.f);
     if(stalled>hop){fault=8;return false;}
     return true;
    }
    position=0;
   }
   if(current.pts+position>=discardUntil){
    b.out[i]=current.data[position];
    if(waiting){state=3;waiting=false;}
   }
   position++;
  }
  return true;
 }
};
AiWorker* ai=nullptr;
API unsigned inferencePid084(){return ai?ai->processId.load():0;}
API int inferenceHop084(){return ai&&ai->state>=2?ai->hop:0;}
API int gpuActive(){return ai&&ai->state>=2&&ai->gpu;}
API int aiStatus(float* ms,int* count){
 if(!ai)return 0;
 *ms=ai->lastMs;*count=ai->runs;return ai->state;
}



