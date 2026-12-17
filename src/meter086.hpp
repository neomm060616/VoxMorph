#pragma once
#include <atomic>
#include <cmath>
#include <algorithm>
struct MeterPair {
 std::atomic<float> rms{0},peak{0},sideRms[2]{},sidePeak[2]{};
 void reset(){
  rms=peak=0;
  for(int k=0;k<2;k++)sideRms[k]=sidePeak[k]=0;
 }
 static void raise(std::atomic<float>& dest,float value){
  float prev=dest.load(std::memory_order_relaxed);
  while(prev<value&&!dest.compare_exchange_weak(prev,value,std::memory_order_relaxed)){}
 }
 void write(const Pair* data,int n){
  float p[2]{};double energy[2]{};
  for(int i=0;i<n;i++){
   float a=data[i].l,b=data[i].r;
   p[0]=std::max(p[0],std::abs(a));p[1]=std::max(p[1],std::abs(b));
   energy[0]+=a*a;energy[1]+=b*b;
  }
  for(int k=0;k<2;k++){
   sideRms[k].store(float(std::sqrt(energy[k]/std::max(1,n))),std::memory_order_relaxed);
   raise(sidePeak[k],p[k]);
  }
  rms=float(std::sqrt((energy[0]+energy[1])/std::max(1,2*n)));
  raise(peak,std::max(p[0],p[1]));
 }
 void readStereo(double* out){
  for(int k=0;k<2;k++){
   out[2*k]=sideRms[k].load(std::memory_order_relaxed);
   out[2*k+1]=sidePeak[k].exchange(0,std::memory_order_relaxed);
  }
 }
};
