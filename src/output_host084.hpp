#pragma once
// R51 stage 3B-3b: one-bus (CABLE send, bus 3) output-host bridge.
#include "host084.hpp"
#include <atomic>
namespace hostout084 {
using namespace host084;
struct OutputBridge {
 Ring<32> ring;
 std::atomic<uint32_t> gate{0},generation{0},seq{0};
 std::atomic<uint64_t> tick{0},frames{0},lastWrite{0};
 std::atomic<uint32_t> under{0},ppm{0},drops{0};
};
struct OutputBusConfig {
 wchar_t id[512]{};
 uint32_t present=0,exclusive=0;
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
static OutputHostMap* activeMap=nullptr;
static bool outputHostEnabled(){
 wchar_t v[16]{};DWORD n=GetEnvironmentVariableW(L"VOX_OUTPUT_HOST",v,16);
 // The CABLE send output (bus 3) is hosted by default. Set VOX_OUTPUT_HOST=0
 // as the explicit rollback to the old in-process output device.
 if(n>0&&v[0]==L'0')return false;
 return true;
}
}
