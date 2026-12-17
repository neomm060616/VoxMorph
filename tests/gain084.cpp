#define NOMINMAX
#include <windows.h>
#include <pluginterfaces/vst/ivstaudioprocessor.h>
#include <cmath>
#include <pluginterfaces/base/ibstream.h>
using namespace Steinberg;
using namespace Steinberg::Vst;
#define OK return kResultOk
struct Gain final: IComponent,IAudioProcessor {
 int frames=0,channels=1;float factor=.5f;
 wchar_t mode[32]={};
 tresult queryInterface(const TUID id,void** ptr)override{
  if(!memcmp(id,IAudioProcessor_iid,16))*ptr=static_cast<IAudioProcessor*>(this);
  else if(!memcmp(id,IComponent_iid,16)||!memcmp(id,FUnknown_iid,16))*ptr=static_cast<IComponent*>(this);
  else{*ptr=nullptr;return kNoInterface;}
  OK;
 }
 uint32 addRef()override{return 1;}
 uint32 release()override{return 1;}
 tresult initialize(FUnknown*)override{GetEnvironmentVariableW(L"VM_EFFECT_TEST",mode,32);OK;}
 tresult terminate()override{OK;}
 tresult getControllerClassId(TUID)override{return kResultFalse;}
 tresult setIoMode(IoMode)override{OK;}
 int32 getBusCount(MediaType type,BusDirection)override{return type==kAudio?1:0;}
 tresult getBusInfo(MediaType,BusDirection,int32,BusInfo& b)override{b.channelCount=channels;OK;}
 tresult getRoutingInfo(RoutingInfo&,RoutingInfo&)override{return kNotImplemented;}
 tresult activateBus(MediaType,BusDirection,int32,TBool)override{OK;}
 tresult setActive(TBool)override{OK;}
 tresult setState(IBStream* stream)override{
  float next;if(stream->read(&next,4)!=kResultOk||!std::isfinite(next)||next<0||next>1)return kResultFalse;
  factor=next;OK;
 }
 tresult getState(IBStream* stream)override{return stream->write(&factor,4);}
 tresult setBusArrangements(SpeakerArrangement* in,int32,SpeakerArrangement*,int32)override{
  channels=*in==SpeakerArr::kStereo?2:1;
  if(channels==1&&!wcscmp(mode,L"stereo"))return kResultFalse;OK;
 }
 tresult getBusArrangement(BusDirection,int32,SpeakerArrangement& a)override{a=channels==1?SpeakerArr::kMono:SpeakerArr::kStereo;OK;}
 tresult canProcessSampleSize(int32 n)override{return n==kSample32?kResultOk:kResultFalse;}
 uint32 getLatencySamples()override{return 0;}
 tresult setupProcessing(ProcessSetup& s)override{return s.sampleRate==48000&&s.processMode==kRealtime?kResultOk:kResultFalse;}
 tresult setProcessing(TBool)override{OK;}
 tresult process(ProcessData& d)override{
  if(d.inputs->numChannels!=channels||d.outputs->numChannels!=channels)return kResultFalse;
  if(++frames==20){
   if(!wcscmp(mode,L"crash"))TerminateProcess(GetCurrentProcess(),73);
   if(!wcscmp(mode,L"hang"))Sleep(INFINITE);
   if(!wcscmp(mode,L"nan")){d.outputs->channelBuffers32[0][0]=NAN;OK;}
  }
  for(int c=0;c<channels;c++)for(int i=0;i<d.numSamples;i++)
   d.outputs->channelBuffers32[c][i]=d.inputs->channelBuffers32[c][i]*(c?.25f:factor);
  OK;
 }
 uint32 getTailSamples()override{return 0;}
} gain;
struct Factory final:IPluginFactory{
 tresult queryInterface(const TUID,void**)override{return kNoInterface;}
 uint32 addRef()override{return 1;}
 uint32 release()override{return 1;}
 tresult getFactoryInfo(PFactoryInfo*)override{return kNotImplemented;}
 int32 countClasses()override{return 1;}
 tresult getClassInfo(int32,PClassInfo* p)override{
  p->cid[0]=23;strcpy(p->category,kVstAudioEffectClass);strcpy(p->name,"VoxMorph gain fixture");OK;
 }
 tresult createInstance(FIDString cid,FIDString iid,void** ptr)override{
  if(cid[0]!=23)return kResultFalse;return gain.queryInterface(iid,ptr);
 }
} factory;
extern "C" __declspec(dllexport) IPluginFactory* GetPluginFactory(){return &factory;}
