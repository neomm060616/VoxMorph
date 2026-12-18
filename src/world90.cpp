#include <algorithm>
#include <vector>
#include <cmath>
#include <atomic>
#include "world/dio.h"
#include "world/stonemask.h"
#include "world/cheaptrick.h"
#include "world/d4c.h"
using namespace std;
static atomic<int> calls[4]{};
extern "C" __declspec(dllexport) void worldCalls(int* v){for(int i=0;i<4;i++)v[i]=calls[i];}
// Output: seconds, F0, voiced, mean aperiodicity, 64 log-spaced power bands.
extern "C" __declspec(dllexport) int worldFrames(const float* samples,int n,float* out,int capacity,int* fft){
 if(!samples||!out||!fft||n<48000||n>720000)return -1;
 try{
  constexpr int fs=48000;
  vector<double>x(samples,samples+n);double dc=0;
  for(double a:x){if(!isfinite(a))return -1;dc+=a/n;}
  for(double& a:x)a-=dc;
  DioOption d;InitializeDioOption(&d);d.frame_period=5;d.f0_floor=65;d.f0_ceil=550;
  int m=GetSamplesForDIO(fs,n,d.frame_period);
  if(m<2||m>capacity)return -2;
  vector<double> t(m),rough(m),f(m);
  ++calls[0];Dio(x.data(),n,fs,&d,t.data(),rough.data());
  ++calls[1];StoneMask(x.data(),n,fs,t.data(),rough.data(),m,f.data());
  int count=0;
  for(int i=0;i<m;i++){
   double e=0;int center=int(t[i]*fs);
   for(int j=max(0,center-480);j<min(n,center+480);j++)e+=x[j]*x[j];
   if(!isfinite(f[i])||!isfinite(t[i]))return -3;
   if(e<.001||f[i]<60||f[i]>600)f[i]=0;
   else ++count;
  }
  if(count<30)return -4;
  CheapTrickOption c;InitializeCheapTrickOption(fs,&c);c.f0_floor=65;
  int size=c.fft_size=GetFFTSizeForCheapTrick(fs,&c);*fft=size;
  if(size<512||size>8192)return -2;
  int bins=size/2+1;
  vector<double> store(size_t(m)*bins);vector<double*> sp(m);
  for(int i=0;i<m;i++)sp[i]=store.data()+i*bins;
  ++calls[2];CheapTrick(x.data(),n,fs,t.data(),f.data(),m,&c,sp.data());
  for(int i=0;i<m;i++){
   auto row=out+i*68;row[0]=t[i];row[1]=f[i];row[2]=f[i]>0;
   for(int j=0;j<bins;j++)if(!isfinite(sp[i][j])||sp[i][j]<0)return -3;
   for(int j=0;j<64;j++){
    double hz=100*pow(100.,j/63.);
    int bin=clamp(int(round(hz*size/fs)),0,bins-1);
    row[4+j]=10*log10(sp[i][bin]+1e-12);
   }
  }
  D4COption opt;InitializeD4COption(&opt);
  for(int i=0;i<m;i++)sp[i]=store.data()+i*bins;
  ++calls[3];D4C(x.data(),n,fs,t.data(),f.data(),m,size,&opt,sp.data());
  for(int i=0;i<m;i++){
   auto row=out+i*68;double noise=0;
   for(int j=0;j<bins;j++)if(!isfinite(sp[i][j]))return -3;
   for(int j=size/48;j<size/6;j++)noise+=sp[i][j];
   row[3]=noise/(size/6-size/48);
  }
  return m;
 }catch(...){return -5;}
}
