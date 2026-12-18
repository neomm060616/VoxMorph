#pragma once
#include <mutex>
// One producer and one consumer per source. File decoding stays on its worker.
struct StereoBlock {
 i64 pts=0;
 int n=0;
 unsigned generation=0;
 Pair data[480]{};
};
struct Feed {
 Queue<StereoBlock,32> fifo;
 StereoBlock cur{};
 int at=0;
 unsigned epoch=0;
 atomic<int> over{0},under{0};
 atomic<unsigned> request{0};
 atomic<bool> play{false};
 std::mutex stateLock;
 float clock=0;
 Pair prior{},next{};
 bool primed=false;
 void reset(){
  fifo.clear();at=cur.n=0;epoch=request=0;over=under=0;play=false;primed=false;clock=0;
 }
 bool take(Pair& sample,unsigned gen){
  if(at>=cur.n||cur.generation!=gen){
   do{if(!fifo.get(cur))return false;}while(cur.generation!=gen);
   at=0;
  }
  sample=cur.data[at++];return true;
 }
 void pull(Pair* target,int n,bool live){
  fill_n(target,n,Pair{});
  unsigned gen=request;
  if(gen!=epoch){at=cur.n;epoch=gen;primed=false;}
  if(!live&&!play)return;
  if(!live){
   for(int j=0;j<n;j++)if(!take(target[j],gen)){under++;break;}
   return;
  }
  int depth=fifo.size();
  if(!primed){
   if(depth<3||!take(prior,0)||!take(next,0))return;
   clock=0;primed=true;
  }
  float speed=1+clamp((depth-4)*.00010f,-.001f,.001f);
  for(int j=0;j<n;j++){
   while(clock>=1){
    prior=next;if(!take(next,0)){primed=false;under++;return;}
    clock-=1;
   }
   target[j]=sumPair(scale(prior,1-clock),scale(next,clock));clock+=speed;
  }
 }
} loopFeed,auxFeed;
struct Player {
 Feed feed;
 ma_decoder decoder{};
 thread worker;
 atomic<bool> done{false},repeat{false};
 atomic<int> state{0}; // 0 absent, 1 ready, 2 playing, 3 eof, 4 error, 5 draining
 bool loaded=false;
 bool open(const wstring& path){
  feed.reset();done=false;state=0;
  if(path.empty())return true;
  auto cfg=ma_decoder_config_init(ma_format_f32,2,48000);
  if(ma_decoder_init_file_w(path.c_str(),&cfg,&decoder)!=MA_SUCCESS)return false;
  loaded=true;state=1;
  try{worker=thread([this]{
   unsigned current=0;bool eof=false;
   while(!done){
    unsigned requested=feed.request;
    if(requested!=current){
     current=requested;eof=false;
     if(ma_decoder_seek_to_pcm_frame(&decoder,0)!=MA_SUCCESS){
      lock_guard<mutex> lock(feed.stateLock);
      if(feed.request==current){state=4;feed.play=false;}
      continue;
     }
    }
    if(!feed.play||feed.fifo.size()>=12){Sleep(5);continue;}
    if(eof){
     if(!feed.fifo.size()){
      lock_guard<mutex> lock(feed.stateLock);
      if(feed.play)state=3;
     }
     Sleep(5);continue;
    }
    StereoBlock b;ma_uint64 n=0;
    auto code=ma_decoder_read_pcm_frames(&decoder,b.data,480,&n);
    if(code!=MA_SUCCESS&&code!=MA_AT_END){
     lock_guard<mutex> lock(feed.stateLock);
     if(feed.request==current){state=4;feed.play=false;}
     continue;
    }
    if(n){
     for(unsigned i=0;i<n;i++)b.data[i]={bound(b.data[i].l),bound(b.data[i].r)};
     b.n=int(n);b.generation=current;
     if(!feed.fifo.put(b))feed.over++;
     lock_guard<mutex> lock(feed.stateLock);
     if(feed.play&&feed.request==current)state=2;
    }else if(repeat&&ma_decoder_seek_to_pcm_frame(&decoder,0)==MA_SUCCESS){Sleep(1);}
    else{
     eof=true;
     lock_guard<mutex> lock(feed.stateLock);
     if(feed.play)state=5;
    }
   }
  });}catch(...){return false;}
  return true;
 }
 void close(){
  done=true;if(worker.joinable())worker.join();
  if(loaded)ma_decoder_uninit(&decoder);
  loaded=false;state=0;feed.reset();
 }
} players[2];
API void transport(int index,int command,int repeat){
 if(index<0||index>1)return;
 auto& p=players[index];if(!p.loaded)return;
 lock_guard<mutex> lock(p.feed.stateLock);
 p.repeat=repeat!=0;
 if(command==0){p.feed.play=false;p.state=1;}
 else if(command==1||command==2){
  if(command==2||p.state>=3)p.feed.request++;
  p.feed.play=true;
 }
}
void captureLoop(ma_device* d,void*,const void* input,ma_uint32 frames){
 if(!active||fault||!input)return;
 auto data=(const float*)input;
 while(frames){
  StereoBlock b;b.n=min(480u,frames);
  for(int j=0;j<b.n;j++)b.data[j]={bound(data[2*j]),bound(data[2*j+1])};
  auto& feed=d->pUserData?auxFeed:loopFeed;
  if(!feed.fifo.put(b))feed.over++;
  frames-=b.n;data+=2*b.n;
 }
}
