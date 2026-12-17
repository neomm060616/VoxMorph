// Offline regression using production mixer, epoch checks and output callback.
#include "../src/audio.cpp"
#include <cassert>
int main(){
 assert(!ai && locked);
 assert(readerMerge084(0,GetCurrentProcessId())==0);
 assert(readerMerge084(0,1)==1&&readerMerge084(1,1)==1&&readerMerge084(1,2)==-2);
 assert(readerMerge084(-2,1)==-2&&readerMerge084(0,0)==-1);
 puts("PASS shared reader discrimination");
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
 emergencySend(1);
 float wave[960]{},level[8]{},in[4]={.2f},wet[4]={.1f};
 scopeRead(1,wave,level);scope084.push(in,wet,4);
 meters[0].push(in,4);
 assert(scopeRead(1,wave,level)==4&&wave[0]==.2f&&wave[480]==.1f);
 assert(level[1]==.2f);
 assert(!scopeRead(1,wave,level)&&level[1]==0&&meters[0].peak==.2f);scopeRead(0,nullptr,nullptr);
 i64 meta[8]{},gen=scopeSubscribe(1);
 scope084.push(in,wet,481);
 for(int j=0;j<34;j++)scope084.push(in,wet,4,4*j);
 for(int j=0;j<32;j++){
  assert(scopeNext(gen,wave,meta)==4&&meta[1]==4*j&&meta[4]==gen&&meta[5]==48000&&meta[7]==0);
 }
 assert(scopeNext(gen,wave,meta)==0);
 scope084.push(in,wet,4,136);
 assert(scopeNext(gen,wave,meta)==4&&meta[3]==3);
 scope084.push(in,wet,4,140);
 i64 nextGen=scopeSubscribe(1);scope084.push(wet,in,4,0);
 assert(scopeNext(gen,wave,meta)==-1);
 assert(scopeNext(nextGen,wave,meta)==4&&meta[1]==0&&wave[0]==.1f);
 scopeSubscribe(0);
 puts("PASS scope ring bounds, gaps, generation and channel order");
 Packet pkt{};pkt.n=240;pkt.pts=9000;fill_n(pkt.data,240,.25f);
 matrix.strips[1][4]=31;
 float draft[12]={-15};audition084(draft);
 assert(ear084.prepare(pkt,1)&&pkt.data[239]==.25f&&knobs[PostGain]==0);
 for(auto& x:ear084.voice)x={-.5f,-.5f};
 distribute(pkt,false,true);
 assert(mixed[0].data[239].l<0&&mixed[3].data[239].l>0&&mixed[4].data[239].l>0);
 audition084(nullptr);assert(!ear084.prepare(pkt,1));
 puts("PASS scope and ear-only routing");
 // No devices: exercise real summing with both raw channels assigned to every bus.
 auxOpen=true;auxFeed.reset();StereoBlock rawBlock{};rawBlock.n=480;
 for(auto& pair:rawBlock.data)pair={.35f,.35f};
 for(int i=0;i<4;i++)assert(auxFeed.fifo.put(rawBlock));
 matrix.strips[0][4]=matrix.strips[3][4]=31;
 matrix.strips[1][4]=0;
 fill_n(stripsAudio[0],pkt.n,Pair{.2f,.2f});
 distribute(pkt,false,false);
 assert(stripsAudio[3][239].l>0&&mixed[0].data[239].l>0);
 for(int b:{3,4})for(int n=0;n<pkt.n;n++)assert(mixed[b].data[n].l==0&&mixed[b].data[n].r==0);
 matrix.strips[1][4]=24;matrix.strips[0][3]=1;
 distribute(pkt,false,false);
 for(int b:{3,4})assert(mixed[b].data[239].l>0);
 puts("PASS mic and hardware 2 isolated from B1/B2, monitor solo preserves wet sends");
 float ctl[ControlCount]{};ctl[Eq]=1;ctl[PostGain]=99;
 assert(configure(ctl,nullptr,nullptr)==0&&knobs[Eq].load()==0&&knobs[PostGain].load()==0);
 ctl[PostGain]=0;
 assert(configure(ctl,nullptr,nullptr)==1&&knobs[Eq].load()==1&&knobs[PostGain].load()==0);
 knobs[Eq]=0;
 dsp=new DSP;Params good{2,0,1};
 for(int i=0;i<128;i++)assert(dsp->commands.put(good));
 assert(changeChecked(&good,0,0,0)==0);
 delete dsp;dsp=nullptr;fault=0;
 puts("PASS configure is all-or-nothing and changeChecked rejects a full command queue");
 puts("PASS DSP safety, two sends, monitor isolation, fault, stale queue, explicit rearm");
}
