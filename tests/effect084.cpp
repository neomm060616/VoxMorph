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
 assert(effectSelect084(L"",argv[1]));assert(fx084::open());assert(!rack);assert(delay()==0);return 0;
}
