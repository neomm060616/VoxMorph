#include "../src/audio.cpp"
#include <cassert>
#include <iostream>
int wmain(int argc,wchar_t** argv){
 if(argc!=2)return 1;
 wstring dir=argv[1],runtime=dir+L"\\onnxruntime.dll";
 knobs[Backend]=1;knobs[Threads]=2;knobs[Context]=605;knobs[Flow]=2;
 identityVector[0]=1;gateDb=-65;
 atomic<bool> quit{false};
 try{
  for(int mode=0;mode<4;mode++){
   useReference=mode==1;
   knobs[Threads]=mode==3?6:2;
   knobs[Backend]=mode==2?0:1;
   isolated084::Bridge session(quit);session.start(runtime,dir);
   assert(!vc::runtimeHandle);
   int n=session.hop;
   vector<float> input(n),output(n);float peak=0;
   vector<float> elapsed;
   for(int j=0;j<12;j++){
    for(int i=0;i<n;i++)input[i]=.25f*sin(.026f*(i+n*j))+.08f*sin(.052f*(i+n*j));
    auto begin=chrono::steady_clock::now();
    session.convert(input.data(),output.data());
    elapsed.push_back(chrono::duration<float,milli>(chrono::steady_clock::now()-begin).count());
    for(float v:output){assert(isfinite(v));peak=max(peak,abs(v));}
   }
   assert(peak>.0001f);
   sort(elapsed.begin(),elapsed.end());
   cout<<(useReference?"MeanVC2":"RVC")<<" "<<(session.gpu?"GPU":"CPU")<<" threads "<<knobs[Threads].load()<<" hop "<<n<<" samples; 12 synthetic blocks, worker+IPC p50/p95 "<<elapsed[5]<<"/"<<elapsed[11]<<" ms, peak "<<peak<<endl;
   if(mode==0){
    assert(TerminateProcess(session.process.h,7));WaitForSingleObject(session.process.h,2000);
    bool rejected=false;try{session.convert(input.data(),output.data());}catch(isolated084::Failure ex){rejected=ex.code==7;}
    assert(rejected);cout<<"PASS exited child result rejected"<<endl;
   }
  }
  useReference=false;knobs[Backend]=1;
  {isolated084::Bridge bad(quit);bool refused=false;
   try{bad.start(runtime,dir+L"\\missing-test-model");}catch(isolated084::Failure){refused=true;}
   assert(refused);cout<<"PASS missing model rejected"<<endl;
  }
  knobs[Backend]=0;knobs[Threads]=6;
  {AiWorker worker(runtime,dir);
   for(int j=0;j<6000&&worker.state==1&&!fault;j++)Sleep(10);
   assert(worker.state==2&&!fault&&worker.processId&&worker.processId!=GetCurrentProcessId());
   float in[480]{},out[480]{};float peak=0;
   for(int j=0;j<140&&!fault;j++){
    for(int i=0;i<480;i++)in[i]=.18f*sin(.031f*(480*j+i));
    assert(worker.process({480*j,480,in,out}));
    for(float v:out)peak=max(peak,abs(v));
    Sleep(10);
   }
   assert(worker.state==3&&!fault&&peak>.0001);
   cout<<"PASS packet queue, prefill, live state, output. No audio endpoints."<<endl;
   // Stop producer so an empty FIFO and late packet are deterministic.
   worker.quit=true;worker.worker.join();
   worker.output.clear();worker.position=worker.current.n;
   active=true;ai=&worker;publish(1);assert(!locked);
   assert(worker.process({80000,480,in,out})&&worker.state==2&&locked);
   assert(all_of(out,out+480,[](float x){return x==0;}));
   Packet z{};z.pts=70000;z.n=480;fill_n(z.data,480,.3f);
   assert(worker.output.put(z));assert(worker.process({80480,480,in,out}));
   assert(worker.state==2&&locked&&out[0]==0);
   z.pts=81000;assert(worker.output.put(z));
   assert(worker.process({80960,480,in,out})&&worker.state==3&&locked&&out[0]>.2f);
   ai=nullptr;active=false;
   cout<<"PASS starvation revokes send, stale output rejected, no automatic republish"<<endl;
  }
 }catch(isolated084::Failure ex){cerr<<"bridge failure "<<ex.code<<endl;return 2;}
 return 0;
}
