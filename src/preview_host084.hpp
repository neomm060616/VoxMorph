#pragma once
// R51 stage 3B-7b: takeStart/takeEnd capture ownership.
static cap084::CaptureHost* takeHost=nullptr;
static void hostTakeSink(const float* x,uint32_t n){
 int at=takeClip.used.load();
 int count=min<int>((int)n,48000*15-at);
 if(count>0){copy_n(x,count,takeClip.samples+at);takeClip.used=at+count;}
}
API int takeEnd(float* dest,int size){
 if(!takeClip.open)return 0;
 bool failed=false;
 if(takeClip.hostTake){
  if(takeHost){failed=takeHost->localFault.load(std::memory_order_acquire)!=0;takeHost->shutdown(true);delete takeHost;takeHost=nullptr;}
  takeClip.hostTake=false;takeClip.open=false;
 }else{
  ma_device_uninit(&takeClip.device);takeClip.open=false;
 }
 int n=failed?0:max(0,min(size,takeClip.used.load()));
 if(dest&&n)copy_n(takeClip.samples,n,dest);
 SecureZeroMemory(takeClip.samples,sizeof(takeClip.samples));takeClip.used=0;return n;
}
API int takeStart(int index){
 if(active||takeClip.open||unsigned(index)>=ni||virtualDevice(ins[index].name))return 0;
 if(cap084::captureHostEnabled()){
  auto* h=new cap084::CaptureHost();
  h->updateGlobalFault=false;
  h->onPrimary=hostTakeSink;
  hostout084::OutputHostConfig none{};
  takeClip.used=0;
  if(h->start(ins[index].id.wasapi,false,L"",0,L"",none)){
   takeHost=h;takeClip.open=true;takeClip.hostTake=true;return 1;
  }
  h->shutdown(false);delete h;
 }
 auto c=ma_device_config_init(ma_device_type_capture);
 c.capture.pDeviceID=&ins[index].id;c.capture.format=ma_format_f32;c.capture.channels=1;
 c.sampleRate=48000;c.dataCallback=Take::capture;c.wasapi.noAutoStreamRouting=MA_TRUE;
 if(!init)return 0;
 if(ma_device_init(&ctx,&c,&takeClip.device)!=MA_SUCCESS)return 0;
 takeClip.open=true;
 if(ma_device_start(&takeClip.device)!=MA_SUCCESS){takeEnd(nullptr,0);return 0;}
 return 1;
}
