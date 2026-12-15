#include "../src/audio.cpp"
#include <cassert>
int main(){setbuf(stdout,NULL);
 Params v={-4,-2,.95,1,1,0,1};
 DSP fx;fx.v=fx.target=v;float x[240],y[240];int transitions=0;float last=0;
 for(int j=0;j<12000;j++){
  for(int k=0;k<240;k++)x[k]=.23f*sinf(6.2831853f*220*(k+j*240)/48000);
  assert(fx.process({j*240,240,x,y}));
  for(float a:y){assert(isfinite(a)&&abs(a)<=1);if(last<=0&&a>0)transitions++;last=a;}
 }
 printf("60s synthetic, zero crossings per second %.2f\n",transitions/60.);
 assert(transitions/60.<210&&transitions/60.>135);
 dsp=new DSP;dsp->v=dsp->target=v;active=true;
 const wchar_t* path=L"build\\signal-test.wav";
 _wremove(path);assert(record(path));
 for(int i=0;i<200;i++){mute=i>=100;callback(nullptr,nullptr,x,240);if(i%32==0)Sleep(4);}
 finish();assert(recFrames==48000&&!diskError&&!drops);
 FILE* f=_wfopen(path,L"rb");assert(f);unsigned h[11];assert(fread(h,4,11,f)==11&&h[6]==48000&&h[10]==96000&&h[8]==1048578);
 short s;int energy=0;
 for(int i=0;i<48000;i++){assert(fread(&s,2,1,f));if(i<24000)energy+=abs(s);else assert(!s);}
 assert(energy>0);fclose(f);halt();
 // Test actual callback routing without sending the source to a physical speaker.
 dsp=new DSP;dsp->v=dsp->target=v;active=true;mute=0;monitor=compareRaw=1;
 phones=new Output;cable=new Output;
 Packet a{},b{};
 for(int j=0;j<100;j++){
  sendOff=j%2;callback(nullptr,nullptr,x,240);
  assert(phones->fifo.get(a)&&!memcmp(a.data,x,sizeof x));
  if(sendOff)assert(!cable->fifo.get(b));
  else assert(cable->fifo.get(b)&&memcmp(b.data,x,sizeof x));
 }
 monitor=0;sendOff=false;callback(nullptr,nullptr,x,240);
 assert(cable->fifo.get(b)&&!phones->fifo.get(a));halt();
 Output o;Packet z{};z.n=240;
 for(int i=0;i<16;i++)assert(o.fifo.put(z));assert(!o.fifo.put(z));
 o.render(y,240);assert(o.ppm>0);
 assert(!scan());printf("WASAPI capture=%u playback=%u, DSP/mute/WAV/queue OK\n",ni,no);
 if(getenv("VOICE_TEST_MIC")&&ni){
  for(unsigned i=0;i<ni;i++){
   int r=start(i,no?0:-1,-1,&v);if(r){printf("device %u start failed %d\n",i,r);continue;}
   Sleep(3200);double a[24]={};stats(a);printf("device %u pts=%.0f fault=%.0f processing=%.4f ms\n",i,a[3],a[4],a[2]);halt();
  }
 }
}


