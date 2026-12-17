using System;

class IconCheck {
 static void Check(bool ok,string what){if(!ok)throw new Exception("check failed: "+what);}
 static int Main(){
  var ids=new[]{
   "nav.workspace","nav.settings","settings.gear","nav.workbench","nav.mixer","nav.voice","nav.library","nav.dubbing",
   "metrics.latency","audio.monitor","media.record","account.user","account.lock","account.reveal","state.unknown"
  };
  foreach(var id in ids)Check(!string.IsNullOrEmpty(Icon084.Glyph(id)),"glyph for "+id);
  Check(Icon084.Glyph("missing.icon")==null,"unknown icon falls back without a glyph");
  Check(Icon084.IsWaveform("nav.workspace")&&Icon084.IsWaveform("nav.voice"),"waveform ids stay vector");
  Check(!Icon084.IsWaveform("nav.settings"),"ordinary icons use the font map");
  Console.WriteLine("PASS icon084 mapping: "+ids.Length+" ids, unknown fallback, waveform vector");
  return 0;
 }
}
