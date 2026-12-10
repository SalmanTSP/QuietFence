using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
namespace QPro {
internal static class SelfTest {
 static void Check(bool value,string label){if(!value)throw new Exception(label);}
 internal static void Run(){
  string dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
  try{
   var session=new Session{Game="Fixture",Pid=100,Target=100,Frequency=1000,Origin=1000,Duration=20,Probe=""};
   var csv=new List<string>{"ProcessID,SwapChainAddress,CPUStartQPC,FrameTime,DisplayedTime,GPUBusy"};
   for(int i=1;i<=12;i++)csv.Add("100,aa,"+(1000+i*50)+","+(i==10||i==11?"40":"5")+",NA,2");
   csv.Add(csv.Last());csv.Add("101,aa,2100,100,100,10");File.WriteAllLines(Path.Combine(dir,"frames.csv"),csv);
   session.Marks.Add(new Mark{T=.45,Kind="Рывок"});session.Save(dir);
   var frames=Track.Read(dir,Session.Load(dir)).Frames;var stats=Stats.Of(frames,100);
   Check(stats.Count==12&&stats.Episodes==1&&stats.P99==40&&Math.Abs(stats.Average-12000.0/130)<.00001,"frame metrics");
   Check(frames.All(f=>!f.Display.HasValue),"missing display values");
   using(var report=new Report(dir,true)){report.Show();Application.DoEvents();report.Close();}
   using(var ui=new UI(true)){ui.Show();Application.DoEvents();using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,ui.Size));bmp.Save("QuietFence-Pro.png");}ui.Close();}
   File.WriteAllText(Path.Combine(dir,"session.json"),"{bad");bool rejected=false;try{Session.Load(dir);}catch{rejected=true;}Check(rejected,"invalid history");
   using(var g=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe"){UseShellExecute=false})){
    if(g!=null){try{var me=System.Diagnostics.Process.GetCurrentProcess();var cpu=me.TotalProcessorTime;var watch=Stopwatch.StartNew();var recorder=new Recorder(Process.GetProcessById(g.Id),144,"CI — проверка тракта Windows","");string measured=recorder.Dir;
     try{for(int i=0;i<5;i++){Thread.Sleep(1000);recorder.Tick();if(i==2)recorder.Mark("Рывок","CI");}}finally{recorder.Stop();}
     var measuredSession=Session.Load(measured);var tr=Track.Read(measured,measuredSession);
     Check(measuredSession.Samples.Count==5&&measuredSession.Marks.Count==1,"Windows recorder");
     using(var report=new Report(measured,true)){report.Show();Application.DoEvents();report.Close();}
     File.WriteAllText("Windows-check.txt",String.Format("Windows runner integration: notepad.exe, {0} frames, {1} Windows samples, {2} mark; elapsed {3:F2}s; test-process CPU {4:F1} ms; test-process working set {5:F1} MiB; captured files {6} bytes. This is a desktop smoke test, not a game benchmark.",tr.Frames.Count,measuredSession.Samples.Count,measuredSession.Marks.Count,watch.Elapsed.TotalSeconds,(me.TotalProcessorTime-cpu).TotalMilliseconds,me.WorkingSet64/1048576.0,new DirectoryInfo(measured).GetFiles().Sum(x=>x.Length)));Directory.Delete(measured,true);
    }finally{if(!g.HasExited)g.Kill();}}
   }
  }finally{Directory.Delete(dir,true);}
 }
}
}
