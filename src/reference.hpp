#pragma once
// Streaming implementation for Moonbox's MeanVC2 graphs. See docs/参考与混音.md.
#include <complex>
namespace refvc {
using Floats=vector<float>;
constexpr double tau=6.283185307179586;
struct Graph {
 Ort::Env env{ORT_LOGGING_LEVEL_ERROR,"reference"};
 Ort::SessionOptions opts;
 Ort::MemoryInfo mem=Ort::MemoryInfo::CreateCpu(OrtArenaAllocator,OrtMemTypeDefault);
 Graph(int threads){
  opts.SetIntraOpNumThreads(threads);opts.SetInterOpNumThreads(1);
  opts.AddConfigEntry("session.intra_op.allow_spinning","0");
 }
 template<class T> Ort::Value tensor(T* p,initializer_list<int64_t> dims){
  size_t n=1;for(auto d:dims)n*=d;
  return Ort::Value::CreateTensor<T>(mem,p,n,dims.begin(),dims.size());
 }
};
Floats down(const float* input,int count){
 Floats y(count/3);
 float h[49];double sum=0;
 for(int j=-24;j<=24;j++){
  h[j+24]=(.5+.5*cos(tau*j/48))*(j?sin(tau*.155*j)/(tau*.5*j):.31);sum+=h[j+24];
 }
 for(int i=0;i<count/3;i++){
  double x=0;for(int j=0;j<49;j++)x+=h[j]*input[clamp(3*i+j-24,0,count-1)];
  y[i]=float(x/sum);
 }
 return y;
}
API int embedVoice(const wchar_t* runtime,const wchar_t* dir,const float* samples,int n,float* dest){
 if(!runtime||!dir||!samples||!dest||n<48000*2||n>48000*15)return 0;
 try{
  vc::loadRuntime(runtime);Graph g(5);
  Ort::Session net(g.env,(wstring(dir)+L"\\speaker.onnx").c_str(),g.opts);
  auto wave=down(samples,n);auto x=g.tensor(wave.data(),{1,(int64_t)wave.size()});
  const char *in="wave",*out="emb";
  auto batch=net.Run(Ort::RunOptions{nullptr},&in,&x,1,&out,1);
  auto embedding=vc::Model::result(batch[0],{1,256});
  if(!any_of(embedding,embedding+256,[](float x){return x!=0;})||
     any_of(embedding,embedding+256,[](float x){return !isfinite(x)||abs(x)>=10000;}))return 0;
  copy_n(embedding,256,dest);
  return 1;
 }catch(const exception& e){fprintf(stderr,"%s\n",e.what());return 0;}
}
struct Bank {
 float win[400],weight[256];int bin[256];
 Bank(){
  for(int i=0;i<400;i++)win[i]=pow(.5-.5*cos(tau*i/399),.85);
  for(int j=0;j<256;j++){
   double f=81*log((700+31.25*j)/720.)/log(8700./720.);
   bin[j]=int(floor(f))-1;weight[j]=f-floor(f);
  }
 }
 void frame(const float* src,float* mel){
  complex<float> x[512]{};
  double dc=0;for(int i=0;i<400;i++)dc+=src[i];dc/=400;
  for(int i=0,r=0;i<512;i++){
   if(i<400)x[r]=float(((src[i]-dc)-.97*(src[max(i-1,0)]-dc))*32768*win[i]);
   int m=256;while(m&&(r&m)){r^=m;m>>=1;}r|=m;
  }
  for(int n=1;n<512;n*=2){
   auto w=polar(1.f,float(-tau/(n*2)));
   for(int k=0;k<512;k+=2*n){
    complex<float> rot(1);
    for(int j=k;j<k+n;j++){
     auto a=x[j],b=rot*x[j+n];x[j]=a+b;x[j+n]=a-b;rot*=w;
    }
   }
  }
  fill_n(mel,80,0.f);
  for(int i=0;i<256;i++){
   float p=norm(x[i]);int j=bin[i];
   if(unsigned(j)<80)mel[j]+=p*(1-weight[i]);
   if(unsigned(j+1)<80)mel[j+1]+=p*weight[i];
  }
  for(int i=0;i<80;i++)mel[i]=logf(max(1.192093e-7f,mel[i]));
 }
};
struct Stream:Graph {
 static constexpr int hop=3840,future=5040,alignment=0; // fbank 45 + lookahead 40 + overlap 20 ms
 static constexpr bool gpu=false;
 Ort::Session enc,dit,voc;
 Bank bank;
 float speaker[256],pcm[2000]{},fb[880],att[12288]{},cnn[12288]{},bn[3*256]{};
 float noise[640]{},history[80*20]{},window[640],prev=0;
 float levelHistory[future+hop]{},gate=0;
 Floats keys=Floats(1),values=Floats(1),cs=Floats(640*321),sn=cs;
 int64_t off=4,past=0;
 mt19937 randGen{17};normal_distribution<float> normal;
 int steps;
 Stream(const wstring& dir,const float* id,int threads,int flow):Graph(threads),
  enc(env,(dir+L"\\content_80ms.onnx").c_str(),opts),dit(env,(dir+L"\\dit_40ms.onnx").c_str(),opts),
  voc(env,(dir+L"\\vocoder.onnx").c_str(),opts),steps(clamp(flow,1,3)){
  copy_n(id,256,speaker);
  for(int j=0;j<640;j++){
   window[j]=(.5-.5*cos(tau*j/640))/960;
   for(int k=0;k<=320;k++){
    double a=tau*j*k/640,s=(k==0||k==320)?1:2;
    cs[j*321+k]=s*cos(a);sn[j*321+k]=-s*sin(a);
   }
  }
  for(auto& a:noise)a=normal(randGen);
 }
 void step(int index){
  float cond[2048],x[640];
  for(int j=0;j<8;j++)for(int i=0;i<256;i++){
   float u=min(2.f,index+j*.25f);int a=min(1,int(u));float f=u-a;
   cond[j*256+i]=bn[a*256+i]*(1-f)+bn[(a+1)*256+i]*f;
  }
  copy_n(noise,640,x);copy_n(noise+320,320,noise);
  for(int j=320;j<640;j++)noise[j]=normal(randGen);
  const char *in[]={"x","t","r","cond","spk","offset","k_cache","v_cache"},*out[]={"u","k_cache_out","v_cache_out"};
  for(int i=0;i<steps;i++){
   float t=1-float(i)/steps,r=1-float(i+1)/steps;
   Ort::Value data[]={tensor(x,{1,8,80}),tensor(&t,{1}),tensor(&r,{1}),tensor(cond,{1,8,256}),tensor(speaker,{1,256}),tensor(&past,{}),
    tensor(keys.data(),{4,1,2,past,64}),tensor(values.data(),{4,1,2,past,64})};
   auto batch=dit.Run(Ort::RunOptions{nullptr},in,data,8,out,3);
   auto v=vc::Model::result(batch[0],{1,8,80});
   for(int j=0;j<640;j++)x[j]-=v[j]/steps;
   if(i+1==steps){
    int len=int(past)+4,keep=min(128,len);
    for(int b=1;b<=2;b++){
     auto src=vc::Model::result(batch[b],{4,1,2,len,64});
     Floats& cache=b==1?keys:values;cache.resize(512*keep);
     for(int h=0;h<8;h++)copy_n(src+64*((h+1)*len-keep),keep*64,cache.data()+h*keep*64);
    }
    past=keep;
   }
  }
  for(int i=0;i<320;i++)history[12*80+index*320+i]=.5f*(x[i]+1);
 }
 void convert(const float* input,float* output){
  memmove(levelHistory,levelHistory+hop,future*sizeof(float));
  copy_n(input,hop,levelHistory+future);
  auto wave=down(input,hop);
  memmove(pcm,pcm+1280,720*sizeof(float));copy_n(wave.data(),1280,pcm+720);
  for(int i=0;i<11;i++)bank.frame(pcm+160*i,fb+80*i);
  const char *in[]={"fbank","offset","att_cache","cnn_cache"},*out[]={"bn","att_cache_out","cnn_cache_out"};
  // FastU2++ has a finite positional table (5000). As in the upstream
  // streaming entry point, rebase to the four retained attention positions.
  if(off>=4000)off=4;
  Ort::Value args[]={tensor(fb,{1,11,80}),tensor(&off,{}),tensor(att,{6,4,4,128}),tensor(cnn,{6,1,256,8})};
  auto data=enc.Run(Ort::RunOptions{nullptr},in,args,4,out,3);off+=2;if(off>=4000)off=4;
  copy_n(vc::Model::result(data[0],{1,2,256}),512,bn+256);
  copy_n(vc::Model::result(data[1],{6,4,4,128}),12288,att);
  copy_n(vc::Model::result(data[2],{6,1,256,8}),12288,cnn);
  memmove(history,history+640,960*sizeof(float));
  step(0);step(1);copy_n(bn+512,256,bn);
  float mel[1600];for(int i=0;i<1600;i++)mel[i%80*20+i/80]=history[i];
  auto m=tensor(mel,{1,80,20});
  const char *name="mel",*spec[]={"real","imag"};
  auto z=voc.Run(Ort::RunOptions{nullptr},&name,&m,1,spec,2);
  auto re=vc::Model::result(z[0],{1,321,20}),im=vc::Model::result(z[1],{1,321,20});
  float y[1280]{};
  for(int f=9;f<20;f++){
   float a[321],b[321];for(int k=0;k<=320;k++){a[k]=re[k*20+f];b[k]=im[k*20+f];}
   for(int j=0;j<640;j++){
    int at=(f-12)*160+j;if(unsigned(at)>=1280)continue;
    float v=0;auto c=&cs[j*321],s=&sn[j*321];
    for(int k=0;k<=320;k++)v+=a[k]*c[k]+b[k]*s[k];
    y[at]+=v*window[j];
   }
  }
  for(int i=0;i<1280;i++){
   if(!isfinite(y[i]))throw runtime_error("vocoder");
   float v=clamp(y[i],-1.f,1.f);
   for(int j=0;j<3;j++)output[3*i+j]=prev+(v-prev)*((j+1)/3.f);
   prev=v;
  }
  // A flow model can synthesize noise even for all-zero inputs. Follow
  // source energy at the corresponding output timestamp, not the newest
  // microphone block. Continue updating all graph caches in silence.
  for(int i=0;i<hop;i+=240){
   float energy=0;
   for(int j=0;j<240;j++)energy+=levelHistory[i+j]*levelHistory[i+j];
   float target=clamp((sqrtf(energy/240)-.0002f)/.0004f,0.f,1.f);
   for(int j=0;j<240;j++){
    gate+=(target-gate)*(gate<target?.009f:.0015f);
    if(gate<1e-5f)gate=0;
    output[i+j]*=gate;
   }
  }
 }
};
}
