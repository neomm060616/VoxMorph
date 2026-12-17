#pragma once
// Worker-only VST3 state stream. The control thread owns each transfer.
constexpr int maxState084=2*1024*1024;
struct StateStream084 final:IBStream {
 uint32 addRef()override{return 1;}
 uint32 release()override{return 1;}
 tresult queryInterface(const TUID id,void** p)override{
  if(!p)return kInvalidArgument;
  *p=nullptr;
  if(memcmp(id,IBStream_iid,16)&&memcmp(id,FUnknown_iid,16))return kNoInterface;
  *p=static_cast<IBStream*>(this);return kResultOk;
 }
 vector<unsigned char> data;
 int pos=0;bool failed=false;
 tresult read(void* dst,int32 n,int32* actual)override{
  if(actual)*actual=0;
  if(!dst||n<0)return kInvalidArgument;
  int take=min(n,max(0,int(data.size())-pos));
  if(take)memcpy(dst,data.data()+pos,take);
  pos+=take;if(actual)*actual=take;return n==take?kResultOk:kResultFalse;
 }
 tresult write(void* src,int32 n,int32* actual)override{
  if(actual)*actual=0;
  if(!src||n<0||n>maxState084-pos){failed=true;return kInvalidArgument;}
  if(pos+n>int(data.size()))data.resize(pos+n);
  if(n)memcpy(data.data()+pos,src,n);
  pos+=n;if(actual)*actual=n;return kResultOk;
 }
 tresult seek(Steinberg::int64 offset,int32 mode,Steinberg::int64* result)override{
  if(mode<0||mode>2)return kInvalidArgument;
  int base=mode==0?0:mode==1?pos:int(data.size());
  if(offset< -base||offset>maxState084-base)return kInvalidArgument;
  pos=base+int(offset);if(result)*result=pos;return kResultOk;
 }
 tresult tell(Steinberg::int64* value)override{
  if(!value)return kInvalidArgument;*value=pos;return kResultOk;
 }
};
struct StateTransfer084 {
 atomic<int> command;
 int componentSize,editorSize;
 unsigned char cid[16],bytes[maxState084];
 bool valid()const{return componentSize>0&&componentSize<=maxState084&&editorSize>=0&&editorSize<=maxState084-componentSize;}
 bool save(IComponent* component,Controller& controller){
  StateStream084 audio,edit;
  if(component->getState(&audio)!=kResultOk||audio.failed||audio.data.empty())return false;
  if(controller.separate&&controller.edit){
   auto code=controller.edit->getState(&edit);
   if(edit.failed)return false;
   if(code!=kResultOk){
    if(code!=kNotImplemented&&code!=kResultFalse)return false;
    edit.data.clear();
   }
  }
  componentSize=int(audio.data.size());editorSize=int(edit.data.size());
  if(!valid())return false;
  memcpy(bytes,audio.data.data(),componentSize);
  if(editorSize)memcpy(bytes+componentSize,edit.data.data(),editorSize);
  memcpy(cid,controller.panel->cid,16);return true;
 }
 bool restore(IComponent* component,Controller& controller){
  if(!valid()||memcmp(cid,controller.panel->cid,16))return false;
  StateStream084 audio,edit;
  audio.data.assign(bytes,bytes+componentSize);
  if(component->setState(&audio)!=kResultOk)return false;
  if(controller.separate&&controller.edit){
   audio.pos=0;
   auto result=controller.edit->setComponentState(&audio);
   if(result!=kResultOk&&result!=kNotImplemented)return false;
   if(editorSize){
    edit.data.assign(bytes+componentSize,bytes+componentSize+editorSize);
    if(controller.edit->setState(&edit)!=kResultOk)return false;
   }
  }else if(editorSize)return false;
  for(int i=0;i<controller.panel->count;i++){
   auto& s=controller.panel->slot[i];auto value=controller.edit->getParamNormalized(s.id);
   if(!isfinite(value)||value<0||value>1)return false;
   s.current=norm(value);s.pending=-1;
  }
  return true;
 }
};
