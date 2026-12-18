#pragma once
#ifndef MA_NO_DECODING
API int fileRate(const wchar_t* name){
 ma_decoder d{};
 if(!name||ma_decoder_init_file_w(name,nullptr,&d)!=MA_SUCCESS)return 0;
 int hz=int(d.outputSampleRate);
 ma_decoder_uninit(&d);return hz;
}
API int decodeFile(const wchar_t* name,float* data,int maxFrames){
 if(!name||!data||maxFrames<1)return 0;
 ma_decoder d{};auto cfg=ma_decoder_config_init(ma_format_f32,1,48000);
 if(ma_decoder_init_file_w(name,&cfg,&d)!=MA_SUCCESS)return 0;
 ma_uint64 n=0;auto result=ma_decoder_read_pcm_frames(&d,data,maxFrames,&n);ma_decoder_uninit(&d);
 if(result!=MA_SUCCESS&&result!=MA_AT_END)return 0;
 for(int i=0;i<int(n);i++)if(!isfinite(data[i]))return 0;
 return int(n);
}
#endif
// Explicit, offline, engine-only test. The UI disables model or device changes for its lifetime.
API int profileVoice(const wchar_t* runtime,const wchar_t* dir,float* samples,int count,int target,float* result){
 if(active||!runtime||!dir||!samples||count<48000||!result||useReference||(target!=1&&target!=2))return 0;
 struct Restore {float prior=knobs[Backend].load();~Restore(){knobs[Backend]=prior;}} restore;
 try{
  knobs[Backend]=float(target);vc::loadRuntime(runtime);vc::Model model(dir);
  vector<float> input(model.hop),output(model.hop);float timings[20];
  for(int i=0;i<24;i++){
   for(int j=0;j<model.hop;j++)input[j]=samples[(i*model.hop+j)%count];
   auto start=chrono::steady_clock::now();
   model.convert(input.data(),output.data());
   if(i>=4)timings[i-4]=chrono::duration<float,milli>(chrono::steady_clock::now()-start).count();
  }
  sort(timings,timings+20);result[0]=(timings[9]+timings[10])*.5f;result[1]=timings[18];result[2]=model.hop/48.f;
  return 1;
 }catch(...){return 0;}
}
atomic<bool> cancelRender{false};
API void interruptRender(int value){cancelRender=value!=0;}
// Snapshot render, available only with the device graph stopped.
API int convertClip(float* samples,int n,float* out,Params* params,const wchar_t* runtime,const wchar_t* dir){
 if(active||n<=0||n>48000*60||!samples||!out||!params||(!runtime&&dir))return 0;
 cancelRender=false;
 try{
  Channel fx;DSP processor;processor.v=processor.target=*params;
  size_t pad=16000;
  vector<float> input(size_t(n)+pad),temp(size_t(n)+pad);
  for(int i=0;i<n;i++)input[i]=knobs[InputOff]?0.f:clamp(samples[i]*preGain,-1.f,1.f);
  fx.clean(input.data(),n);
  auto infer=[&](auto& model){
   if(model.hop<1||model.future<0)throw runtime_error("model window");
   size_t need=size_t(model.hop)+size_t(model.future)+1;
   if(need>pad){pad=need;input.resize(size_t(n)+pad);temp.resize(size_t(n)+pad);}
   for(int i=0;i<n+model.future;i+=model.hop){if(cancelRender)throw runtime_error("cancelled");model.convert(input.data()+i,temp.data()+i);}
   copy_n(temp.data()+model.future,n,out);
  };
  if(!dir){if(!processor.process({0,n,input.data(),out}))return 0;}
  else{
   vc::loadRuntime(runtime);
   if(useReference){auto m=make_unique<refvc::Stream>(dir,identityVector,opt(Threads,1),opt(Flow,2));infer(*m);}
   else{vc::Model m(dir);infer(m);}
  }
  float follow=0;
  for(int i=0;i<n;i+=240){
   int count=min(240,n-i);
   for(int j=i;j<i+count;j++)follow=max(abs(input[j]),follow*.9998f);
   fx.run(out+i,count,follow);
  }
  if(knobs[InputOff]||!preGain)fill_n(out,n,0.f);
  return 1;
 }catch(const exception& e){fprintf(stderr,"%s\n",e.what());return 0;}
}
