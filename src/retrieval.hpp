#pragma once
namespace vc {
// Bounded raw 768-float ContentVec rows. Search a 96-dimensional projection,
// then refine the best candidates with full distances.
struct Retrieval {
 vector<float> rows;
 Retrieval(){
  if(featuresFile.empty())return;
  FILE* f=_wfopen(featuresFile.c_str(),L"rb");
  if(!f)throw runtime_error("index inaccessible");
  fseek(f,0,SEEK_END);long size=ftell(f);rewind(f);
  if(size<=0||size%3072||size>3072*4096){fclose(f);throw runtime_error("index size");}
  rows.resize(size/4);bool ok=fread(rows.data(),4,rows.size(),f)==rows.size();fclose(f);
  if(!ok||any_of(rows.begin(),rows.end(),[](float x){return !isfinite(x)||abs(x)>100;}))throw runtime_error("index data");
 }
 void apply(float* a){
  float r=knobs[RetrievalKey]/100;if(rows.empty()||r<=0)return;
  pair<float,int> top[8];for(auto& p:top)p={1e30f,0};
  for(int j=0;j<int(rows.size());j+=768){
   float d=0;for(int i=0;i<96;i++){float e=a[i]-rows[j+i];d+=e*e;}
   if(d<top[7].first){top[7]={d,j};for(int k=7;k&&top[k]<top[k-1];k--)swap(top[k],top[k-1]);}
  }
  float total=0,sum[768]{};
  for(auto p:top)if(p.first<1e30f){
   float d=.0001f;auto b=rows.data()+p.second;
   for(int i=0;i<768;i++){float e=a[i]-b[i];d+=e*e;}
   float w=1/(d*d);total+=w;for(int i=0;i<768;i++)sum[i]+=w*b[i];
  }
  for(int i=0;i<768;i++)a[i]+=r*(sum[i]/total-a[i]);
 }
};
float yin(const float* x){
 float dif[269]{},sum=0;
 for(int lag=1;lag<=268;lag++){
  float d=0;for(int i=0;i<320;i+=2){float e=x[i]-x[i+lag];d+=e*e;}
  sum+=d;dif[lag]=sum>1e-7f?lag*d/sum:1;
  if(lag>27&&dif[lag-1]<.15f&&dif[lag]>=dif[lag-1]){
   float a=dif[lag-2],b=dif[lag-1],c=dif[lag];
   return 16000.f/(lag-1+.5f*(a-c)/max(1e-7f,a+c-2*b));
  }
 }
 return 0;
}
}
