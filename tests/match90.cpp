#define VOX_TRACE
#include "../src/audio.cpp"
#include <cassert>
#include <vector>
#include <fstream>
#include <iostream>
#include <memory>
#include <cstdlib>
#include <new>
using Clock90=chrono::steady_clock;
static thread_local bool watch=false;
static atomic<int> allocations{0};
void* operator new(size_t n){if(watch)++allocations;if(auto p=malloc(n))return p;throw bad_alloc();}
void operator delete(void* p)noexcept{free(p);}
void operator delete(void* p,size_t)noexcept{free(p);}
static vector<float> result;
static double events[32]{},arrived[32]{};
static atomic<int> hits{0},sent{0};
static Clock90::time_point epoch;
static int water=4;
static bool hosted=false;
static hostout084::OutputHostMap map90{};
static cap084::HostOutputPlayer player90;
static bool direct90=false;
static int tick90=0,quiet90=0;
static double now90(){return chrono::duration<double,milli>(Clock90::now()-epoch).count();}
static void inject(ma_device* d,void* raw,const void*,ma_uint32 n){
 float *out=(float*)raw;
 while(n){
  int len=min(240,(int)n);float x[240]{};
  for(int j=0;j<len;j++,tick90++){
   int at=tick90%24000;
   if(at==0&&tick90>=48000&&sent<16){events[sent]=now90();sent++;}
   if(tick90>=48000&&tick90<48000+16*24000&&at<4800)x[j]=.06f*sin(.032f*at);
  }
  if(direct90){for(int i=0;i<len;i++)out[i*2]=out[i*2+1]=x[i];}
  else {callback(nullptr,nullptr,x,len);
  if(hosted)cap084::hostOutputCallback(d,out,nullptr,len);else outputCallback(d,out,nullptr,len);}out+=2*len;n-=len;
 }
}
static void receive(ma_device*,void*,const void* input,ma_uint32 n){
 auto p=(const float*)input;if(!p)return;
 for(unsigned i=0;i<n;i++){
  if(abs(p[i])>.006f){
   if(quiet90>12000&&hits<32){arrived[hits]=now90();hits++;}
   quiet90=0;
  }else quiet90++;
 }
}
static void init90(float* p){
 resetRack();racks[0].gain=1;matrix=Matrix{};matrix.strips[1][4]=24;
 channel=Channel{};active=true;fault=0;pts=0;preNow=1;
 match90=create90(p);assert(match90);dryRisk=!safe90(match90);
}
extern "C" void stats90(double*);
static void loop90(float* p){
 CoInitialize(nullptr);assert(scan()==0);
 int target=-1,read=-1;
 for(unsigned i=0;i<no;i++)if(strstr(outs[i].name,"CABLE Input (VB-Audio Virtual Cable)"))target=i;
 for(unsigned i=0;i<ni;i++)if(strstr(ins[i].name,"CABLE Output (VB-Audio Virtual Cable)"))read=i;
 if(target<0||read<0||readerPid(ins[read].id.wasapi)!=0){puts("No idle VB-CABLE");return;}
 init90(p);opened[3]=true;knobs[Water]=water;
 if(hosted){
  hostout084::activeMap=&map90;hostBus[3]=true;player90.bridge=&map90.bus[3];player90.water=water;
 }
 publish(1);
 ma_device capture{},play{};
 auto cfg=ma_device_config_init(ma_device_type_capture);
 cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.capture.channels=1;cfg.capture.format=ma_format_f32;
 cfg.capture.pDeviceID=&ins[read].id;cfg.dataCallback=receive;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 assert(!openStream90(&ctx,cfg,&capture,water));
 cfg=ma_device_config_init(ma_device_type_playback);cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;
 cfg.playback.channels=2;cfg.playback.format=ma_format_f32;cfg.playback.pDeviceID=&outs[target].id;
 cfg.dataCallback=inject;cfg.pUserData=&sinks[3];cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 if(hosted)cfg.pUserData=&player90;
 assert(!openStream90(&ctx,cfg,&play,water));
 cout<<"water "<<water<<" hosted "<<hosted<<" WASAPI playback "<<play.playback.internalPeriodSizeInFrames<<" capture "<<capture.capture.internalPeriodSizeInFrames<<" frames"<<endl;
 auto cpu=[](){FILETIME a,b,k,u;GetProcessTimes(GetCurrentProcess(),&a,&b,&k,&u);return ((double)k.dwHighDateTime*4294967296+k.dwLowDateTime+(double)u.dwHighDateTime*4294967296+u.dwLowDateTime)*.0001;};double startCpu=cpu();
 epoch=Clock90::now();assert(!ma_device_start(&capture));assert(!ma_device_start(&play));
 for(int j=0;j<105;j++){Sleep(100);if(readerPid(ins[read].id.wasapi)!=0||fault){silenceSend();break;}}
 ma_device_uninit(&play);ma_device_uninit(&capture);
 cout<<(direct90?"direct":"match")<<" CPU % single core "<<100*(cpu()-startCpu)/now90()<<endl;
 cout<<"sent "<<sent<<" received "<<hits<<" fault "<<fault<<" under "<<(hosted?map90.bus[3].under.load():sinks[3].under.load())<<" drops "<<map90.bus[3].drops.load()<<endl;
 if(sent==16&&hits==16){
  double latency[16];for(int j=0;j<16;j++){latency[j]=arrived[j]-events[j];cout<<latency[j]<<" ";}sort(latency,latency+16);
  cout<<"\nmedian "<<(latency[7]+latency[8])/2<<" P95 "<<latency[15]<<endl;
 }
 double s[6];stats90(s);for(double x:s)cout<<x<<" ";cout<<endl;
 hostout084::activeMap=nullptr;opened[3]=false;halt();
}
int main(int argc,char** argv){
 float p[80];ifstream in("profile.bin",ios::binary);assert(in.read((char*)p,sizeof(p)));
 hosted=argc>3&&string(argv[3])=="host";if(argc>2)water=clamp(atoi(argv[2]),2,10);
 direct90=argc>1&&string(argv[1])=="baseline";
 if(direct90||(argc>1&&string(argv[1])=="loop")){loop90(p);return 0;}
 vector<float> x(720000);ifstream raw("source.bin",ios::binary);raw.read((char*)x.data(),x.size()*4);int n=raw.gcount()/4;assert(n>48000);x.resize(n+8192);
 init90(p);int latency=latency90(match90);result.reserve(n+4096);
 attachTrace([](i64,i64,const float* data,int len){result.insert(result.end(),data,data+len);});
 for(int i=0;i<n+latency;i+=240){watch=true;callback(nullptr,nullptr,x.data()+i,240);watch=false;}
 assert(!fault);cout<<"callback new "<<allocations<<" latency "<<latency<<endl;
 ofstream("realtime.bin",ios::binary).write((char*)(result.data()+latency),n*4);
 double s[6];stats90(s);for(double a:s)cout<<a<<" ";cout<<endl;
 attachTrace(nullptr);
 auto gate=[](const char* name){
  float out[480];float peak=0;
  for(int i:{3,4}){
   sinks[i].reset(i);busDev[i].pUserData=&sinks[i];StereoBlock z{};z.n=240;z.generation=epochFor(i);
   for(auto& q:z.data)q={.2f,.2f};
   for(int j=0;j<6;j++)assert(sinks[i].fifo.put(z));
   outputCallback(&busDev[i],out,nullptr,240);
   ofstream(string(name)+(i==3?"-B1.bin":"-B2.bin"),ios::binary).write((char*)out,sizeof(out));
   for(float f:out)peak=max(peak,abs(f));
  }
  cout<<name<<" B1/B2 peak "<<peak<<endl;return peak;
 };
 publish(1);assert(gate("control")>0);emergencySend(1);assert(!gate("emergency"));emergencySend(0);
 publish(1);fault=2;assert(!gate("fault"));fault=0;ma_device_notification note{};note.type=ma_device_notification_type_stopped;notifyDevice(&note);assert(!gate("disconnect"));
 fault=0;silenceSend();assert(!gate("switch"));halt();p[8]=0;init90(p);publish(1);assert(!gate("zero"));halt();
 assert(start90(-1,-1,-1,nullptr)==90&&locked);
 cout<<"invalid preset closed"<<endl;
 hostout084::OutputBridge bridge{};
 cap084::HostOutputPlayer tester;tester.water=2;tester.bridge=&bridge;
 ma_device dev{};dev.pUserData=&tester;
 bridge.gate=1;float output[480]{};
 auto feed=[&](int n){
  host084::Block b{};b.header.channels=2;b.header.frames=240;
  fill_n(b.samples,480,.1f);for(int i=0;i<n;i++)assert(bridge.ring.push(b));
 };
 auto pump=[&](){tester.render(&dev,output,240);return output[0];};
 feed(1);assert(!pump()&&!bridge.under);
 feed(1);assert(pump()>0);
 pump();pump();assert(tester.extra==1&&bridge.under==1);
 feed(2);assert(!pump());feed(1);assert(pump()>0);
 bridge.gate=0;assert(!pump()&&!tester.extra&&!bridge.ring.size());
 cout<<"host prefill, underrun recovery and gate reset PASS"<<endl;
}

