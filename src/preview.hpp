#pragma once
// File playback never targets CABLE. The window owns the preview lifetime.
struct Preview {
 ma_device dev{};bool open=false;
 vector<float> clip;size_t pos=0;
 static void play(ma_device* d,void* out,const void*,ma_uint32 n){
  auto self=static_cast<Preview*>(d->pUserData);
  size_t count=min(size_t(n),self->clip.size()-self->pos);
  copy_n(self->clip.data()+self->pos,count,(float*)out);self->pos+=count;
 }
} preview;
API void stopPreview(){
 if(preview.open)ma_device_uninit(&preview.dev);
 preview.open=false;preview.clip.clear();
}
API int playPreview(int index,const float* samples,int n,float gain){
 stopPreview();
 if(unsigned(index)>=no||n<1||!samples||!isfinite(gain)||index==publishIndex||virtualDevice(outs[index].name))return 0;
 auto cfg=ma_device_config_init(ma_device_type_playback);
 cfg.playback.pDeviceID=&outs[index].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=1;
 cfg.sampleRate=48000;cfg.wasapi.noAutoStreamRouting=MA_TRUE;cfg.pUserData=&preview;cfg.dataCallback=Preview::play;
 preview.clip.assign(samples,samples+n);preview.pos=0;
 for(auto& x:preview.clip)x=clamp(x*gain,-1.f,1.f);
 if(ma_device_init(&ctx,&cfg,&preview.dev)!=MA_SUCCESS)return 0;
 preview.open=true;if(ma_device_start(&preview.dev)!=MA_SUCCESS){stopPreview();return 0;}
 return 1;
}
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
 if(active||n<=0||!samples||!out||!params||(!runtime&&dir))return 0;
 try{
  Channel fx;DSP processor;processor.v=processor.target=*params;
  vector<float> input(n+16000),temp(n+16000);
  for(int i=0;i<n;i++)input[i]=knobs[InputOff]?0.f:clamp(samples[i]*preGain,-1.f,1.f);
  fx.clean(input.data(),n);
  auto infer=[&](auto& model){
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
