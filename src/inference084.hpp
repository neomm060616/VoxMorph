#pragma once
// Child side and live-control bridge for the inference stream protocol.
// The process boundary is owned by bridge084.hpp; this file keeps the
// existing RVC/reference worker protocol and entry point.
#include "bridge084.hpp"
namespace isolated084 {
inline void setLive(const Frame& f){
 modelShift=f.shift;gateDb=f.gate;blendMs=f.blend;
 for(int j=0;j<ControlCount;++j)knobs[j]=f.controls[j];
}
template<class Model> int serve(Frame& f,Model& m,HANDLE request,HANDLE response,HANDLE owner){
 int n=m.hop;
 if(n<=0||n>6720||n%240)return 6;
 f.backend=m.gpu;f.hop=n;f.future=m.future;
 SetThreadPriority(GetCurrentThread(),THREAD_PRIORITY_ABOVE_NORMAL);
 for(int i=0;i<(m.gpu?4:1);i++)m.convert(f.in,f.out);
 if constexpr(is_same_v<Model,vc::Model>)fill_n(m.tail,800,0.f);
 f.ack=0;unsigned expected=0;
 HANDLE events[]={owner,request};
 for(;;){
  if(!SetEvent(response))return 7;
  if(WaitForMultipleObjects(2,events,FALSE,INFINITE)!=WAIT_OBJECT_0+1||f.stop)return 0;
  if(f.magic!=version||f.hop!=n||f.seq!=++expected)return 7;
  setLive(f);m.convert(f.in,f.out);f.alignment=m.alignment;f.ack=expected;
 }
}
}
API int inferenceChild084(HANDLE file,HANDLE request,HANDLE response,HANDLE owner,const wchar_t* runtime){
 using namespace isolated084;
 View view;view.p=(Frame*)MapViewOfFile(file,FILE_MAP_ALL_ACCESS,0,0,sizeof(Frame));
 if(!view.p)return 6;
 auto& f=*view.p;
 if(f.magic!=version||f.bytes!=sizeof(Frame)||f.dir[32767]||f.index[32767])return 6;
 try{
  useReference=f.ref!=0;chunkMs=f.chunk;featuresFile=f.index;setLive(f);
  vc::loadRuntime(runtime);
  if(f.ref){
   auto m=make_unique<refvc::Stream>(f.dir,f.identity,opt(Threads,1),opt(Flow,2));
   f.error=serve(f,*m,request,response,owner);
  }else{
   auto m=make_unique<vc::Model>(f.dir);
   f.error=serve(f,*m,request,response,owner);
  }
 }catch(const Ort::Exception& e){f.error=e.GetOrtErrorCode()==ORT_EP_FAIL?12:f.seq?7:6;}
 catch(const exception& e){
  auto why=e.what();f.error=strstr(why,"index ")?13:strstr(why,"NVIDIA")||strstr(why,"DML")||strstr(why,"onnxruntime.dll")?12:f.seq?7:6;
 }catch(...){f.error=f.seq?7:6;}
 if(f.error)SetEvent(response);
 return f.error;
}
