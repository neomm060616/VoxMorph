// Real CABLE Output capture for local R26 verification. No network, no external upload.
#define NOMINMAX
#include "../vendor/miniaudio.h"
#include <windows.h>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <vector>
using namespace std;
struct Capture {
 ma_device dev{};
 vector<float> data;
 int channels=1;
 static void cb(ma_device* d,void*,const void* input,ma_uint32 n){
  auto* t=static_cast<Capture*>(d->pUserData);
  const float* x=static_cast<const float*>(input);
  if(t->channels<=1)t->data.insert(t->data.end(),x,x+n);
  else for(ma_uint32 i=0;i<n;i++){
   float sum=0;for(int k=0;k<t->channels;k++)sum+=x[i*t->channels+k];
   t->data.push_back(sum/t->channels);
  }
 }
};
int main(int argc,char** argv){
 if(argc<4||argc>6){puts("usage: cable_capture seconds output.wav ready.txt [capture-device] [channels]");return 2;}
 int seconds=atoi(argv[1]);
 if(seconds<2||seconds>120){puts("seconds must be 2..120");return 2;}
 ma_context ctx;ma_backend backend=ma_backend_wasapi;
 if(ma_context_init(&backend,1,nullptr,&ctx)!=MA_SUCCESS)return 3;
 ma_device_info* list=nullptr;ma_uint32 count=0;
 if(ma_context_get_devices(&ctx,nullptr,nullptr,&list,&count)!=MA_SUCCESS){ma_context_uninit(&ctx);return 3;}
 int cable=-1;
 const char* wanted=argc==5?argv[4]:"CABLE Output";
 for(unsigned i=0;i<count;i++)if(strstr(list[i].name,wanted)){cable=int(i);break;}
 if(cable<0){printf("%s not found\n",wanted);ma_context_uninit(&ctx);return 3;}
 Capture cap;
 if(argc==6){cap.channels=atoi(argv[5]);if(cap.channels<1||cap.channels>8){puts("channels must be 1..8");ma_context_uninit(&ctx);return 2;}}
 auto cfg=ma_device_config_init(ma_device_type_capture);
 cfg.capture.pDeviceID=&list[cable].id;cfg.capture.format=ma_format_f32;
 cfg.capture.channels=(ma_uint32)cap.channels;cfg.sampleRate=48000;cfg.periodSizeInFrames=240;
 cfg.wasapi.noAutoStreamRouting=MA_TRUE;cfg.dataCallback=Capture::cb;cfg.pUserData=&cap;
 if(ma_device_init(&ctx,&cfg,&cap.dev)!=MA_SUCCESS){ma_context_uninit(&ctx);return 4;}
 if(ma_device_start(&cap.dev)!=MA_SUCCESS){ma_device_uninit(&cap.dev);ma_context_uninit(&ctx);return 4;}
 unsigned long long start=GetTickCount64();
 FILE* r=fopen(argv[3],"wb");
 if(r){fprintf(r,"start=%llu\n",start);fclose(r);}
 Sleep((DWORD)seconds*1000);
 ma_device_uninit(&cap.dev);ma_context_uninit(&ctx);
 FILE* f=fopen(argv[2],"wb");
 if(!f){puts("cannot create wav");return 5;}
 unsigned bytes=(unsigned)cap.data.size()*2;
 unsigned h[]={0x46464952,36+bytes,0x45564157,0x20746d66,16,65537,48000,96000,1048578,0x61746164,bytes};
 fwrite(h,1,44,f);
 for(float x:cap.data){short s=short(max(-1.f,min(1.f,x))*32767);fwrite(&s,2,1,f);}
 fclose(f);
 r=fopen(argv[3],"wb");
 if(r){fprintf(r,"start=%llu\nend=%llu\nframes=%zu\n",start,GetTickCount64(),cap.data.size());fclose(r);}
 printf("CAPTURE frames=%zu seconds=%.2f\n",cap.data.size(),cap.data.size()/48000.0);
 return 0;
}
