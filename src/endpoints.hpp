#pragma once
// Only the GUI control thread opens and releases devices. No automatic fallback to default endpoints.
API int beginCheck(){
 if(!active||!opened[3]||blocked(3)||busIDs[3]<0||!cableDevice(outs[busIDs[3]].name))return 0;
 if(cap084::startCheckHost()){checkLoop.beginHost();return 1;}
 for(unsigned i=0;i<ni;i++)if(nameHas(ins[i].name,"CABLE Output")){
  checkLoop.begin(&ctx,ins[i].id);return 1;
 }
 return 0;
}
API void halt(){
 active=false;silenceSend();
 cap084::stopCaptureHost();
 if(m)ma_device_uninit(&mic);
 audition084(nullptr);scope084.stop();
 m=false;
 for(int b=0;b<5;b++)if(opened[b]){
  if(!hostBus[b])ma_device_uninit(&busDev[b]);
  opened[b]=false;
 }
 for(int b=0;b<5;b++)hostBus[b]=false;
 if(loopOpen&&!hostLoop)ma_device_uninit(&loopDev);
 loopOpen=false;hostLoop=false;
 if(auxOpen&&!hostAux)ma_device_uninit(&auxDev);auxOpen=false;hostAux=false;
 checkLoop.stop();finish();
 for(auto& p:players)p.close();
 fx084::close();
 destroy90(match90);match90=nullptr;
 delete ai;ai=nullptr;delete dsp;dsp=nullptr;
 publishIndex=-1;
}
API int scan(){
 if(active)return -1;
 if(!init){ma_backend backend=ma_backend_wasapi;if(ma_context_init(&backend,1,nullptr,&ctx)!=MA_SUCCESS)return -1;init=true;}
 ni=no=0;return ma_context_get_devices(&ctx,&outs,&no,&ins,&ni);
}
API int endpoint(int input,unsigned i,wchar_t* buf,int id){
 if(!buf)return 0;
 if(i>=(input?ni:no))return 0;auto& info=input?ins[i]:outs[i];
 if(id)lstrcpynW(buf,info.id.wasapi,512);else MultiByteToWideChar(CP_UTF8,0,info.name,-1,buf,512);
 return 1;
}
bool initPort(ma_device& d,int device,int bus){
 bool out=bus>=0,loop=bus==-2;
 auto cfg=ma_device_config_init(out?ma_device_type_playback:loop?ma_device_type_loopback:ma_device_type_capture);
 cfg.sampleRate=48000;cfg.periodSizeInFrames=240;cfg.periods=3;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 cfg.notificationCallback=notifyDevice;
 if(out){
  cfg.playback.pDeviceID=&outs[device].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=2;
  if(bus>=3&&exclusiveCable&&cableDevice(outs[device].name)){
   cfg.playback.shareMode=ma_share_mode_exclusive;cfg.wasapi.noAutoConvertSRC=MA_TRUE;
  }
  cfg.dataCallback=outputCallback;cfg.pUserData=&sinks[bus];
 }else{
  cfg.capture.pDeviceID=loop?&outs[device].id:&ins[device].id;
  cfg.capture.channels=bus==-1?1:2;cfg.capture.format=ma_format_f32;
  if(bus==-1&&micExclusive)cfg.capture.shareMode=ma_share_mode_exclusive;
  cfg.dataCallback=bus==-1?callback:captureLoop;
  if(bus==-3)cfg.pUserData=&auxFeed;
 }
 if(openStream90(&ctx,cfg,&d,opt(Water,4))==MA_SUCCESS)return true;
 if(!out||cfg.playback.shareMode!=ma_share_mode_exclusive)return false;
 cfg.playback.shareMode=ma_share_mode_shared;cfg.wasapi.noAutoConvertSRC=MA_FALSE;
 return openStream90(&ctx,cfg,&d,opt(Water,4))==MA_SUCCESS;
}
bool unsafeVoice(Params* p){
 return !isfinite(p->wet)||!isfinite(p->pitch)||!isfinite(p->formant)||p->wet<.9999f||(abs(p->pitch)<.05f&&abs(p->formant)<.05f);
}
int startImpl(int input,int head,int virt,Params* par,const wchar_t* runtime,const wchar_t* dir,const float* profile){
 halt();for(auto& sample:histogram)sample=0;
 bool hostCapture=cap084::captureHostEnabled();
 bool hostOutput=hostCapture&&hostout084::outputHostEnabled();
 fault=0;pts=0;gap=-1;overloads=drops=0;mute=monitor=compareRaw=0;peakIn=peakOut=cost=0;diskError=0;
 channel=Channel{};inputFollower=0;sendAfter=0;lastTick=0;recFrames=0;
 for(auto& meter:meters)meter.reset();
 preNow=preGain;resetRack();
 dryRisk=profile||(!dir&&unsafeVoice(par));
 busIDs[0]=head;busIDs[3]=virt;
 if(unsigned(input)>=ni||virtualDevice(ins[input].name))return 1;
 if(auxId>=0&&(unsigned(auxId)>=ni||auxId==input||virtualDevice(ins[auxId].name)))return 15;
 if(virtualId>=0&&(unsigned(virtualId)>=ni||!virtualDevice(ins[virtualId].name)||loopId>=0))return 6;
 if(loopId>=0&&(unsigned(loopId)>=no||virtualDevice(outs[loopId].name)))return 6;
 for(int b=0;b<5;b++){
  int id=busIDs[b];if(id<0)continue;
  if(unsigned(id)>=no||id==loopId||(b>=3)!=virtualDevice(outs[id].name))return 10+b;
  if(b>=3&&virtualId>=0&&nameHas(ins[virtualId].name,"Voicemeeter")==nameHas(outs[id].name,"Voicemeeter"))return 6;
  for(int a=0;a<b;a++)if(id==busIDs[a])return 10+b;
 }
 publishIndex=virt;
 try{
  if(!fx084::open()){halt();return 21;}
  if(dir)ai=new AiWorker(runtime,dir);
  else if(profile){
   if(matrix.strips[0][0]==0&&!matrix.strips[0][2])racks[0].gain=1;
   match90=create90(profile);
   if(!match90){halt();return 90;}
   dryRisk=!safe90(match90);
  }
  else{dsp=new DSP;dsp->v=dsp->target=*par;}
  for(int i=0;i<2;i++)if(!players[i].open(fileSources[i])){halt();return 7+i;}
 }catch(...){halt();return 5;}
 if(!hostCapture&&!(m=initPort(mic,input,-1))){halt();return 1;}
 if(!hostCapture){
  if(auxId>=0&&!(auxOpen=initPort(auxDev,auxId,-3))){halt();return 15;}
  if(virtualId>=0&&!(loopOpen=initPort(loopDev,virtualId,-4))){halt();return 6;}
  if(loopId>=0&&!(loopOpen=initPort(loopDev,loopId,-2))){halt();return 6;}
 }
 for(int b=0;b<5;b++)if(busIDs[b]>=0&&!hostOutput&&!(opened[b]=initPort(busDev[b],busIDs[b],b))){halt();return 10+b;}
 openedAt=GetTickCount64();active=true;
 for(int b=0;b<5;b++)if(opened[b]&&!hostOutput&&ma_device_start(&busDev[b])){halt();return 10+b;}
 if(auxOpen&&ma_device_start(&auxDev)){halt();return 4;}
 if(loopOpen&&ma_device_start(&loopDev)){halt();return 4;}
 if(hostCapture){
  int loopKind=0;const wchar_t* loopText=L"";
  if(virtualId>=0){loopKind=1;loopText=ins[virtualId].id.wasapi;}
  else if(loopId>=0){loopKind=2;loopText=outs[loopId].id.wasapi;}
  const wchar_t* auxText=auxId>=0?ins[auxId].id.wasapi:L"";
  hostout084::OutputHostConfig outCfg{};
  if(hostOutput)for(int b=0;b<5;b++)if(busIDs[b]>=0){
   auto& c=outCfg.cfg[b];c.present=1;c.water=opt(Water,4);lstrcpynW(c.id,outs[busIDs[b]].id.wasapi,512);
   c.exclusive=(b>=3&&exclusiveCable&&cableDevice(outs[busIDs[b]].name))?1:0;
  }
  if(!cap084::startCaptureHost(ins[input].id.wasapi,micExclusive,auxText,loopKind,loopText,outCfg)){halt();return 1;}
  auxOpen=auxId>=0;loopOpen=virtualId>=0||loopId>=0;
  hostAux=auxOpen;hostLoop=loopOpen;
  if(hostOutput)for(int b=0;b<5;b++)if(busIDs[b]>=0){opened[b]=true;hostBus[b]=true;}
 }else if(ma_device_start(&mic)){halt();return 4;}
 return 0;
}
API int startEngine(int i,int h,int v,Params* par,const wchar_t* runtime,const wchar_t* dir){
 return startImpl(i,h,v,par,runtime,dir,nullptr);
}
API int start90(int i,int h,int v,const float* profile){
 if(!profile){silenceSend();return 90;}
 return startImpl(i,h,v,nullptr,nullptr,nullptr,profile);
}
API int start(int i,int h,int v,Params* par){return startEngine(i,h,v,par,nullptr,nullptr);}
API int changeChecked(Params* par,int muted,int listen,int raw){
 if(!par)return 0;
 if(muted!=mute||listen!=monitor||raw!=compareRaw)listenEpoch++;
 mute=muted;monitor=listen;compareRaw=raw;
 if(muted)silenceSend();
 if(dsp){
  dryRisk=unsafeVoice(par);
  if(dryRisk)silenceSend();
  if(!dsp->commands.put(*par)){fault=5;return 0;}
 }
 return 1;
}
API void change(Params* par,int muted,int listen,int raw){changeChecked(par,muted,listen,raw);}
API int routeState(double* data){
 if(!data)return 0;
 const i64 now=GetTickCount64();
 int mask=0;
 auto measure=[&](int i,i64 frames,i64 tick){
  data[i]=frames;data[i+3]=tick?max<i64>(0,now-tick):-1;
  if(frames>0)mask|=1<<i;
 };
 hostout084::ActiveMapGuard mapGuard;
 auto* map=mapGuard.p;
 bool h3=opened[3]&&hostBus[3]&&map;
 bool h0=opened[0]&&hostBus[0]&&map;
 measure(0,active?pts.load():0,active?lastTick.load():0);
 measure(1,opened[3]?(h3?map->bus[3].frames.load():sinks[3].frames.load()):0,
  opened[3]?(h3?map->bus[3].lastWrite.load():sinks[3].lastWrite.load()):0);
 measure(2,opened[0]?(h0?map->bus[0].frames.load():sinks[0].frames.load()):0,
  opened[0]?(h0?map->bus[0].lastWrite.load():sinks[0].lastWrite.load()):0);
 if(opened[3]){
  mask|=16;
  bool exclusive=h3?map->cfg[3].exclusive!=0:busDev[3].playback.shareMode==ma_share_mode_exclusive;
  if(exclusive)mask|=8;
 }
 if(opened[0])mask|=32;
 return mask;
}
API void stats(double* a){
 if(!a)return;
 hostout084::ActiveMapGuard mapGuard;
 auto* map=mapGuard.p;
 if(active&&!fault){
  const i64 now=GetTickCount64();
  auto stale=[&](i64 tick){return now-(tick?tick:openedAt)>1800;};
  if(stale(lastTick))fault=pts?1:9;
  if(map)for(int b=0;b<5;b++)if(opened[b]&&hostBus[b]&&stale((i64)map->bus[b].tick.load())){busError=b;fault=b>=3?10:11;break;}
  for(int b=0;b<5;b++)if(opened[b]&&!(hostBus[b]&&map)&&stale(sinks[b].tick)){
   busError=b;fault=b>=3?10:11;break;
  }
 }
 uint64_t sum=0;for(auto& sample:histogram)sum+=sample.load();
 uint64_t cum=0;a[22]=a[23]=sum?0.01:0.0;
 for(int i=0;i<=200&&sum;i++){
  cum+=histogram[i].load();
  if(cum*2<sum)a[22]=(i+1)*.01;
  if(cum*100<sum*95)a[23]=(i+1)*.01;
 }
 uint64_t hostDrops=0;if(map)for(int b=0;b<5;b++)if(hostBus[b])hostDrops+=map->bus[b].drops.load();
 a[0]=peakIn;a[1]=peakOut;a[2]=cost;a[3]=pts;a[4]=fault;a[5]=double(drops.load())+double(hostDrops);a[6]=gap;a[7]=recFrames;a[8]=diskError;a[9]=overloads;
 int j=10;for(int b:{0,3}){
  auto& o=sinks[b];
  if(hostBus[b]&&map){auto& hb=map->bus[b];a[j]=hb.under.load();a[j+1]=hb.ring.size();a[j+2]=0;a[j+3]=double(hb.ppm.load());a[j+4]=0;a[j+5]=(double)hb.frames.load();}
  else if(opened[b]){a[j]=o.under;a[j+1]=o.fifo.size();a[j+2]=o.high;a[j+3]=o.ppm;a[j+4]=o.minimum;a[j+5]=o.cursor;}
  j+=6;
 }
}
