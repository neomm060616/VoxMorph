#include "../src/audio.cpp"
#include <cassert>
using namespace fx084;
int wmain(int argc,wchar_t** argv){
 assert(argc==3);
 assert(effectSelect084(argv[2],argv[1])&&fx084::open());
 HANDLE waits[]={rack->response.h,rack->process.h};
 if(WaitForMultipleObjects(2,waits,FALSE,10000)!=WAIT_OBJECT_0){
  DWORD code;GetExitCodeProcess(rack->process.h,&code);printf("startup failure %lu error %u\n",code,rack->map.f->error.load());return 1;
 }
 int n=fxCount084(nullptr);
 printf("parameters %d editor %d\n",n,fxEditor084(0));fflush(stdout);
 int gain=-1;
 for(int i=0;i<n;i++){
  wchar_t label[129];unsigned id;int steps,reset;
  int v=fxParam084(i,label,&id,&steps,&reset);
  printf("%d %u %ls %d default %d\n",i,id,label,v,reset);
  if(wcsstr(label,L"Low")&&!steps&&gain<0)gain=i;
 }
 fflush(stdout);assert(n>0);
 if(gain<0)gain=0;
 auto play=[](){
  double sum=0;
  for(int k=0;k<60;k++){
   Packet p{};p.n=240;for(int j=0;j<240;j++)p.data[j]=.08*sin(6.2831853*(k*240+j)*80/48000.);
   assert(rack->apply(p));Sleep(5);
   if(k>=40)for(float v:p.data)sum+=double(v)*v;
  }
  return sqrt(sum/4800);
 };
 double before=play();
 assert(fxWrite084(gain,100000000));Sleep(60);
 double after=play();
 printf("index %d RMS %.7f -> %.7f normalized %d\n",gain,before,after,fxParam084(gain,nullptr,nullptr,nullptr,nullptr));fflush(stdout);
 assert(before>0&&abs(after-before)>0.001);
 assert(fxEditor084(1)>0);Sleep(800);
 auto pid=GetProcessId(rack->process.h);
 HWND window=FindWindowW(L"VoxMorphEffect084",nullptr);DWORD actual=0;
 GetWindowThreadProcessId(window,&actual);
 printf("editor state %d pid match %d visible %d child %d\n",fxEditor084(0),pid==actual,IsWindowVisible(window),GetWindow(window,GW_CHILD)!=nullptr);fflush(stdout);
 assert(pid==actual&&IsWindowVisible(window)&&fxEditor084(0)==2);
 assert(play()>0);
 fxEditor084(2);Sleep(100);assert(!IsWindowVisible(window));
 fxEditor084(1);Sleep(200);assert(IsWindowVisible(window));fx084::close();
 puts("PASS editor opened, processed, hidden, reopened and closed");
 return 0;
}
