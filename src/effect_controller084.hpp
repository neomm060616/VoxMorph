#pragma once
// Inside fx084. Host objects with fixed lifetime are owned by the isolated worker.
constexpr int maxParams=1024;
constexpr int scale=1000000000;
inline int norm(double v){return int(round(clamp(v,0.,1.)*scale));}
struct Slot {
 ParamID id; int steps,reset;
 wchar_t title[129];
 atomic<int> current,request,pending,receipt,mirror;
};
constexpr int laneCapacity=8192;
struct Lane084 {
 // 0 idle, 1 armed record, 2 recording, 3 armed playback, 4 playing,
 // 5 recorded, 6 finished, -1 overflow, 7 stop requested, 9 claiming. Worker owns the cursor.
 atomic<int> mode,index;
 int count,duration,frame,cursor;
 int time[laneCapacity],value[laneCapacity];
 void tick(Slot& s,int& v){
  int m=mode.load();
  if(m==7||m==8){mode=m==7&&count?5:0;return;}
  if(m==1||m==3){
   frame=cursor=0;
   if(!mode.compare_exchange_strong(m,m+1))return;
   ++m;
  }
  if(m==2){
   int actual=v>=0?v:s.current.load();
   if(!count||value[count-1]!=actual){
    if(count==laneCapacity){mode=-1;return;}
    time[count]=frame;value[count++]=actual;
   }
   duration=++frame;
   if(frame>=720000)mode=5;
  }else if(m==4){
   if(cursor<count&&time[cursor]==frame){
    v=value[cursor++];s.current=v;s.mirror=v;
   }
   if(++frame>=duration)mode=6;
  }
 }
};
struct Panel {
 Lane084 lane;
 char cid[16];
 int count;
 atomic<int> editor,command;
 Slot slot[maxParams];
};
#define FX_QUERY(T) tresult queryInterface(const TUID id,void** p)override{*p=nullptr;if(memcmp(id,T##_iid,16)&&memcmp(id,FUnknown_iid,16))return kNoInterface;*p=static_cast<T*>(this);addRef();return kResultOk;}
#define FX_REFS uint32 addRef()override{return 1;} uint32 release()override{return 1;}
struct Message final:IMessage,IAttributeList{
 atomic<uint32> refs{1};string name;
 map<string,Steinberg::int64> ints;map<string,double> floats;
 map<string,basic_string<TChar>> strings;map<string,vector<unsigned char>> bytes;
 tresult queryInterface(const TUID id,void** p)override{
  if(!memcmp(id,IAttributeList_iid,16))*p=static_cast<IAttributeList*>(this);
  else if(!memcmp(id,IMessage_iid,16)||!memcmp(id,FUnknown_iid,16))*p=static_cast<IMessage*>(this);
  else{*p=nullptr;return kNoInterface;}addRef();return kResultOk;
 }
 uint32 addRef()override{return ++refs;}
 uint32 release()override{auto n=--refs;if(!n)delete this;return n;}
 FIDString getMessageID()override{return name.c_str();}
 void setMessageID(FIDString s)override{name=s?s:"";}
 IAttributeList* getAttributes()override{return this;}
 tresult setInt(AttrID k,Steinberg::int64 v)override{if(!k)return kInvalidArgument;ints[k]=v;return kResultOk;}
 tresult getInt(AttrID k,Steinberg::int64& v)override{if(!k||!ints.count(k))return kResultFalse;v=ints[k];return kResultOk;}
 tresult setFloat(AttrID k,double v)override{if(!k)return kInvalidArgument;floats[k]=v;return kResultOk;}
 tresult getFloat(AttrID k,double& v)override{if(!k||!floats.count(k))return kResultFalse;v=floats[k];return kResultOk;}
 tresult setString(AttrID k,const TChar* v)override{if(!k||!v)return kInvalidArgument;strings[k]=v;return kResultOk;}
 tresult getString(AttrID k,TChar* v,uint32 n)override{
  if(!k||!v||n<2||!strings.count(k))return kResultFalse;
  auto& s=strings[k];auto len=min<size_t>(s.size(),n/2-1);copy_n(s.data(),len,v);v[len]=0;return kResultOk;
 }
 tresult setBinary(AttrID k,const void* v,uint32 n)override{
  if(!k||(n&&!v)||n>16777216)return kInvalidArgument;bytes[k].resize(n);if(n)memcpy(bytes[k].data(),v,n);return kResultOk;
 }
 tresult getBinary(AttrID k,const void*& v,uint32& n)override{
  if(!k)return kResultFalse;
  auto it=bytes.find(k);if(it==bytes.end())return kResultFalse;
  n=uint32(it->second.size());
  if(n&&!it->second.data())return kResultFalse;
  v=it->second.empty()?nullptr:it->second.data();return kResultOk;
 }
};
struct Host:IHostApplication{
 FX_QUERY(IHostApplication) FX_REFS
 tresult getName(String128 n)override{memcpy(n,L"VoxMorph",18);return kResultOk;}
 tresult createInstance(TUID cid,TUID iid,void** ptr)override{
  *ptr=nullptr;
  if(memcmp(cid,IMessage_iid,16)&&memcmp(cid,IAttributeList_iid,16))return kNoInterface;
  auto m=new Message;auto r=m->queryInterface(iid,ptr);m->release();return r;
 }
};
struct Point:IParamValueQueue{
 FX_QUERY(IParamValueQueue) FX_REFS
 ParamID id;double v;
 ParamID getParameterId()override{return id;}
 int32 getPointCount()override{return 1;}
 tresult getPoint(int32 i,int32& offset,double& y)override{
  if(i)return kInvalidArgument;offset=0;y=v;return kResultOk;
 }
 tresult addPoint(int32,double,int32&)override{return kNotImplemented;}
};
struct Changes:IParameterChanges{
 FX_QUERY(IParameterChanges) FX_REFS
 Point points[maxParams];int n=0;
 int32 getParameterCount()override{return n;}
 IParamValueQueue* getParameterData(int32 i)override{return i>=0&&i<n?points+i:nullptr;}
 IParamValueQueue* addParameterData(const ParamID&,int32&)override{return nullptr;}
 void pull(Panel& panel){
  n=0;
  for(int i=0;i<panel.count;i++){
   auto& s=panel.slot[i];int v=s.pending.exchange(-1);
   auto& lane=panel.lane;
   if(lane.index==i&&lane.mode.load()>0)lane.tick(s,v);
   if(v>=0){points[n].id=s.id;points[n++].v=double(v)/scale;}
  }
 }
};
struct Controller:IComponentHandler,IPlugFrame{
 Panel* panel=nullptr;
 IEditController* edit=nullptr;Steinberg::Vst::IConnectionPoint* a=nullptr;Steinberg::Vst::IConnectionPoint* b=nullptr;
 bool separate=false,attached=false;
 HWND window=nullptr;IPlugView* view=nullptr;
 FX_REFS
 tresult queryInterface(const TUID id,void** ptr)override{
  if(!memcmp(id,IPlugFrame_iid,16))*ptr=static_cast<IPlugFrame*>(this);
  else if(!memcmp(id,IComponentHandler_iid,16)||!memcmp(id,FUnknown_iid,16))*ptr=static_cast<IComponentHandler*>(this);
  else{*ptr=nullptr;return kNoInterface;}return kResultOk;
 }
 tresult beginEdit(ParamID)override{return kResultOk;}
 tresult endEdit(ParamID)override{return kResultOk;}
 tresult performEdit(ParamID id,double v)override{
  if(!isfinite(v)||v<0||v>1)return kInvalidArgument;
  for(int i=0;i<panel->count;i++){
   auto& s=panel->slot[i];if(s.id!=id)continue;
   int mode=panel->lane.mode;
   if((mode==3||mode==4)&&panel->lane.index==i)return kResultFalse;
   s.current=norm(v);s.pending=norm(v);return kResultOk;
  }
  return kResultFalse;
 }
 tresult restartComponent(int32)override{return kNotImplemented;}
 void setup(IComponent* c,IPluginFactory* factory,Host& host,Panel& p){
  panel=&p;
  c->queryInterface(IEditController_iid,(void**)&edit);
  if(!edit){
   TUID id{};
   if(c->getControllerClassId(id)!=kResultOk||factory->createInstance(id,IEditController_iid,(void**)&edit)!=kResultOk||!edit)return;
   if(edit->initialize(&host)!=kResultOk){edit->release();edit=nullptr;return;}
   separate=true;
  }
  edit->setComponentHandler(this);
  if(separate){
   c->queryInterface(IConnectionPoint_iid,(void**)&a);edit->queryInterface(IConnectionPoint_iid,(void**)&b);
   if(a&&b){a->connect(b);b->connect(a);}
  }
  int count=edit->getParameterCount();
  for(int i=0;i<count&&i<65536&&p.count<maxParams;i++){
   ParameterInfo info{};
   if(edit->getParameterInfo(i,info)!=kResultOk||info.flags&(ParameterInfo::kIsReadOnly|ParameterInfo::kIsHidden))continue;
   auto v=edit->getParamNormalized(info.id);
   if(!isfinite(v)||!isfinite(info.defaultNormalizedValue))continue;
   auto& s=p.slot[p.count++];s.id=info.id;s.steps=info.stepCount;s.reset=norm(info.defaultNormalizedValue);
   memcpy(s.title,info.title,256);s.title[128]=0;s.current=norm(v);s.request=-1;s.pending=-1;s.receipt=0;s.mirror=-1;
  }
  view=edit->createView(ViewType::kEditor);
  if(view&&view->isPlatformTypeSupported(kPlatformTypeHWND)==kResultOk)p.editor=1;
 }
 void shutdown(){
  closeEditor();
  if(view){view->release();view=nullptr;}
  if(a&&b){a->disconnect(b);b->disconnect(a);}
  if(a)a->release();if(b)b->release();
  if(edit){edit->setComponentHandler(nullptr);if(separate)edit->terminate();edit->release();edit=nullptr;}
 }
 tresult resizeView(IPlugView* v,ViewRect* size)override{
  if(!size||!window||v!=view)return kInvalidArgument;
  int w=size->getWidth(),h=size->getHeight();if(w<=0||h<=0||w>8192||h>8192)return kInvalidArgument;
  RECT r{0,0,w,h};AdjustWindowRect(&r,GetWindowLongW(window,GWL_STYLE),FALSE);
  SetWindowPos(window,nullptr,0,0,r.right-r.left,r.bottom-r.top,SWP_NOMOVE|SWP_NOZORDER|SWP_NOACTIVATE);
  if(attached)v->onSize(size);return kResultOk;
 }
 static LRESULT CALLBACK proc(HWND hwnd,UINT msg,WPARAM wp,LPARAM lp){
  if(msg==WM_CLOSE){ShowWindow(hwnd,SW_HIDE);return 0;}
  return DefWindowProcW(hwnd,msg,wp,lp);
 }
 void closeEditor(){
  if(attached){attached=false;view->removed();}
  if(view&&window)view->setFrame(nullptr);
  if(window)DestroyWindow(window);window=nullptr;
 }
 bool show(){
  if(!view)return false;
  if(!window){
   WNDCLASSW wc{};wc.hInstance=GetModuleHandleW(nullptr);wc.lpfnWndProc=proc;wc.lpszClassName=L"VoxMorphEffect084";
   wc.hCursor=LoadCursorW(nullptr,MAKEINTRESOURCEW(32512));RegisterClassW(&wc);
   window=CreateWindowW(wc.lpszClassName,L"VoxMorph · VST3",WS_OVERLAPPED|WS_CAPTION|WS_SYSMENU|WS_MINIMIZEBOX|WS_CLIPCHILDREN,
    CW_USEDEFAULT,CW_USEDEFAULT,640,480,nullptr,nullptr,wc.hInstance,nullptr);
   if(!window)return false;
   view->setFrame(this);ViewRect r;
   if(view->getSize(&r)==kResultOk)resizeView(view,&r);
   if(view->attached(window,kPlatformTypeHWND)!=kResultOk){closeEditor();return false;}
   attached=true;
   if(view->getSize(&r)==kResultOk)resizeView(view,&r);
  }
  ShowWindow(window,SW_RESTORE);SetForegroundWindow(window);return true;
 }
 void tick(){
  if(!edit)return;
  int cmd=panel->command.exchange(0);
  if(cmd==1)panel->editor=show()?2:-1;
  if(cmd==2&&window)ShowWindow(window,SW_HIDE);
  if(window&&!IsWindowVisible(window))panel->editor=1;
  for(int i=0;i<panel->count;i++){
   auto& s=panel->slot[i];
   int mirror=s.mirror.exchange(-1);
   if(mirror>=0)edit->setParamNormalized(s.id,double(mirror)/scale);
   int v=s.request.exchange(-1);
   if(v>=0){
    if(edit->setParamNormalized(s.id,double(v)/scale)!=kResultOk){s.receipt=-1;continue;}
    double actual=edit->getParamNormalized(s.id);
    s.receipt=isfinite(actual)&&actual>=0&&actual<=1&&performEdit(s.id,actual)==kResultOk?2:-1;
   }
  }
 }
};
#undef FX_QUERY
#undef FX_REFS
