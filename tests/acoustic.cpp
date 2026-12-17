// CLI: acoustic.exe DSP|AI|REF prefix test.wav [seconds]. Explicit physical loop test.
#define NOMINMAX
#include <windows.h>
#define main old_probe
#include "cable_probe.cpp"
#undef main
#include <filesystem>
#include <windows.h>
struct Stamp{long long input,source;double ms;};
vector<Stamp> stamps; vector<float> reference;
Clock::time_point baseTime;
void tracePacket(long long pts,long long source,const float* data,int n){
 if(stamps.size()>=stamps.capacity()||reference.size()+n>reference.capacity())return;
 stamps.push_back({pts,source,chrono::duration<double,milli>(Clock::now()-baseTime).count()});
 reference.insert(reference.end(),data,data+n);
}
struct Speaker {
 vector<float> wave;
 size_t pos=0;
 static void cb(ma_device* d,void* out,const void*,ma_uint32 n){
  Speaker& s=*(Speaker*)d->pUserData;
  for(unsigned i=0;i<n&&s.pos<s.wave.size();i++)((float*)out)[i]=s.wave[s.pos++];
 }
};
int main(int argc,char**argv){
 if(argc<4)return 1;
 setbuf(stdout,nullptr);
 auto root=filesystem::absolute("build").wstring();
 HMODULE core=LoadLibraryW((root+L"\\TraceCore.dll").c_str());
 if(!core)return 1;
 #define fn(name,ret,...) auto name=(ret(*)(__VA_ARGS__))GetProcAddress(core,#name);if(!name)return 2
 fn(attachTrace,void,decltype(&tracePacket));
 fn(scan,int);fn(endpoint,int,int,unsigned,wchar_t*,int);
 fn(startEngine,int,int,int,int,float*,const wchar_t*,const wchar_t*);
 fn(halt,void);fn(stats,void,double*);fn(aiStatus,int,float*,int*);
 if(scan())return 3;
 int mic=-1,vc=-1;wchar_t buf[512]{};
 for(int i=0;endpoint(1,i,buf,0);i++)if(wcsstr(buf,L"Realtek"))mic=i;
 for(int i=0;endpoint(0,i,buf,0);i++)if(wcsstr(buf,L"CABLE Input"))vc=i;
 ma_context ctx;ma_backend backend=ma_backend_wasapi;
 if(ma_context_init(&backend,1,nullptr,&ctx))return 4;
 ma_device_info *ins,*outs;ma_uint32 ni,no;
 if(ma_context_get_devices(&ctx,&outs,&no,&ins,&ni))return 5;
 int mi=-1,cb=-1,sp=-1;
 for(unsigned i=0;i<ni;i++){if(strstr(ins[i].name,"Realtek"))mi=i;if(strstr(ins[i].name,"CABLE Output"))cb=i;}
 for(unsigned i=0;i<no;i++)if(strstr(outs[i].name,"Realtek"))sp=i;
 if(min({mi,cb,sp,mic,vc})<0)return 6;
 FILE* f=fopen(argv[3],"rb");if(!f)return 7;
 unsigned h[11];if(fread(h,4,11,f)!=11||h[6]!=48000||h[8]!=1048578||h[5]!=65537)return 8;
 Speaker s;s.wave.resize(h[10]/2);
 for(float& x:s.wave){short a;if(fread(&a,2,1,f)!=1)return 9;x=a/32768.f;}fclose(f);
 int seconds=int(s.wave.size()/48000)+3;
 Track physical(seconds),received(seconds);
 if(!physical.open(ctx,ins[mi])||!received.open(ctx,ins[cb]))return 10;
 ma_device play{};
 auto cfg=ma_device_config_init(ma_device_type_playback);
 cfg.playback.pDeviceID=&outs[sp].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=1;
 cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.dataCallback=Speaker::cb;cfg.pUserData=&s;
 if(ma_device_init(&ctx,&cfg,&play))return 11;
 bool ref=string(argv[1])=="REF",ai=ref||string(argv[1])=="AI";
 if(ref){
  fn(configure,int,float*,float*,const wchar_t*);
  float v[26]{},id[256];FILE* file=fopen("build/zero/id.bin","rb");
  if(!file||fread(id,4,256,file)!=256)return 20;
  fclose(file);v[19]=1;v[24]=2;configure(v,id,nullptr);
 }float settings[]={-3,-2,.9f,1,1,0,1};
 stamps.reserve((seconds+40)*500);reference.reserve((seconds+40)*48000);baseTime=Clock::now();attachTrace(tracePacket);
 int result=startEngine(mic,-1,vc,settings,(root+L"\\onnxruntime.dll").c_str(),ai?root.c_str():nullptr);
 if(result)return 12;
 double m[24]={};float ms=0;int blocks=0;
 for(int i=0;i<300&&ai&&aiStatus(&ms,&blocks)!=3;i++){Sleep(100);double old=m[16];stats(m);if(m[16]!=old)printf("underflow at %.0f frames\n",m[3]);if(m[4])break;}
 if(m[4]||(ai&&aiStatus(&ms,&blocks)!=3)){printf("fault %.0f\n",m[4]);halt();return 13;}
 epoch=Clock::now();
 if(ma_device_start(&physical.dev)||ma_device_start(&received.dev)||ma_device_start(&play))return 14;
 for(int i=0;i<seconds*10;i++){Sleep(100);double old=m[16];stats(m);if(m[16]!=old)printf("underflow at %.0f frames\n",m[3]);if(m[4])break;}
 ma_device_uninit(&play);ma_device_uninit(&physical.dev);ma_device_uninit(&received.dev);
 aiStatus(&ms,&blocks);halt();ma_context_uninit(&ctx);
 printf("fault %.0f under %.0f blocks %d last %.1f frames %zu %zu\n",m[4],m[16],blocks,ms,physical.data.size(),received.data.size());
 string prefix=argv[2];
 double diff=chrono::duration<double,milli>(epoch-baseTime).count();
 FILE* csv=fopen((prefix+"-pts.csv").c_str(),"wx");if(!csv)return 17;
 for(auto z:stamps)fprintf(csv,"%lld,%lld,%.4f\n",z.input,z.source,z.ms-diff);
 fclose(csv);
 FILE* raw=fopen((prefix+"-reference.f32").c_str(),"wbx");if(!raw)return 18;
 fwrite(reference.data(),4,reference.size(),raw);fclose(raw);
 physical.write(prefix+"-mic.wav");received.write(prefix+"-cable.wav");
 for(auto *t:{&physical,&received}){
  FILE* fp=fopen((prefix+(t==&physical?"-mic.csv":"-cable.csv")).c_str(),"wx");if(!fp)return 16;
  for(auto r:t->levels)fprintf(fp,"%.3f,%.8f\n",r.first,r.second);
  fclose(fp);
 }
 return m[4]?15:0;
}

