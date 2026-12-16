// Offline regression using production mixer, epoch checks and output callback.
#include "../src/audio.cpp"
#include <cassert>
int main(){
 assert(!ai && locked);
 Params p{2,0,1};assert(!unsafeVoice(&p));
 p.pitch=0;assert(unsafeVoice(&p));
 p.pitch=NAN;assert(unsafeVoice(&p));
 p.pitch=3;p.wet=.99f;assert(unsafeVoice(&p));
 active=true;monitor=true;
 for(int id:{3,4}){
  auto& sink=sinks[id];sink.reset(id);
  auto& device=busDev[id];device.pUserData=&sink;
  float out[128];
  auto feed=[&]{
   StereoBlock x{};x.n=480;x.generation=epochFor(id);
   for(auto& pair:x.data)pair={.4f,.4f};
   for(int j=0;j<10;++j)assert(sink.fifo.put(x));
  };
  auto silent=[&]{
   fill_n(out,128,1.f);outputCallback(&device,out,nullptr,64);
   return all_of(out,out+128,[](float x){return x==0;});
  };
  publish(1);feed();assert(!silent());
  emergencySend(1);assert(!blocked(0));publish(1);assert(locked && silent());
  active=false;active=true;publish(1);assert(locked);
  emergencySend(0);assert(locked);feed();publish(1);assert(silent());
  feed();assert(!silent());fault=7;assert(silent());silenceSend();
  fault=0;assert(silent());dryRisk=true;publish(1);assert(locked);
  dryRisk=false;mute=1;publish(1);assert(locked);mute=0;
 }
 puts("PASS DSP safety, two sends, monitor isolation, fault, stale queue, explicit rearm");
}
