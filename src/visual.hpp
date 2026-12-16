#pragma once
// Single UI consumer. Never stall capture if a frame is still being drawn.
struct ScopeFrame {
 atomic<bool> ready{false},enabled{false};
 float wave[2][480];int size=0;
 void push(const float* in,const float* wet,int n){
  if(!enabled||ready.load(memory_order_acquire))return;
  copy_n(in,n,wave[0]);copy_n(wet,n,wave[1]);size=n;
  ready.store(true,memory_order_release);
 }
} scope084;
API int scopeRead(int enable,float* wave,float* level){
 scope084.enabled=enable!=0;
 if(!enable){scope084.ready=false;return 0;}
 for(int i=0;i<4;i++){level[2*i]=meters[i].rms;level[2*i+1]=meters[i].scopePeak.exchange(0.f);}
 if(!scope084.ready.load(memory_order_acquire))return 0;
 int n=scope084.size;
 for(int i=0;i<2;i++)copy_n(scope084.wave[i],n,wave+480*i);
 scope084.ready.store(false,memory_order_release);
 return n;
}
// Only post gain, EQ, gate, compressor and limiter may be overridden.
struct EarDraft {
 atomic<unsigned> revision{0};
 atomic<bool> enabled{false};
 atomic<float> data[12]{};
 unsigned seen=0;atomic<unsigned> session{1};
 Channel fx;
 StripFx rack;
 Pair voice[480];
 bool prepare(const Packet& packet,float envelope){
  if(!enabled||!monitor)return false;
  unsigned start=revision;
  if(start&1)return false;
  float v[12],mono[480];
  for(int i=0;i<12;i++)v[i]=data[i];
  if(start!=revision)return false;
  if(seen!=session){fx=Channel{};rack.left.reset();rack.right.reset();rack.gain=rack.dryWet=0;seen=session.load();}
  copy_n(packet.data,packet.n,mono);
  fx.run(mono,packet.n,envelope,v);
  for(int i=0;i<packet.n;i++)voice[i]={mono[i],mono[i]};
  rack.process(voice,packet.n,matrix.strips[1],false);
  return true;
 }
} ear084;
API void audition084(const float* draft){
 ear084.revision++;
 if(draft)for(int i=0;i<12;i++)ear084.data[i]=draft[i];
 if(!draft)ear084.session++;
 ear084.enabled=draft!=nullptr;
 ear084.revision++;
 if(!draft)listenEpoch++;
}
