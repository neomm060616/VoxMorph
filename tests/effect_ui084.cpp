// Test-only host. Never built into the application.
#include "../src/audio.cpp"
API int fixtureOpen084(){
 if(!fx084::open()||!fx084::rack)return 0;
 return WaitForSingleObject(fx084::rack->response.h,8000)==WAIT_OBJECT_0;
}
API void fixtureClose084(){fx084::close();}
API double fixtureTone084(){
 double sum=0;
 for(int k=0;k<60;k++){
  Packet p{};p.n=240;
  for(int j=0;j<240;j++)p.data[j]=.08*sin(6.2831853*(k*240+j)*80/48000.);
  if(!fx084::rack->apply(p))return -1;
  Sleep(5);
  if(k>=40)for(int j=0;j<240;j++)sum+=double(p.data[j])*p.data[j];
 }
 return sqrt(sum/4800);
}
