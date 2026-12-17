#pragma once
#include <dxgi1_4.h>
// DXGI reports this process only. Never divide a process group total by one budget.
API int gpuBudgets084(unsigned long long* rows,int capacity){
 if(!rows||capacity<1||capacity>16)return -1;
 IDXGIFactory1* factory=nullptr;
 if(FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1),(void**)&factory)))return -1;
 int count=0;LUID ids[16]{};
 for(unsigned i=0;i<16&&count<capacity;i++){
  IDXGIAdapter1* raw=nullptr;
  if(factory->EnumAdapters1(i,&raw)!=S_OK)break;
  DXGI_ADAPTER_DESC1 desc{};IDXGIAdapter3* adapter=nullptr;
  if(SUCCEEDED(raw->GetDesc1(&desc))&&!(desc.Flags&DXGI_ADAPTER_FLAG_SOFTWARE)&&
     SUCCEEDED(raw->QueryInterface(__uuidof(IDXGIAdapter3),(void**)&adapter))){
   bool duplicate=false;
   for(int k=0;k<count;k++)if(ids[k].HighPart==desc.AdapterLuid.HighPart&&ids[k].LowPart==desc.AdapterLuid.LowPart)duplicate=true;
   if(duplicate){adapter->Release();raw->Release();continue;}
   ids[count]=desc.AdapterLuid;
   DXGI_QUERY_VIDEO_MEMORY_INFO local{},shared{};
   if(FAILED(adapter->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_LOCAL,&local)))local={};
   if(FAILED(adapter->QueryVideoMemoryInfo(0,DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL,&shared)))shared={};
   auto row=rows+6*count++;
   row[0]=i;row[1]=desc.VendorId;row[2]=local.CurrentUsage;row[3]=local.Budget;
   row[4]=shared.CurrentUsage;row[5]=shared.Budget;
   adapter->Release();
  }
  raw->Release();
 }
 factory->Release();return count;
}
