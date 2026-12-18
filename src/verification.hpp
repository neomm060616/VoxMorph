#pragma once
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <mferror.h>
// Windows Media Foundation decodes AAC/M4A directly to RAM. No source mirror or temp WAV.
API int decodeM4a(const wchar_t* name,float* data,int maxFrames,int* rate){
 if(!name||!data||maxFrames<1||!rate||active)return -1;
 if(FAILED(MFStartup(MF_VERSION,MFSTARTUP_LITE)))return -1;
 struct Shutdown{~Shutdown(){MFShutdown();}} shutdown;
 SessionPtr<IMFSourceReader> reader;
 if(FAILED(MFCreateSourceReaderFromURL(name,nullptr,&reader.p)))return -1;
 const DWORD stream=MF_SOURCE_READER_FIRST_AUDIO_STREAM;
 SessionPtr<IMFMediaType> format;
 if(FAILED(MFCreateMediaType(&format.p)))return -1;
 format.p->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Audio);
 format.p->SetGUID(MF_MT_SUBTYPE,MFAudioFormat_Float);
 if(FAILED(reader.p->SetCurrentMediaType(stream,nullptr,format.p)))return -1;
 SessionPtr<IMFMediaType> real;UINT32 hz=0,ch=0;
 if(FAILED(reader.p->GetCurrentMediaType(stream,&real.p))||
    FAILED(real.p->GetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND,&hz))||
    FAILED(real.p->GetUINT32(MF_MT_AUDIO_NUM_CHANNELS,&ch))||
    hz<8000||hz>192000||ch<1||ch>8)return -1;
 *rate=hz;vector<float> mono;
 for(;;){
  DWORD flags=0;SessionPtr<IMFSample> sample;
  if(FAILED(reader.p->ReadSample(stream,0,nullptr,&flags,nullptr,&sample.p))||
     flags&(MF_SOURCE_READERF_ERROR|MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED))return -1;
  if(flags&MF_SOURCE_READERF_ENDOFSTREAM)break;
  if(!sample.p)continue;
  SessionPtr<IMFMediaBuffer> buf;BYTE* p=nullptr;DWORD len=0;
  if(FAILED(sample.p->ConvertToContiguousBuffer(&buf.p))||FAILED(buf.p->Lock(&p,nullptr,&len)))return -1;
  auto pcm=(float*)p;
  for(unsigned j=0;j+ch<=len/sizeof(float);j+=ch){
   float x=0;for(unsigned k=0;k<ch;k++)x+=pcm[j+k]/ch;
   if(!isfinite(x)){buf.p->Unlock();return -1;}
   mono.push_back(x);
  }
  buf.p->Unlock();
  if(mono.size()*48000ull>=uint64_t(maxFrames)*hz)break;
 }
 if(mono.empty())return -1;
 ma_uint64 converted=ma_convert_frames(data,maxFrames,ma_format_f32,1,48000,mono.data(),mono.size(),ma_format_f32,1,hz);
 if(!converted)return -1;
 if(converted>ma_uint64(maxFrames))converted=maxFrames;
 return int(converted);
}
// Explicit short output-only probe. No physical microphone or default endpoint is opened.
struct PlaybackCheck {
 const float* sample;int length,pos=0;
 LoopCheck* check;
 static void play(ma_device* d,void* raw,const void*,ma_uint32 n){
  auto self=(PlaybackCheck*)d->pUserData;float* dst=(float*)raw;
  fill_n(dst,n,0.f);
  int len=min((int)n,self->length-self->pos);
  if(len>0){copy_n(self->sample+self->pos,len,dst);self->pos+=len;}
  self->check->add(dst,n);
 }
};
atomic<bool> abortProbe{false};
API void cancelProbe(){abortProbe=true;}
API int checkGenerated(int out,int in,const float* sample,int length,float* score){
 if(active||!init||!score||!sample||length<4800||unsigned(out)>=no||unsigned(in)>=ni||
    !cableDevice(outs[out].name)||!nameHas(ins[in].name,"CABLE Output"))return -1;
 *score=0;abortProbe=false;
 // Prefer a voiced window even when a file starts with a pause.
 double best=0;int at=0;
 for(int i=0;i+2400<=length;i+=2400){
  double power=0;for(int j=0;j<2400;j++)power+=sample[i+j]*sample[i+j];
  if(power>best){best=power;at=i;}
 }
 if(best<.0001)return -2;
 int start=max(0,at-48000);
 auto probe=make_unique<LoopCheck>();probe->fileMode=true;
 PlaybackCheck source{sample+start,min(length-start,48000*3),0,probe.get()};
 auto cfg=ma_device_config_init(ma_device_type_playback);
 cfg.playback.pDeviceID=&outs[out].id;cfg.playback.format=ma_format_f32;cfg.playback.channels=1;
 cfg.sampleRate=48000;cfg.wasapi.noAutoStreamRouting=MA_TRUE;
 cfg.dataCallback=PlaybackCheck::play;cfg.pUserData=&source;ma_device dev{};
 if(ma_device_init(&ctx,&cfg,&dev)!=MA_SUCCESS)return -3;
 probe->begin(&ctx,ins[in].id);
 for(int i=0;i<200&&!abortProbe&&!probe->collecting&&probe->status==1;i++)Sleep(5);
 if(!probe->collecting||abortProbe||ma_device_start(&dev)!=MA_SUCCESS){
  ma_device_uninit(&dev);probe->stop();return -4;
 }
 for(int i=0;i<550&&!abortProbe&&probe->status==1;i++)Sleep(10);
 ma_device_uninit(&dev);
 int result=probe->status;*score=probe->similarity;probe->stop();
 return abortProbe?0:result==2?2:-5;
}
