// Optional probe for separated speech bursts, with the desktop app running.
// Times are shared steady_clock callback arrival times, never inference costs.
#define NOMINMAX
#include "../vendor/miniaudio.h"
#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <thread>
#include <vector>
#include <string>
using namespace std;
using Clock=chrono::steady_clock;
static Clock::time_point epoch;
struct Track{
 ma_device dev{};
 vector<float> data;
 vector<double> events;vector<pair<double,double>> levels;
 int quiet=0;
 float threshold=.012f;
 explicit Track(int seconds){levels.reserve((seconds+5)*500);data.reserve((seconds+5)*48000);events.reserve(seconds*4);}
 static void cb(ma_device* d,void*,const void* input,ma_uint32 n){
  auto& t=*static_cast<Track*>(d->pUserData);
  double ms=chrono::duration<double,milli>(Clock::now()-epoch).count();
  auto x=static_cast<const float*>(input);
  if(t.data.size()+n>t.data.capacity())return;
  t.data.insert(t.data.end(),x,x+n);
  double sum=0;for(unsigned i=0;i<n;i++)sum+=x[i]*x[i];
  t.levels.emplace_back(ms,sqrt(sum/n));
  if(sum>n*t.threshold*t.threshold){
   if(t.quiet>=48000/2)t.events.push_back(ms);
   t.quiet=0;
  }else t.quiet+=n;
 }
 bool open(ma_context& ctx,ma_device_info& endpoint){
  auto cfg=ma_device_config_init(ma_device_type_capture);
  cfg.capture.pDeviceID=&endpoint.id;cfg.capture.format=ma_format_f32;cfg.capture.channels=1;
  cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
  cfg.dataCallback=cb;cfg.pUserData=this;
  return ma_device_init(&ctx,&cfg,&dev)==MA_SUCCESS;
 }
 void write(const string& path){
  FILE* f=fopen(path.c_str(),"wbx");if(!f){puts("Cannot create WAV (already exists?)");return;}
  unsigned bytes=(unsigned)data.size()*2;
  unsigned h[]={0x46464952,36+bytes,0x45564157,0x20746d66,16,65537,48000,96000,1048578,0x61746164,bytes};
  fwrite(h,1,44,f);
  for(float x:data){short s=short(clamp(x,-1.f,1.f)*32767);fwrite(&s,2,1,f);}
  fclose(f);
 }
};
int main(int argc,char** argv){
 ma_context ctx;ma_backend backend=ma_backend_wasapi;
 if(ma_context_init(&backend,1,nullptr,&ctx))return 1;
 ma_device_info* list=nullptr;ma_uint32 n=0;
 if(ma_context_get_devices(&ctx,nullptr,nullptr,&list,&n))return 2;
 int cable=-1;
 for(unsigned i=0;i<n;i++){printf("%u %s\n",i,list[i].name);if(strstr(list[i].name,"CABLE Output"))cable=i;}
 if(cable<0){puts("CABLE Output not detected. No measurement.");return 3;}
 if(argc!=4){puts("Usage: cable_probe inputIndex seconds prefix");return 0;}
 int input=atoi(argv[1]),seconds=atoi(argv[2]);
 if(input<0||input>=int(n)||input==cable||seconds<5||seconds>300)return 4;
 Track mic(seconds),readback(seconds);
 if(!mic.open(ctx,list[input])||!readback.open(ctx,list[cable]))return 5;
 epoch=Clock::now();
 if(ma_device_start(&readback.dev)||ma_device_start(&mic.dev))return 6;
 puts("Recording. Leave one second of silence, then speak short isolated vowels every 2 seconds.");
 this_thread::sleep_for(chrono::seconds(seconds));
 ma_device_uninit(&mic.dev);ma_device_uninit(&readback.dev);
 ma_context_uninit(&ctx);
 string prefix=argv[3];mic.write(prefix+"-mic.wav");readback.write(prefix+"-cable.wav");
 auto &a=mic.events,&b=readback.events;
 printf("mic events %zu, CABLE events %zu\n",a.size(),b.size());
 if(a.size()!=b.size()||a.empty())return 7;
 vector<double> delta;
 for(size_t i=0;i<a.size();i++){
  double d=b[i]-a[i];printf("mic=%.2f cable=%.2f delta=%.2f ms\n",a[i],b[i],d);
  if(d<0||d>1400)return 8;
  delta.push_back(d);
 }
 if(delta.size()<20){puts("Too few pairs; no percentiles.");return 9;}
 sort(delta.begin(),delta.end());
 printf("Burst onset estimate p50=%.2f ms p95=%.2f ms. Verify WAV alignment before use.\n",
  delta[size_t(ceil(.50*delta.size()))-1],delta[size_t(ceil(.95*delta.size()))-1]);
}
