// No WASAPI endpoints. Exercise the production packet queue and isolated RVC at 48 kHz.
#include "../src/audio.cpp"
#include <iostream>
#include <memory>
int wmain(int argc,wchar_t** argv){
 if(argc!=3)return 1;
 int seconds=_wtoi(argv[2]);if(seconds<10||seconds>28800)return 1;
 wstring dir=argv[1];
 knobs[Backend]=0;knobs[Threads]=6;knobs[Context]=605;knobs[Reserve]=80;
 gateDb=-65;useReference=false;
 auto worker=make_unique<AiWorker>(dir+L"\\onnxruntime.dll",dir);
 for(int i=0;i<6000&&worker->state==1&&!fault;i++)Sleep(10);
 if(fault||worker->state!=2||!worker->gpu||!worker->processId){cerr<<"startup fault "<<fault.load()<<endl;return 2;}
 HANDLE child=OpenProcess(SYNCHRONIZE,FALSE,worker->processId);
 if(!child)return 3;
 using Clock=chrono::steady_clock;
 vector<float> times;int observed=0,late=0,skipped=0;float peak=0;double worst=0;
 cout<<"BENCH synthetic RVC GPU reserve=80ms hop="<<worker->hop<<" seconds="<<seconds<<endl;
 timeBeginPeriod(1);
 auto start=Clock::now();
 for(int j=0;j<seconds*100;j++){
  float input[480],output[480];
  for(int i=0;i<480;i++)input[i]=.18*sin(.031*(j*480+i))+.05*sin(.062*(j*480+i));
  auto due=start+chrono::milliseconds(10*j);
  while(Clock::now()<due)Sleep(1);
  double slip=chrono::duration<double,milli>(Clock::now()-due).count();
  worst=max(worst,slip);late+=slip>=10;
  if(fault||!worker->process({480LL*j,480,input,output})){
   cerr<<"FAIL block="<<j<<" fault="<<fault.load()<<" stalled="<<worker->stalled<<endl;return 4;
  }
  for(float v:output){if(!isfinite(v))return 5;peak=max(peak,abs(v));}
  int runs=worker->runs;
  if(runs!=observed){skipped+=runs-observed-1;times.push_back(worker->lastMs);observed=runs;}
  if((j+1)%6000==0||j+1==seconds*100){
   auto sorted=times;sort(sorted.begin(),sorted.end());
   if(sorted.empty()||peak<.0001||worker->state!=3)return 6;
   cout<<"BENCH t="<<(j+1)/100<<"s runs="<<runs<<" sampled_ms_p50="<<sorted[sorted.size()/2]
       <<" p95="<<sorted[sorted.size()*95/100]<<" missed_timings="<<skipped<<" peak="<<peak
       <<" stalled_samples="<<worker->stalled<<" late_ticks="<<late<<" max_late_ms="<<worst<<" fault="<<fault.load()<<endl;
  }
 }
 while(Clock::now()<start+chrono::seconds(seconds))Sleep(1);timeEndPeriod(1);
 bool clean=!worker->stalled&&!fault;
 worker.reset();
 bool exited=WaitForSingleObject(child,3000)==WAIT_OBJECT_0;CloseHandle(child);
 if(!exited||!clean||fault)return 7;
 cout<<"BENCH synthetic RVC GPU "<<seconds<<"s no FIFO starvation, child exited, no endpoints"<<endl;
 return 0;
}
