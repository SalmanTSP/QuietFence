using System;
using System.IO;
using System.Linq;
using QuietFence;
class Tests {
 static void Assert(bool value){if(!value)throw new Exception("Test failed");}
 static void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Expected rejection");}
 [STAThread] static void Main(){
  var original="\u00ef\u00bb\u00bf# customer\r\n10.0.0.4 printer.example\r\n# no trailing newline";
  var snap=new Rules.Snapshot(original);var names=Rules.Parse("0.0.0.0 ads.example Ads.example\nprinter.example\n# comment");
  string on=snap.Render(names);var active=new Rules.Snapshot(on);
  Assert(active.Active.SetEquals(new[]{"ads.example"}));Assert(active.Render(names)==on);Assert(active.Outside==original);
  Reject(()=>new Rules.Snapshot(on.Replace("0.0.0.0 ads.example","10.0.0.1 edits.example")));
  Reject(()=>Rules.Parse("http://bad.example/x"));Reject(()=>Rules.Parse("localhost"));Reject(()=>Rules.Parse("1.2.3.4"));
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString())).FullName;
  try{
   var path=Path.Combine(dir,"hosts");File.WriteAllBytes(path,Rules.Bytes.GetBytes(original));
   var backup=Hosts.Write(path,original,on);Assert(Hosts.Read(backup)==original);Assert(Hosts.Read(path)==on);
   bool stale=false;try{Hosts.Write(path,original,on);}catch(IOException){stale=true;}Assert(stale);
   Hosts.Write(path,on,active.Outside);Assert(Hosts.Read(path)==original);
   using(var window=new Desktop(()=>original)){Assert(window.Text.Contains("QuietFence"));window.CreateControl();}
  }finally{Directory.Delete(dir,true);}
  Console.WriteLine("PASS: apply, backup, rollback, exact bytes, conflicts, validation and desktop construction.");
 }
}
