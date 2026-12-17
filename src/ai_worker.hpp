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

struct AiWorker {
 Queue<Packet,128> input,output;
 atomic<bool> quit{false};
 atomic<int> state{1},runs{0};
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
    vc::loadRuntime(runtime);
    auto stream=[&](auto& model){
    gpu=model.gpu;hop=model.hop;preload=(useReference?155:gpu?hop/48+70:400)+int(knobs[Reserve]);
    vector<float> in(hop),out(hop);
    for(int k=0;k<(gpu?4:1)&&!quit;k++)model.convert(in.data(),out.data());
    if constexpr(is_same_v<decay_t<decltype(model)>,vc::Model>)fill_n(model.tail,800,0.f);
    state=2;
    int used=0;i64 startAt=0;
    while(!quit&&!fault){
     Packet a;if(!input.get(a)){Sleep(1);continue;}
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
    if(useReference){
     auto model=make_unique<refvc::Stream>(dir,identityVector,opt(Threads,1),opt(Flow,2));
     stream(*model);
    }else{vc::Model model(dir);stream(model);}
   }catch(const Ort::Exception& e){
    fault=e.GetOrtErrorCode()==ORT_EP_FAIL?12:state==1?6:7;
   }catch(const std::exception& e){
    const char* why=e.what();
    if(strstr(why,"index "))fault=13;
    else if(strstr(why,"NVIDIA")||strstr(why,"DML")||strstr(why,"onnxruntime.dll")||strstr(why,"ORT 1."))fault=12;
    else fault=state==1?6:7;
   }catch(...){fault=state==1?6:7;}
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
  for(int i=0;i<b.n;i++){
   if(position>=current.n){
    if(!output.get(current)){
     gap=b.pts+i;stalled+=b.n-i;
     if(stalled>hop){fault=8;return false;}
     state=2;return true;
    }
    state=3;
    position=0;
   }
   if(current.pts+position>=discardUntil)b.out[i]=current.data[position];
   position++;
  }
  return true;
 }
};
AiWorker* ai=nullptr;
API int gpuActive(){return ai&&ai->state>=2&&ai->gpu;}
API int aiStatus(float* ms,int* count){
 if(!ai)return 0;
 *ms=ai->lastMs;*count=ai->runs;return ai->state;
}





