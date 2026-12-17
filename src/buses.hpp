#pragma once
#include "rack.hpp"
#include "sources.hpp"
#include "output_host084.hpp"
// All matrices are published from the one UI thread as a complete snapshot.
struct Matrix {
 float strips[5][stripSize]{};
 float masters[5][2]{};
 bool mono[10]{};
 float tone[3]{};
 int recordTap=1,listen=0;
} matrix;
Queue<Matrix,64> edits;
int busIDs[5]={-1,-1,-1,-1,-1},loopId=-1;
wstring fileSources[2];
atomic<unsigned> routingEpoch{1},listenEpoch{1};
inline unsigned epochFor(int id){return id<3?listenEpoch.load():routingEpoch.load();}
atomic<bool> locked{true},dryRisk{false};
atomic<int> busError{-1};
bool dspTransition=false;
bool exclusiveCable=false,auxOpen=false,micExclusive=false,hostAux=false,hostLoop=false;
int auxId=-1,virtualId=-1;
ma_device auxDev;
API void inputPlan(int second,int virtualIn,int exclusiveMic){
 if(!active){auxId=second;virtualId=virtualIn;micExclusive=exclusiveMic!=0;}
}
struct StereoEq {
 float bass[2]{},mid[2]{};
 void process(Pair* x,int n,const float* t){
  float b=dbamp(t[0]),m=dbamp(t[1]),h=dbamp(t[2]);
  for(int j=0;j<n;j++)for(int i=0;i<2;i++){
   float& s=i?x[j].r:x[j].l;
   bass[i]+=.0322f*(s-bass[i]);mid[i]+=.374f*(s-mid[i]);
   s=b*bass[i]+m*(mid[i]-bass[i])+h*(s-mid[i]);
  }
 }
} virtualEq;
void sumMono(Pair* data,int n){
 for(int i=0;i<n;i++)data[i].r=data[i].l=(data[i].l+data[i].r)*.5f;
}
struct MeterPair {
 atomic<float> rms{0},peak{0};
 void reset(){rms=peak=0;}
 void write(const Pair* data,int n){
  float p=0;double energy=0;
  for(int i=0;i<n;i++){float a=data[i].l,b=data[i].r;
   p=max(p,max(abs(a),abs(b)));energy+=a*a+b*b;}
  rms=float(sqrt(energy/max(1,n*2)));
  float prev=peak;while(prev<p&&!peak.compare_exchange_weak(prev,p)){}
 }
} meterBank[10];
StripFx racks[5];
Pair stripsAudio[5][480];
StereoBlock mixed[5];
float masterSmooth[5]{};
Queue<StereoBlock,256> stereoFiles;
ma_device busDev[5],loopDev;
bool opened[5]{},hostBus[5]{},loopOpen=false;
struct Sink {
 int id=0;
 Queue<StereoBlock,32> fifo;
 StereoBlock cur;
 int index=0;
 Pair x,y;
 float phase=0;
 bool ready=false;
 unsigned seen=0;
 atomic<int> under{0},high{0},ppm{0},minimum{32};
 atomic<i64> cursor{0},frames{0},tick{0},lastWrite{0};
 void clear(){
  fifo.clear();index=cur.n;ready=false;phase=0;
 }
 void reset(int i){
  id=i;clear();seen=0;under=high=ppm=0;minimum=32;cursor=frames=tick=lastWrite=0;
 }
 bool take(Pair &v,unsigned gen){
  while(index>=cur.n||cur.generation!=gen){
   if(!fifo.get(cur))return false;
   index=0;
  }
  cursor=cur.pts+index;v=cur.data[index++];return true;
 }
 int render(float* out,int n,unsigned gen){
  if(seen!=gen){seen=gen;ready=false;phase=0;}
  int level=fifo.size();high=max(level,high.load());minimum=min(level,minimum.load());
  if(!ready){
   if(level<opt(Water,4))return 0;
   ready=take(x,gen)&&take(y,gen);phase=0;if(!ready)return 0;
  }
  int adjust=clamp((level-opt(Water,4)+1)*160,-800,800);ppm=adjust;
  for(int j=0;j<n;j++){
   while(phase>=1){x=y;if(!take(y,gen)){ready=false;under++;return j;}phase-=1;}
   auto v=sumPair(scale(x,1-phase),scale(y,phase));
   out[2*j]=v.l;out[2*j+1]=v.r;phase+=1+adjust*.000001f;
  }
  return n;
 }
} sinks[5];
atomic<bool> cutBus[5]{};
void silenceSend(){
 locked=true;forceWet=false;invalidateCheck();routingEpoch++;
 if(auto* m=hostout084::activeMap)for(int b=0;b<5;b++)m->bus[b].gate.store(0,memory_order_release);
}
// Independent of the lifetime of any device. Unlocking never republishes.
atomic<bool> emergencyLatched{false};
API void emergencySend(int stop){
 if(stop)emergencyLatched=true;
 silenceSend();
 if(!stop)emergencyLatched=false;
}
API void publish(int on){
 if(!on){if(!locked)silenceSend();return;}
 if(fx084::effectState084()<0||emergencyLatched||!active||fault||mute||sendOff||dryRisk||(ai&&ai->state!=3))return;
 forceWet=true;sendAfter=pts.load()+fx084::delay();routingEpoch++;locked=false;
}
API int matrixPlan(const int* ids,const wchar_t* music,const wchar_t* sound){
 if(active||!ids)return 0;
 for(int i=0;i<5;i++)busIDs[i]=ids[i];
 loopId=ids[5];exclusiveCable=ids[6]!=0;
 fileSources[0]=music?music:L"";fileSources[1]=sound?sound:L"";
 return 1;
}
API void matrixSet080(float* data){
 Matrix next;
 for(int i=0;i<10;i++)next.mono[i]=data[102+i]!=0;
 copy_n(data+112,3,next.tone);
 for(int i=0;i<5;i++)
  for(int k=0;k<stripSize;k++)next.strips[i][k]=data[i*stripSize+k];
 for(int i=0;i<5;i++){
  next.masters[i][0]=data[90+2*i];next.masters[i][1]=data[91+2*i];
  bool cut=next.masters[i][1]>0||next.masters[i][0]<=-60;
  if(cutBus[i].exchange(cut)!=cut){if(i>=3){routingEpoch++;invalidateCheck();}else listenEpoch++;}
 }
 next.recordTap=clamp(int(data[100]),0,9);next.listen=clamp(int(data[101]),0,2);
 if(active){if(!edits.put(next)){fault=5;silenceSend();}}
 else{matrix=next;edits.clear();}
}
bool sendBlocked(){
 return emergencyLatched||locked||dryRisk||sendOff||mute||!sendGain||fault||(ai&&ai->state!=3);
}
bool blocked(int b){
 return !active||fault||mute||cutBus[b]||(b>=3?sendBlocked():(!monitor||!listenGain));
}
void outputCallback(ma_device* d,void* raw,const void*,ma_uint32 count){
 float* dst=(float*)raw;
 fill_n(dst,2*count,0.f);
 auto& bus=*(Sink*)d->pUserData;
 bus.tick=GetTickCount64();int id=bus.id;
 unsigned gen=epochFor(id);
 if(blocked(id)){bus.lastWrite=0;bus.clear();meterBank[5+id].reset();if(id==0||id==3)meters[id==0?3:2].reset();return;}
 int n=bus.render(dst,count,gen);
 if(blocked(id)||gen!=epochFor(id)){fill_n(dst,2*count,0.f);bus.clear();return;}
 if(n){bus.frames+=n;bus.lastWrite=GetTickCount64();}
 for(unsigned i=0;i<count;){
  int len=min(480u,count-i);Pair block[480];float mid[480];
  for(int j=0;j<len;j++){
   block[j]={dst[2*(i+j)],dst[2*(i+j)+1]};mid[j]=.5f*(block[j].l+block[j].r);
  }
  meterBank[5+id].write(block,len);
  if(id==0||id==3)meters[id==0?3:2].push(mid,len);
  if(id==3)checkLoop.add(mid,len);
  i+=len;
 }
}
void resetRack(){
 for(auto& m:meterBank)m.reset();
 for(int i=0;i<5;i++){
  sinks[i].reset(i);masterSmooth[i]=0;
  racks[i].~StripFx();new(&racks[i]) StripFx();
 }
 auxFeed.reset();virtualEq=StereoEq{};loopFeed.reset();busError=-1;silenceSend();
}
void prepareVoice(float* data,int n){
 static unsigned previous=0;
 unsigned current=routingEpoch;
 if(previous!=current||mute){
  for(auto& rack:racks){rack.left.reset();rack.right.reset();}
  previous=current;
 }
 Matrix next;
 for(int i=0;i<64&&edits.get(next);i++){
  if(matrix.listen!=next.listen)listenEpoch++;
  for(int k=0;k<5;k++)if(matrix.strips[k][3]!=next.strips[k][3]||((int(matrix.strips[k][4])^int(next.strips[k][4]))&7))listenEpoch++;
  matrix=next;
 }
 auto micData=stripsAudio[0];
 for(int i=0;i<n;i++)micData[i]={data[i],data[i]};
 racks[0].process(micData,n,matrix.strips[0],true);
 for(int i=0;i<n;i++)data[i]=bound(micData[i].l);
 meterBank[0].write(micData,n);
}
#include "visual.hpp"
static void hostOutPut(int b,const StereoBlock& out,uint32_t generation){
 auto* map=hostout084::activeMap;if(!map)return;auto& bridge=map->bus[b];
 for(int at=0;at<out.n;){
  int n=min(240,out.n-at);
  host084::Block block{};
  block.header.version=host084::protocolVersion;block.header.streamId=b+1;block.header.generation=generation;
  block.header.seq=bridge.seq.fetch_add(1);block.header.qpc=GetTickCount64();
  block.header.rate=48000;block.header.frames=n;block.header.channels=2;block.header.format=1;
  block.header.sourceFrame=out.pts+at;
  for(int i=0;i<n;i++){block.samples[2*i]=out.data[at+i].l;block.samples[2*i+1]=out.data[at+i].r;}
  if(!bridge.ring.push(block))bridge.drops++;
  at+=n;
 }
}
static void hostOutMeter(int b,const StereoBlock& out){
 for(int at=0;at<out.n;){
  int len=min(480,out.n-at);Pair block[480];float mid[480];
  for(int i=0;i<len;i++){
   block[i]=out.data[at+i];mid[i]=.5f*(block[i].l+block[i].r);
  }
  meterBank[5+b].write(block,len);
  if(b==0||b==3)meters[b==0?3:2].push(mid,len);
  if(b==3)checkLoop.add(mid,len);
  at+=len;
 }
}
void distribute(const Packet& converted,bool silent,bool preview=false){
 int n=converted.n;
 i64 now=converted.pts;
 unsigned generation=routingEpoch,earGeneration=listenEpoch;
 auto voice=stripsAudio[1];
 for(int i=0;i<n;i++)voice[i]={converted.data[i],converted.data[i]};
 if(loopOpen)loopFeed.pull(stripsAudio[2],n,true);else fill_n(stripsAudio[2],n,Pair{});
 if(auxOpen)auxFeed.pull(stripsAudio[3],n,true);else players[0].feed.pull(stripsAudio[3],n,false);
 players[1].feed.pull(stripsAudio[4],n,false);
 virtualEq.process(stripsAudio[2],n,matrix.tone);
 bool solo=false;
 for(int k=0;k<5;k++){
  auto& v=matrix.strips[k];
  if(k==1&&!locked){
   i64 stamp=ai?ai->current.pts+ai->position-n:now-1156;
   if(stamp<sendAfter)fill_n(stripsAudio[k],n,Pair{});
  }
  if(matrix.mono[k])sumMono(stripsAudio[k],n);
  if(k)racks[k].process(stripsAudio[k],n,v,false);
  if(k==0){
   float balance=v[1]*.01f;
   for(int i=0;i<n;i++){
    stripsAudio[k][i].l*=min(1.f,1-balance);stripsAudio[k][i].r*=min(1.f,1+balance);
   }
  }
  if(mute||v[2]||(k==1&&(silent||knobs[EffectOff]||matrix.strips[0][2]||(ai&&ai->state!=3))))
   fill_n(stripsAudio[k],n,Pair{});
  if(mute||(k==1&&(silent||knobs[EffectOff]))){racks[k].left.reset();racks[k].right.reset();}
  if(k)meterBank[k].write(stripsAudio[k],n);
  if(v[3])solo=true;
 }
 i64 origin=ai?ai->current.pts+ai->position-n:now-1156;
 for(int b=0;b<5;b++){
  auto& out=mixed[b];out.pts=now;out.n=n;out.generation=b<3?earGeneration:generation;
  fill_n(out.data,n,Pair{});
  bool local=b<3;
  int audition=compareRaw?1:matrix.listen;
  for(int k=0;k<5;k++){
   // Mic PFL and all solos are physically restricted to monitor buses.
   if(!local&&(k==0||(k==3&&auxOpen)))continue;
   if(local&&audition){if(k!=audition-1)continue;}
   else if(local&&solo){if(!matrix.strips[k][3])continue;}
   else if(!(int(matrix.strips[k][4])&(1<<b)))continue;
   bool auditionWet=local&&k==1&&preview&&!silent&&!mute&&!matrix.strips[1][2]&&!knobs[EffectOff]&&(!ai||ai->state==3);
   const Pair* source=auditionWet?ear084.voice:stripsAudio[k];
   for(int i=0;i<n;i++)out.data[i]=sumPair(out.data[i],source[i]);
  }
  if(matrix.mono[b+5])sumMono(out.data,n);
  float target=dbamp(matrix.masters[b][0])*(local?listenGain.load():sendGain.load());
  if(cutBus[b]||mute)target=0;
  for(int i=0;i<n;i++){
   masterSmooth[b]+=(target-masterSmooth[b])*.004f;
   auto v=scale(out.data[i],target?masterSmooth[b]:0);
   out.data[i]={bound(v.l),bound(v.r)};
  }
  bool hostB=hostBus[b]&&hostout084::activeMap;
  bool allowed=!( !opened[b]||blocked(b)||(!local&&(origin<sendAfter||(!ai&&dspTransition))) );
  if(hostB){
   hostout084::activeMap->bus[b].gate.store(allowed?1:0,memory_order_release);
   hostout084::activeMap->bus[b].generation.store(generation,memory_order_release);
  }
  if(!allowed){
   if(hostB){meterBank[5+b].reset();if(b==0||b==3)meters[b==0?3:2].reset();}
   continue;
  }
  if(hostB)hostOutMeter(b,out);
  if(hostB)hostOutPut(b,out,generation);
  else if(!sinks[b].fifo.put(out)){
   gap=now;busError=b;fault=3;silenceSend();
  }
 }
 busy=1;
 if(recording){
  int s=matrix.recordTap;
  StereoBlock clip;clip.pts=now;clip.n=n;
  if(!mute)copy_n(s<5?stripsAudio[s]:mixed[s-5].data,n,clip.data);
  if(!stereoFiles.put(clip)){drops++;gap=now;}
 }
 busy=0;
}
API void matrixRead(double* view){
 for(int i=0;i<10;i++){
  view[2*i]=meterBank[i].rms;view[2*i+1]=meterBank[i].peak.exchange(0);
 }
 for(int i=0;i<5;i++){
  auto& s=sinks[i];auto* hb=(hostBus[i]&&hostout084::activeMap)?&hostout084::activeMap->bus[i]:nullptr;
  auto lw=hb?hb->lastWrite.load():s.lastWrite.load();
  view[20+i]=!opened[i]?0:blocked(i)?1:lw&&GetTickCount64()-lw<500?3:2;
  view[25+i]=hb?hb->under.load():s.under.load();
  view[30+i]=hb?hb->frames.load():s.frames.load();
 }
 view[35]=players[0].state;view[36]=players[1].state;
 view[37]=locked;view[38]=busError;view[39]=loopFeed.over;view[40]=loopFeed.under;
 view[41]=dryRisk;view[42]=loopOpen;
}
