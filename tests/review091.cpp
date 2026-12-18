// Regression checks for the VoxMorph 0.9.1 native review items.
#include "../src/audio.cpp"
#include <cassert>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <iostream>
#include <limits>
#include <memory>
#include <string>
#include <thread>
#include <vector>
using namespace std;
extern "C" int worldFrames(const float*,int,float*,int,int*);

static void checkMixSettings(){
 float v[7]={1,1,1,0,0,0,20};
 mixSettings(v,0);
 assert(isfinite(preGain.load())&&preGain.load()>0);
 mixSettings(nullptr,0);
 float bad[7]={NAN,1,1,0,0,0,20};
 int blend=blendMs.load();
 mixSettings(bad,0);
 assert(blendMs.load()==blend);
 float huge[7]={1,1,1,0,0,1e30f,1e30f};
 mixSettings(huge,0);
 assert(chunkMs.load()==0);
 assert(blendMs.load()==20);
 cout<<"M-03 mixSettings null/non-finite/range PASS"<<endl;
}

static void checkSetLive(){
 isolated084::Frame f{};
 f.shift=0;f.gate=-54;f.chunk=90;f.blend=999;
 for(int i=0;i<isolated084::controlSlots;i++)f.controls[i]=0;
 assert(isolated084::setLive(f));
 assert(blendMs.load()==20);
 assert(chunkMs.load()==90);
 f.controls[0]=NAN;
 assert(!isolated084::setLive(f));
 f.controls[0]=1e30f;
 f.blend=20;
 assert(isolated084::setLive(f));
 assert(knobs[0].load()==controlHigh[0]);
 f.blend=-5;
 assert(isolated084::setLive(f));
 assert(blendMs.load()==0);
 f.chunk=999;
 assert(!isolated084::setLive(f));
 cout<<"M-04 setLive clamps controls/blend/chunk PASS"<<endl;
}

static void checkMessage(){
 fx084::Message m;
 const Steinberg::Vst::TChar* val=u"abc";
 Steinberg::Vst::TChar out[16]{};
 assert(m.setString(nullptr,val)!=Steinberg::kResultOk);
 assert(m.setString("k",nullptr)!=Steinberg::kResultOk);
 assert(m.setString("k",val)==Steinberg::kResultOk);
 assert(m.getString("k",nullptr,16)!=Steinberg::kResultOk);
 assert(m.getString(nullptr,out,16)!=Steinberg::kResultOk);
 assert(m.getString("k",out,16)==Steinberg::kResultOk);
 assert(wcscmp((const wchar_t*)out,(const wchar_t*)val)==0);
 assert(m.setInt(nullptr,1)!=Steinberg::kResultOk);
 Steinberg::int64 iv=0;
 assert(m.getInt(nullptr,iv)!=Steinberg::kResultOk);
 assert(m.setBinary(nullptr,(const void*)"x",1)!=Steinberg::kResultOk);
 assert(m.setBinary("b",nullptr,1)!=Steinberg::kResultOk);
 assert(m.setBinary("b",nullptr,0)==Steinberg::kResultOk);
 const void* pv=nullptr;uint32_t n=7;
 assert(m.getBinary(nullptr,pv,n)!=Steinberg::kResultOk);
 assert(m.getBinary("zz",pv,n)!=Steinberg::kResultOk);
 cout<<"M-05 Message null/empty guards PASS"<<endl;
}

static void checkEndpointBits(){
 hostout084::OutputHostMap local{};
 local.cfg[3].exclusive=1;
 local.bus[3].frames.store(240);
 hostout084::publishActiveMap(&local);
 opened[3]=true;hostBus[3]=true;active=false;fault=0;
 double d[6]{};
 int mask=routeState(d);
 assert((mask&16)!=0);
 assert((mask&8)!=0);
 assert(d[1]==240);
 assert(endpoint(0,0,nullptr,0)==0);
 hostout084::retireActiveMap(&local);
 opened[3]=false;hostBus[3]=false;
 cout<<"M-02 hosted exclusive bit + endpoint null PASS"<<endl;
}

static void checkStats64(){
 for(int i=0;i<=200;i++)histogram[i]=0;
 histogram[5]=1;histogram[6]=4294967295u;
 double a[24]{};
 stats(a);
 assert(fabs(a[22]-0.06)<1e-9);
 assert(fabs(a[23]-0.06)<1e-9);
 for(int i=0;i<=200;i++)histogram[i]=0;
 histogram[0]=10;
 stats(a);
 assert(fabs(a[22]-0.01)<1e-9);
 assert(fabs(a[23]-0.01)<1e-9);
 for(int i=0;i<=200;i++)histogram[i]=0;
 cout<<"M-02 64-bit histogram + bin0 PASS"<<endl;
}

static void checkPpm(){
 hostout084::OutputBridge bridge{};
 cap084::HostOutputPlayer tester;tester.water=2;tester.bridge=&bridge;
 ma_device dev{};dev.pUserData=&tester;
 bridge.gate=1;float output[480]{};
 auto feed=[&](int n){
  host084::Block b{};b.header.channels=2;b.header.frames=240;
  fill_n(b.samples,480,.1f);for(int i=0;i<n;i++)assert(bridge.ring.push(b));
 };
 feed(2);tester.render(&dev,output,240);
 feed(0);tester.render(&dev,output,240);
 assert(bridge.ppm.load()<0);
 assert(bridge.ppm.load()==-160);
 cout<<"H-03 signed ppm PASS ("<<bridge.ppm.load()<<")"<<endl;
}

static void checkPreviewCapacity(){
 HANDLE h=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(PreviewClipHeader)+16,nullptr);
 assert(h);
 void* v=MapViewOfFile(h,FILE_MAP_ALL_ACCESS,0,0,0);
 assert(v);
 auto* hdr=(PreviewClipHeader*)v;
 hdr->magic=0x50525631u;hdr->version=1;hdr->channels=1;hdr->rate=48000;hdr->frames=1000000;
 int rc=previewPlay084(L"no-such-device",h);
 assert(rc==2);
 DWORD flags=0;
 assert(!GetHandleInformation(h,&flags));
 UnmapViewOfFile(v);
 cout<<"H-02 preview header capacity + handle close PASS"<<endl;
}

static void checkActiveMapStress(){
 atomic<bool> stop{false};atomic<uint64_t> reads{0};
 vector<thread> readers;
 for(int i=0;i<4;i++)readers.emplace_back([&]{
  while(!stop){
   hostout084::ActiveMapGuard guard;
   if(guard.p){
    volatile uint64_t frames=guard.p->bus[3].frames.load();
    volatile uint32_t applied=guard.p->applied.load();
    (void)frames;(void)applied;reads++;
   }
  }
 });
 for(int i=0;i<150;i++){
  HANDLE h=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(hostout084::OutputHostMap),nullptr);
  assert(h);
  auto* m=(hostout084::OutputHostMap*)MapViewOfFile(h,FILE_MAP_ALL_ACCESS,0,0,sizeof(hostout084::OutputHostMap));
  assert(m);
  m->bus[3].frames.store((uint64_t)i);
  hostout084::publishActiveMap(m);
  if((i&15)==0)Sleep(0);
  hostout084::retireActiveMap(m);
  UnmapViewOfFile(m);
  CloseHandle(h);
 }
 stop=true;
 for(auto& t:readers)t.join();
 assert(reads.load()>0);
 cout<<"H-04 activeMap reader barrier PASS ("<<reads.load()<<" reads)"<<endl;
}

static void checkTakeFault(){
 fault=0;
 cap084::CaptureHost local;
 local.updateGlobalFault=false;
 local.markHostFault();
 assert(fault.load()==0);
 assert(local.hostUnresponsive.load());
 assert(local.localFault.load()==1);
 cap084::CaptureHost global;
 global.markHostFault();
 assert(fault.load()==1);
 fault=0;
 SetEnvironmentVariableW(L"VOX_CAPTURE_HOST",L"0");
 ma_device_info fake{};
 strcpy(fake.name,"Test Microphone");
 ins=&fake;ni=1;no=0;init=false;active=false;takeClip.open=false;
 assert(takeStart(0)==0);
 init=false;ins=nullptr;ni=0;
 SetEnvironmentVariableW(L"VOX_CAPTURE_HOST",nullptr);
 cout<<"H-05 offline fault isolation + init guard PASS"<<endl;
}

static void checkSafe90(){
 auto make=[](float* p){
  fill_n(p,80,0.f);p[9]=100;p[10]=200;p[11]=300;p[8]=80;p[79]=1;p[2]=100;
 };
 float p[80];make(p);
 {unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(m);assert(!safe90(m.get()));}
 p[0]=1;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(safe90(m.get()));}
 make(p);p[4]=40;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(safe90(m.get()));}
 make(p);p[3]=85;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(safe90(m.get()));}
 make(p);p[12]=2;p[13]=-2;p[79]=.45;
 {unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(safe90(m.get()));}
 make(p);p[5]=1;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(!safe90(m.get()));}
 p[5]=5;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(safe90(m.get()));}
 make(p);p[8]=0;{unique_ptr<Match90,decltype(&destroy90)> m(create90(p),destroy90);assert(!safe90(m.get()));}
 cout<<"L-03 safe90 shape coverage PASS"<<endl;
}

static void checkConvertClip(){
 active=false;useReference=false;knobs[InputOff]=0;preGain=1;
 vector<float> in(4800,.1f),out(4800);
 Params pp{0,0,1,0,0,0,0};
 cancelRender=true;
 assert(convertClip(in.data(),4800,out.data(),&pp,nullptr,nullptr)==1);
 assert(convertClip(in.data(),2147483647,out.data(),&pp,nullptr,nullptr)==0);
 assert(convertClip(in.data(),4800,out.data(),&pp,nullptr,nullptr)==1);
 cout<<"M-08 convertClip range/cancel reset PASS"<<endl;
}

static void checkRetrieval(){
 const wchar_t* name=L"review091-index.bin";
 FILE* f=_wfopen(name,L"wb");assert(f);
 vector<float> row(768,.5f);
 assert(fwrite(row.data(),sizeof(float),row.size(),f)==row.size());
 fclose(f);
 featuresFile=name;
 knobs[RetrievalKey]=50;
 {
  vc::Retrieval r;
  assert(!r.rows.empty());
  float a[768];fill_n(a,768,.5f);
  r.apply(a);
  for(float x:a)assert(isfinite(x));
  a[0]=3.0e38f;
  r.apply(a);
  for(float x:a)assert(isfinite(x));
 }
 featuresFile.clear();
 _wremove(name);
 knobs[RetrievalKey]=0;
 cout<<"M-09 Retrieval overflow fallback PASS"<<endl;
}

static void checkWorld(){
 vector<float> s(48000);
 for(int i=0;i<48000;i++)s[i]=.2f*sinf(6.2831853f*220*i/48000)+.1f*sinf(6.2831853f*440*i/48000);
 vector<float> out(68*300);int fft=0;
 int m=worldFrames(s.data(),48000,out.data(),300,&fft);
 assert(m>0&&m<=300&&fft>=512);
 for(int i=0;i<m;i++)for(int j=0;j<68;j++)assert(isfinite(out[i*68+j]));
 cout<<"M-10 worldFrames clamp/buffer reuse PASS ("<<m<<" frames, fft "<<fft<<")"<<endl;
}

static int decodeOne(const char* path,int maxFrames,const char* outPath){
 wstring wp(path,path+strlen(path));
 vector<float> data((size_t)maxFrames);
 int hz=0;
 int n=decodeM4a(wp.c_str(),data.data(),maxFrames,&hz);
 if(n<0)return 1;
 FILE* f=fopen(outPath,"wb");
 if(!f)return 2;
 if(n>0)fwrite(data.data(),sizeof(float),size_t(n),f);
 fclose(f);
 double energy=0;for(int i=0;i<n;i++)energy+=double(data[i])*data[i];
 cout<<"decode "<<path<<" frames="<<n<<" hz="<<hz<<" energy="<<energy<<endl;
 return n>0?0:3;
}

int main(int argc,char** argv){
 if(argc>=5&&string(argv[1])=="decode"){
  return decodeOne(argv[2],atoi(argv[3]),argv[4]);
 }
 checkMixSettings();
 checkSetLive();
 checkMessage();
 checkEndpointBits();
 checkStats64();
 checkPpm();
 checkPreviewCapacity();
 checkActiveMapStress();
 checkTakeFault();
 checkSafe90();
 checkConvertClip();
 checkRetrieval();
 checkWorld();
 cout<<"REVIEW091 PASS"<<endl;
 return 0;
}
