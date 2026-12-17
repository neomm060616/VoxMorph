// Test-only host. Never built into the application.
#define fxWrite084 fixtureActualWrite084
#include "../src/audio.cpp"
#undef fxWrite084
static int rejectCount084=0;
API void fixtureReject084(int count){rejectCount084=count;}
API int fxWrite084(int i,int value){
 if(i==1&&rejectCount084>0){--rejectCount084;return 0;}
 return fx084::fixtureActualWrite084(i,value);
}
API int fixtureOpen084(){
 if(!fx084::open()||!fx084::rack)return 0;
 for(auto slot:fx084::chain)if(slot&&WaitForSingleObject(slot->response.h,8000)!=WAIT_OBJECT_0)return 0;
 return 1;
}
API void fixtureClose084(){fx084::close();}
API double fixtureTone084(){
 double sum=0;
 for(int k=0;k<60;k++){
  Packet p{};p.n=240;
  for(int j=0;j<240;j++)p.data[j]=.08*sin(6.2831853*(k*240+j)*80/48000.);
  if(!fx084::applyChain(p))return -1;
  Sleep(5);
  if(k>=40)for(int j=0;j<240;j++)sum+=double(p.data[j])*p.data[j];
 }
 return sqrt(sum/4800);
}
