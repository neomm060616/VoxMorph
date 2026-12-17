#pragma once
// Optional Windows hardware probe. Only the WPF owner calls these exports.
// No imports from d3d9.dll at module load and no state shared with capture.
#include <d3d9.h>
#include <new>
namespace plot084 {
struct Vertex {float x,y,z,w;DWORD color;};
struct Surface {
 HMODULE library=nullptr;
 IDirect3D9Ex* api=nullptr;
 IDirect3DDevice9Ex* device=nullptr;
 IDirect3DSurface9* target=nullptr;
 unsigned width=0,height=0;
 Vertex vertices[1025];
 ~Surface(){
  if(target)target->Release();
  if(device)device->Release();
  if(api)api->Release();
  if(library)FreeLibrary(library);
 }
 bool open(HWND window,unsigned w,unsigned h,unsigned* info){
  library=LoadLibraryExW(L"d3d9.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
  if(!library)return false;
  auto create=reinterpret_cast<decltype(&Direct3DCreate9Ex)>(GetProcAddress(library,"Direct3DCreate9Ex"));
  if(!create||FAILED(create(D3D_SDK_VERSION,&api)))return false;
  HMONITOR monitor=MonitorFromWindow(window,MONITOR_DEFAULTTONEAREST);
  unsigned index=0;
  while(index<api->GetAdapterCount()&&api->GetAdapterMonitor(index)!=monitor)index++;
  D3DADAPTER_IDENTIFIER9 id{};D3DDISPLAYMODE mode{};D3DCAPS9 caps{};
  if(index==api->GetAdapterCount()||FAILED(api->GetAdapterIdentifier(index,0,&id))||
     FAILED(api->GetAdapterDisplayMode(index,&mode))||FAILED(api->GetDeviceCaps(index,D3DDEVTYPE_HAL,&caps))||
     !id.VendorId||id.VendorId==0x1414||!(caps.DevCaps&D3DDEVCAPS_HWTRANSFORMANDLIGHT))return false;
  D3DPRESENT_PARAMETERS p{};p.Windowed=TRUE;p.SwapEffect=D3DSWAPEFFECT_DISCARD;
  p.hDeviceWindow=window;p.BackBufferWidth=1;p.BackBufferHeight=1;
  if(FAILED(api->CreateDeviceEx(index,D3DDEVTYPE_HAL,window,
    D3DCREATE_MULTITHREADED|D3DCREATE_FPU_PRESERVE|D3DCREATE_HARDWARE_VERTEXPROCESSING,&p,nullptr,&device)))return false;
  width=w;height=h;
  if(FAILED(device->CreateRenderTarget(w,h,D3DFMT_X8R8G8B8,D3DMULTISAMPLE_NONE,0,FALSE,&target,nullptr))||
     FAILED(device->SetRenderTarget(0,target))||FAILED(device->SetRenderState(D3DRS_LIGHTING,FALSE))||
     FAILED(device->SetFVF(D3DFVF_XYZRHW|D3DFVF_DIFFUSE)))return false;
  device->SetRenderState(D3DRS_ANTIALIASEDLINEENABLE,TRUE);
  info[0]=index;info[1]=id.VendorId;info[2]=id.DeviceId;info[3]=mode.RefreshRate;
  return true;
 }
 bool line(const float* xy,int n,DWORD color){
  for(int i=0;i<n;i++){
   float x=xy[2*i],y=xy[2*i+1];
   if(!isfinite(x)||!isfinite(y))return false;
   vertices[i]={x*(width-1)/480.f,y*(height-1)/210.f,0,1,color};
  }
  return SUCCEEDED(device->DrawPrimitiveUP(D3DPT_LINESTRIP,n-1,vertices,sizeof(Vertex)));
 }
 bool draw(const float* xy,int n,const DWORD* colors){
  if(!xy||!colors||n<2||n>1025||FAILED(device->Clear(0,nullptr,D3DCLEAR_TARGET,colors[0],1,0))||
     FAILED(device->BeginScene()))return false;
  bool ok=true;
  for(int i=1;i<=7&&ok;i++){float y=i*26.f,grid[]={0,y,480,y};ok=line(grid,2,colors[1]);}
  ok=ok&&line(xy,n,colors[2])&&line(xy+2*n,n,colors[3]);
  return SUCCEEDED(device->EndScene())&&ok;
 }
 // Diagnostic readback only, never used per audio or display frame.
 int inspect(DWORD rgb){
  IDirect3DSurface9* cpu=nullptr;
  if(FAILED(device->CreateOffscreenPlainSurface(width,height,D3DFMT_X8R8G8B8,D3DPOOL_SYSTEMMEM,&cpu,nullptr)))return -1;
  D3DLOCKED_RECT area{};int count=-1;
  if(SUCCEEDED(device->GetRenderTargetData(target,cpu))&&SUCCEEDED(cpu->LockRect(&area,nullptr,D3DLOCK_READONLY))){
   count=0;
   for(unsigned i=0;i<height;i++){
    auto pixels=reinterpret_cast<DWORD*>(static_cast<char*>(area.pBits)+i*area.Pitch);
    for(unsigned j=0;j<width;j++)if(((pixels[j]^rgb)&0xffffff)==0)count++;
   }
   cpu->UnlockRect();
  }
  cpu->Release();return count;
 }
};
}
API plot084::Surface* plotOpen(HWND window,unsigned w,unsigned h,unsigned* info,IDirect3DSurface9** target){
 if(!window||!info||!target||w<2||h<2||w>4096||h>2304)return nullptr;
 auto p=new(nothrow) plot084::Surface;
 if(!p||!p->open(window,w,h,info)){delete p;return nullptr;}
 *target=p->target;return p;
}
API int plotDraw(plot084::Surface* p,const float* xy,int n,const DWORD* colors){return p&&p->draw(xy,n,colors);}
API int plotPixels(plot084::Surface* p,DWORD rgb){return p?p->inspect(rgb):-1;}
API void plotClose(plot084::Surface* p){delete p;}
