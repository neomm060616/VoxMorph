// Run from project root with 48k mono PCM16 input (canonical 44 byte header).
#include "../src/audio.cpp"
#include <filesystem>
#include <cassert>
int main(int argc,char** argv){
 setbuf(stdout,nullptr);
 if(argc!=2)return 1;

 FILE* f=fopen(argv[1],"rb");if(!f)return 2;
 unsigned h[11];assert(fread(h,4,11,f)==11&&h[6]==48000&&h[8]==1048578&&h[5]==65537);
 vector<short> samples(h[10]/2);assert(fread(samples.data(),2,samples.size(),f)==samples.size());fclose(f);
 auto home=filesystem::absolute("build").wstring();
 for(int mode=0;mode<2;mode++){
  fault=0;pts=0;active=true;mute=0;overloads=0;
  if(!mode){dsp=new DSP;dsp->v=dsp->target={-3,-2,.9f,1,1,0,1};}
  else{
   ai=new AiWorker(home+L"\\onnxruntime.dll",home);
   while(ai->state==1&&!fault)Sleep(10);
   if(fault){printf("load fault %d\n",fault.load());halt();return 3;}
  }
  auto file=home+(mode?L"\\ai.wav":L"\\dsp.wav");
  _wremove(file.c_str());assert(record(file.c_str()));
  cable=new Output;
  auto now=chrono::steady_clock::now();int n=0;vector<float> times;
  for(size_t pos=0;pos<samples.size()+48000&&!fault;pos+=240){
   float x[240]{},sink[240]{};
   for(int j=0;j<240&&pos+j<samples.size();j++)x[j]=samples[pos+j]/32768.f;
   callback(nullptr,nullptr,x,240);cable->render(sink,240);
   if(ai&&ai->runs!=n){n=ai->runs;times.push_back(ai->lastMs);}
   if(mode)this_thread::sleep_until(now+chrono::milliseconds(5*(pos/240+1)));
   else if(pos%4800==0)Sleep(3);
  }
  sort(times.begin(),times.end());
  if(times.size())printf("worker blocks %zu ms p50 %.2f p95 %.2f max %.2f\n",times.size(),times[times.size()/2],times[times.size()*95/100],times.back());
  printf("mode %d fault %d fileDrops %d simulatedUnder %d pts %lld\n",mode,fault.load(),drops.load(),cable->under.load(),pts.load());halt();if(fault)return 4;
 }
 fault=0;ai=new AiWorker(home+L"\\onnxruntime.dll",home+L"\\missing");
 while(!fault&&ai->state==1)Sleep(5);assert(fault==6);halt();puts("missing model OK");
}
