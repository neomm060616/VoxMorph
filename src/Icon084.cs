using System;
using System.Collections.Generic;

static class Icon084 {
 public const string FontName="Segoe MDL2 Assets";
 static readonly Dictionary<string,string> glyphs=new Dictionary<string,string>{
  {"nav.workspace","\uE9D9"},
  {"nav.settings","\uE7F4"},
  {"settings.gear","\uE713"},
  {"nav.workbench","\uE9E9"},
  {"nav.mixer","\uE9F3"},
  {"nav.voice","\uE9D9"},
  {"nav.library","\uE720"},
  {"nav.dubbing","\uE8D2"},
  {"metrics.latency","\uE823"},
  {"audio.monitor","\uE7F6"},
  {"media.record","\uE720"},
  {"account.user","\uE77B"},
  {"account.lock","\uE72E"},
  {"account.reveal","\uE7B3"},
  {"state.unknown","\uE946"}
 };
 public static string Glyph(string id){
  string glyph;
  return id!=null&&glyphs.TryGetValue(id,out glyph)?glyph:null;
 }
 public static bool IsWaveform(string id){return id=="nav.workspace"||id=="nav.voice";}
}
