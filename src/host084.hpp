#pragma once
// R51 host-boundary protocol, revision 0x09000001. This is the first
// process-boundary contract for the real-time audio host; the production
// device host is not yet wired to it.
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstring>
namespace host084 {
constexpr uint32_t protocolVersion=0x09000001;
constexpr uint32_t maxFrames=480;
constexpr uint32_t ringDefault=16;
enum : uint32_t {
 CapabilityControl=1u<<0,CapabilityCapture=1u<<1,CapabilityRender=1u<<2,
 CapabilityMonitor=1u<<3,CapabilitySend=1u<<4,CapabilityRvc=1u<<5,
 CapabilityReference=1u<<6,CapabilityEmergency=1u<<7
};
enum : uint32_t {MsgHello=1,MsgHelloAck=2,MsgCommand=3,MsgReply=4,MsgStatus=5,MsgEvent=6};
enum : uint32_t {CmdStart=1,CmdStop=2,CmdChange=3,CmdEmergencyOn=4,CmdEmergencyOff=5,CmdQuery=6,CmdBeginCheck=7};
enum : uint32_t {
 RejectNone=0,RejectVersion=1,RejectCapability=2,RejectFormat=3,RejectSession=4,
 RejectInstance=5,RejectRevision=6,RejectCommandConflict=7,RejectEmergency=8,
 RejectStale=9,RejectUnsupported=10
};
#pragma pack(push,1)
struct Header {
 uint32_t version,type,bytes,flags;
 uint64_t session,instance,command;
};
struct Hello {
 Header h;
 uint32_t capabilities,engineVersion,rate,inChannels,outChannels,format,endpoints,flags;
 uint64_t timebase;
 uint32_t reserved;
};
struct Command {
 Header h;
 uint32_t revision,target,unit,scope;
 int64_t applyAtFrame;
 double value;
 uint32_t reserved;
};
struct Reply {
 Header h;
 uint32_t revision,status,reject,routeGeneration,reserved;
 double actual;
 int64_t effectiveFrame;
};
struct BlockHeader {
 uint32_t version,streamId,generation,seq;
 uint64_t qpc;
 uint32_t rate,frames,channels,format,flags,reserved;
 int64_t sourceFrame;
};
struct Block {
 BlockHeader header;
 float samples[maxFrames];
};
#pragma pack(pop)
static_assert(sizeof(Header)==40,"host084 Header layout");
static_assert(sizeof(Hello)==84,"host084 Hello layout");
static_assert(sizeof(Command)==76,"host084 Command layout");
static_assert(sizeof(Reply)==76,"host084 Reply layout");
static_assert(sizeof(BlockHeader)==56,"host084 BlockHeader layout");
template<uint32_t N=ringDefault> struct Ring {
 std::atomic<uint32_t> write{0},read{0};
 Block slots[N];
 bool push(const Block& b){
  auto w=write.load(std::memory_order_relaxed),r=read.load(std::memory_order_acquire);
  if(w-r>=N)return false;
  slots[w%N]=b;write.store(w+1,std::memory_order_release);return true;
 }
 bool pop(Block& b){
  auto r=read.load(std::memory_order_relaxed),w=write.load(std::memory_order_acquire);
  if(r==w)return false;
  b=slots[r%N];read.store(r+1,std::memory_order_release);return true;
 }
 uint32_t size()const{
  auto w=write.load(std::memory_order_acquire),r=read.load(std::memory_order_acquire);
  return w-r;
 }
};
struct SequenceWindow {
 enum Result {Accept,Duplicate,Stale,Gap};
 uint32_t expected=1;
 Result accept(uint32_t seq){
  if(seq==expected){expected++;return Accept;}
  if(seq<expected)return seq+1==expected?Duplicate:Stale;
  return Gap;
 }
};
inline bool validHello(const Hello& h){
 return h.h.version==protocolVersion&&h.h.type==MsgHello&&h.h.bytes==sizeof(Hello)
  &&(h.capabilities&(CapabilityControl|CapabilityCapture|CapabilityRender|CapabilityMonitor|CapabilitySend|CapabilityEmergency))
   ==(CapabilityControl|CapabilityCapture|CapabilityRender|CapabilityMonitor|CapabilitySend|CapabilityEmergency)
  &&h.engineVersion!=0&&h.rate==48000&&h.inChannels==1&&h.outChannels==2&&h.format==1&&h.timebase!=0;
}
inline bool validCaptureBlock(const Block& b){
 auto& h=b.header;
 if(h.version!=protocolVersion||!h.streamId||!h.generation||!h.seq||h.rate!=48000
  ||(h.channels!=1&&h.channels!=2)||h.format!=1||h.frames==0
  ||uint64_t(h.frames)*h.channels>maxFrames)return false;
 for(uint32_t i=0;i<h.frames*h.channels;i++)if(!std::isfinite(b.samples[i]))return false;
 return true;
}
inline bool validBlock(const Block& b){return validCaptureBlock(b)&&b.header.channels==1;}
}
