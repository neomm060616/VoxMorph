#pragma once
// R51 stage-1 frozen inference stream protocol (version 0x08410001).
// One unnamed shared mapping and four inherited handles are passed to the child:
// mapping, request event, response event, and owner (parent process handle).
// Exactly one block is outstanding. The parent sets magic/bytes/dir/index and
// starts a request; the child publishes backend/hop/future, then ack==seq.
// Start handshake deadline is 60 s in Bridge::start; per-block wait is
// max(500, hop/48*4) ms. The owner handle detects parent death. A layout or
// semantic change must bump version and update both sides and the test double.
namespace isolated084 {
constexpr unsigned version=0x08410001;
constexpr int controlSlots=26;
constexpr int maxBlockSamples=6720;
struct Frame {
 unsigned magic,bytes,seq,ack;
 int backend,hop,future,alignment,ref,chunk,blend,error,stop;
 float controls[controlSlots],shift,gate,identity[256];
 wchar_t dir[32768],index[32768];
 float in[maxBlockSamples],out[maxBlockSamples];
};
}
