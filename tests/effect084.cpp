#include "../src/audio.cpp"
#include <cassert>
int wmain(int argc,wchar_t** argv){
 assert(argc==3);
 using namespace fx084;
 assert(delay()==0&&effectState084()==0);
 for(auto mode:{L"mono",L"stereo",L"crash",L"hang",L"nan",L"recover"}){
  SetEnvironmentVariableW(L"VM_EFFECT_TEST",mode);
  assert(effectSelect084(argv[2],argv[1])&&fx084::open());
  auto& r=*rack;
  assert(WaitForSingleObject(r.response.h,5000)==WAIT_OBJECT_0);
  assert(effectState084()==1440);
  HANDLE proc=nullptr;
  assert(DuplicateHandle(GetCurrentProcess(),r.process.h,GetCurrentProcess(),&proc,SYNCHRONIZE,FALSE,0));
  bool bad=!wcscmp(mode,L"crash")||!wcscmp(mode,L"hang")||!wcscmp(mode,L"nan");
  if(!bad){
   int pos=0;
   for(int k=0;k<40;k++){
    Packet p{};p.n=k%2?320:160;
    for(int j=0;j<p.n;j++)p.data[j]=((pos+j)%37-18)/32.f;
    assert(r.apply(p));
    for(int j=0;j<p.n;j++,pos++){
     float expected=pos<1440?0:((pos-1440)%37-18)/32.f*(!wcscmp(mode,L"stereo")?.375f:.5f);
     assert(p.data[j]==expected);
    }
    Sleep(6);
   }
  }else{
   dsp=new DSP;dsp->v=dsp->target=Params{3,0,1};
   active=true;fault=0;locked=false;pts=0;
   float input[240]={};
   for(int i=0;i<40&&!fault;i++){callback(nullptr,nullptr,input,240);Sleep(6);}
   assert(fault==15&&locked&&blocked(3)&&blocked(4));
   active=false;delete dsp;dsp=nullptr;
  }
  fx084::close();assert(WaitForSingleObject(proc,2000)==WAIT_OBJECT_0);CloseHandle(proc);
  wprintf(L"PASS %ls; worker reaped\n",mode);fflush(stdout);
 }
 SetEnvironmentVariableW(L"VM_EFFECT_TEST",L"mono");
 assert(effectSelect084(argv[2],argv[1]));
 for(int i=1;i<maxChain;i++)assert(effectAppend084(argv[2]));
 assert(!effectAppend084(argv[2])&&!fxFocus084(maxChain)&&fx084::open());
 for(auto slot:chain)assert(WaitForSingleObject(slot->response.h,8000)==WAIT_OBJECT_0);
 assert(effectState084()==5760&&!effectAppend084(argv[2]));
 for(int i=0;i<maxChain;i++)for(int j=0;j<i;j++)
  assert(GetProcessId(chain[i]->process.h)!=GetProcessId(chain[j]->process.h));
 for(int k=0;k<80;k++){
  Packet p{};p.n=240;fill_n(p.data,240,.5f);
  assert(applyChain(p));
  for(int j=0;j<240;j++)assert(p.data[j]==(k<24?0.f:.03125f));
  Sleep(6);
 }
 assert(TerminateProcess(chain[1]->process.h,73));
 assert(WaitForSingleObject(chain[1]->process.h,2000)==WAIT_OBJECT_0&&effectState084()<0);
 dsp=new DSP;dsp->v=dsp->target=Params{3,0,1};active=true;locked=false;fault=0;
 float samples[240]{};callback(nullptr,nullptr,samples,240);
 assert(fault==15&&locked&&blocked(3)&&blocked(4));
 active=false;delete dsp;dsp=nullptr;fx084::close();
 wprintf(L"PASS four isolated workers, exact 5760 frame delay and cascade gain, middle crash locks both sends\n");
 unsigned char snapshot[24]={23};int length=4;float gain=.125f;
 memcpy(snapshot+16,&length,4);memcpy(snapshot+20,&gain,4);
 assert(effectSelect084(argv[2],argv[1])&&!fxStartupState084(0,snapshot,23));
 assert(fxStartupState084(0,snapshot,24)&&fx084::open());
 assert(WaitForSingleObject(rack->response.h,5000)==WAIT_OBJECT_0);
 assert(fxRequestState084());
 for(int j=0;j<500&&!fxReadState084(nullptr,0);j++)Sleep(10);
 unsigned char saved[24];
 assert(fxReadState084(saved,23)==-1&&fxReadState084(saved,24)==24&&!memcmp(saved,snapshot,24));
 fx084::close();
 assert(effectSelect084(argv[2],argv[1])&&fxStartupState084(0,saved,24)&&fx084::open());
 assert(WaitForSingleObject(rack->response.h,5000)==WAIT_OBJECT_0);
 for(int k=0;k<18;k++){
  Packet p{};p.n=240;fill_n(p.data,240,.5f);assert(applyChain(p));Sleep(6);
  for(int j=0;j<240;j++)assert(p.data[j]==(k<6?0.f:.0625f));
 }
 fx084::close();saved[0]++;
 assert(effectSelect084(argv[2],argv[1])&&fxStartupState084(0,saved,24)&&fx084::open());
 assert(WaitForSingleObject(rack->process.h,5000)==WAIT_OBJECT_0&&effectState084()<0);fx084::close();
 wprintf(L"PASS private IBStream state captured and restored after restart, exact samples, wrong CID and truncation rejected\n");
 assert(effectSelect084(L"",argv[1]));assert(fx084::open());assert(!rack);assert(delay()==0);return 0;
}
