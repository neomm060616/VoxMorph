#pragma once
// R51 stage 3B-3b: one-bus (CABLE send, bus 3) output-host bridge.
#include "host084.hpp"
#include <atomic>
// Keep the device identity, sample rate and sharing mode on fallback.
static ma_result openStream90(ma_context* ctx,ma_device_config cfg,ma_device* dev,int water){
 if(water<=3 && cfg.playback.shareMode==ma_share_mode_shared && cfg.capture.shareMode==ma_share_mode_shared){
  auto low=cfg;
  low.periods=2;
  low.wasapi.noAutoConvertSRC=MA_TRUE;
  if(ma_device_init(ctx,&low,dev)==MA_SUCCESS)return MA_SUCCESS;
 }
 return ma_device_init(ctx,&cfg,dev);
}
namespace hostout084 {
using namespace host084;
struct OutputBridge {
 Ring<32> ring;
 std::atomic<uint32_t> gate{0},generation{0},seq{0};
 std::atomic<uint64_t> tick{0},frames{0},lastWrite{0};
 std::atomic<uint32_t> under{0},drops{0};
 std::atomic<int32_t> ppm{0};
};
struct OutputBusConfig {
 wchar_t id[512]{};
 uint32_t present=0,exclusive=0,water=4;
};
struct OutputHostConfig {
 OutputBusConfig cfg[5];
};
struct OutputHostMap {
 OutputBusConfig cfg[5];
 OutputBridge bus[5];
 std::atomic<uint64_t> heartbeat{0};
 std::atomic<uint32_t> applied{0};
};
static std::atomic<OutputHostMap*> activeMap{nullptr};
static std::atomic<uint32_t> activeReaders{0};
struct ActiveMapGuard {
 OutputHostMap* p=nullptr;
 ActiveMapGuard(){
  activeReaders.fetch_add(1,std::memory_order_acq_rel);
  p=activeMap.load(std::memory_order_acquire);
 }
 ~ActiveMapGuard(){activeReaders.fetch_sub(1,std::memory_order_release);}
 ActiveMapGuard(const ActiveMapGuard&)=delete;
 ActiveMapGuard& operator=(const ActiveMapGuard&)=delete;
};
static void publishActiveMap(OutputHostMap* map){
 activeMap.store(map,std::memory_order_release);
}
// Withdraw the published view and wait for every in-flight reader before the
// caller unmaps it. New readers observe nullptr once the store is visible.
static void retireActiveMap(OutputHostMap* map){
 if(!map)return;
 OutputHostMap* expected=map;
 if(activeMap.compare_exchange_strong(expected,nullptr,std::memory_order_acq_rel)){
  while(activeReaders.load(std::memory_order_acquire)!=0)Sleep(0);
 }
}
static bool outputHostEnabled(){
 wchar_t v[16]{};DWORD n=GetEnvironmentVariableW(L"VOX_OUTPUT_HOST",v,16);
 // The CABLE send output (bus 3) is hosted by default. Set VOX_OUTPUT_HOST=0
 // as the explicit rollback to the old in-process output device.
 if(n>0&&v[0]==L'0')return false;
 return true;
}
}
