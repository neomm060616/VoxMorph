#pragma once
// One capture writer, one analyser. The consumer owns read, even on stop.
struct ScopeFrame {
 struct Slot {float wave[2][480];int n; i64 generation,sequence,pts,qpc,gaps;};
 Slot slots[32];
 atomic<unsigned> write{0},read{0};
 atomic<i64> generation{0};
 i64 sequence=0,gaps=0;
 void push(const float* in,const float* wet,int n,i64 pts=0){
  auto g=generation.load(memory_order_acquire);
  if(!(g&1))return;
  ++sequence;
  unsigned w=write.load(memory_order_relaxed);
  if(n<=0||n>480||w-read.load(memory_order_acquire)>=32){++gaps;return;}
  Slot& s=slots[w%32];s.n=n;s.generation=g;s.pts=pts;s.sequence=sequence;s.gaps=gaps;
  LARGE_INTEGER now;QueryPerformanceCounter(&now);s.qpc=now.QuadPart;
  copy_n(in,n,s.wave[0]);copy_n(wet,n,s.wave[1]);
  write.store(w+1,memory_order_release);
 }
 void stop(){auto g=generation.load();if(g&1)generation.store(g+1);}
} scope084;
// Odd generations are subscriptions. Never reset either ring index from a control thread.
API i64 scopeSubscribe(int enable){
 scope084.stop();
 if(enable)return ++scope084.generation;
 return 0;
}
API int scopeNext(i64 generation,float* wave,i64* metadata){
 auto& q=scope084;
 unsigned r=q.read.load(memory_order_relaxed),end=q.write.load(memory_order_acquire);
 while(r!=end){
  if(!generation||generation!=q.generation.load())return -1;
  auto& s=q.slots[r%32];int n=s.n;bool valid=s.generation==generation;
  if(valid){
   for(int i=0;i<2;i++)copy_n(s.wave[i],n,wave+480*i);
   if(metadata){
    metadata[0]=s.sequence;metadata[1]=s.pts;metadata[2]=s.qpc;metadata[3]=s.gaps;
    metadata[4]=generation;metadata[5]=48000;metadata[6]=1;metadata[7]=0; // v1, no wet alignment claim
   }
  }
  q.read.store(++r,memory_order_release);
  if(valid)return n;
 }
 return 0;
}
API void scopeLevels(float* level){
 for(int i=0;i<4;i++){level[2*i]=meters[i].rms;level[2*i+1]=meters[i].scopePeak.exchange(0.f);}
}
// Compatibility for existing single-reader clients.
API int scopeRead(int enable,float* wave,float* level){
 if(!enable){scopeSubscribe(0);return 0;}
 scopeLevels(level);
 auto g=scope084.generation.load();
 if(!(g&1))g=scopeSubscribe(1);
 return max(0,scopeNext(g,wave,nullptr));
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
