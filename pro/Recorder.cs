using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace QPro {
internal class Recorder {
 internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SalmanTSP","QuietFencePro","Sessions");
 internal static readonly string PM=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PresentMon.exe");
 internal Session S;internal string Dir,Issue;internal Process Game;Process collector;string etw;long cpuTicks;double lastTime;
 [StructLayout(LayoutKind.Sequential)] struct Io {public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes;}
 [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(IntPtr process,out Io io);
 [StructLayout(LayoutKind.Sequential)] struct Ram {public uint Length,Load;public ulong Total,Available,Page,FreePage,Virtual,FreeVirtual,FreeExtended;}
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Ram ram);
 Io previousIo; double ioTime=-1;
 Task<PingReply> pending;Sample pendingSample;
 public Recorder(Process game,int fps,string scene,string probe){
  Game=game;etw="QFP-"+Guid.NewGuid().ToString("N");Dir=Path.Combine(Root,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+etw.Substring(4,6));Directory.CreateDirectory(Dir);
  S=new Session{Game=game.ProcessName,Pid=game.Id,Origin=Stopwatch.GetTimestamp(),Frequency=Stopwatch.Frequency,Target=fps,Scene=scene,Probe=probe};
  try{S.Version=game.MainModule.FileVersionInfo.FileVersion;}catch{}
  try{cpuTicks=game.TotalProcessorTime.Ticks;}catch{cpuTicks=-1;}
  S.Save(Dir);
  try{collector=Process.Start(Info("--process_id "+S.Pid+" --session_name "+etw+" --terminate_on_proc_exit --v2_metrics --qpc_time --no_console_stats --output_file \""+Path.Combine(Dir,"frames.csv")+"\""));}catch(Exception e){Issue=e.Message;}
 }
 static ProcessStartInfo Info(string arguments){return new ProcessStartInfo(PM,arguments){UseShellExecute=false,CreateNoWindow=true};}
 internal static string Route(IPAddress ip){using(var sock=new Socket(ip.AddressFamily,SocketType.Dgram,ProtocolType.Udp)){sock.Connect(ip,53);var local=((IPEndPoint)sock.LocalEndPoint).Address;
  var nic=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n=>n.GetIPProperties().UnicastAddresses.Any(a=>a.Address.Equals(local)));return nic==null?local.ToString():nic.NetworkInterfaceType+" / "+nic.Name+" / "+local;}}
 static async Task<PingReply> Send(IPAddress ip){using(var ping=new Ping()){try{return await ping.SendPingAsync(ip,650);}catch{return null;}}}
 void CollectProbe(){if(pending!=null&&pending.IsCompleted){var reply=pending.Result;if(reply!=null&&reply.Status==IPStatus.Success)pendingSample.Rtt=reply.RoundtripTime;pending=null;}}
 internal void Tick(){
  CollectProbe();var sample=new Sample{T=S.Now()};Game.Refresh();
  try{sample.Memory=Game.WorkingSet64/1048576.0;long ticks=Game.TotalProcessorTime.Ticks;if(cpuTicks>=0&&sample.T>lastTime)sample.Cpu=100.0*(ticks-cpuTicks)/10000000/(sample.T-lastTime)/Environment.ProcessorCount;cpuTicks=ticks;}catch{cpuTicks=-1;}lastTime=sample.T;
  var ram=new Ram{Length=(uint)Marshal.SizeOf(typeof(Ram))};if(GlobalMemoryStatusEx(ref ram))sample.FreeMB=ram.Available/1048576.0;
  try{Io io;if(GetProcessIoCounters(Game.Handle,out io)){if(ioTime>=0&&sample.T>ioTime){sample.ReadMBs=(io.ReadBytes-previousIo.ReadBytes)/1048576.0/(sample.T-ioTime);sample.WriteMBs=(io.WriteBytes-previousIo.WriteBytes)/1048576.0/(sample.T-ioTime);}previousIo=io;ioTime=sample.T;}}catch{}
  IPAddress ip;if(pending==null&&IPAddress.TryParse(S.Probe,out ip)){try{sample.Route=Route(ip);sample.Sent=true;pendingSample=sample;pending=Send(ip);}catch{sample.Route="Маршрут недоступен";}}
  S.Samples.Add(sample);S.Duration=sample.T;
  if(collector==null||collector.HasExited)Issue="Сборщик кадров недоступен. Проверь права ETW (Performance Log Users).";
  if(S.Samples.Count%30==0)S.Save(Dir);
 }
 internal bool Limit(){var f=new FileInfo(Path.Combine(Dir,"frames.csv"));return (f.Exists&&f.Length>=128L*1024*1024)||S.Now()>=14400;}
 internal void Mark(string kind,string note){S.Marks.Add(new Mark{T=S.Now(),Kind=kind,Note=note});S.Duration=S.Now();S.Save(Dir);}
 internal void Stop(){
  S.Duration=S.Now();
  try{if(collector!=null&&!collector.HasExited){using(var stop=Process.Start(Info("--session_name "+etw+" --terminate_existing_session"))){stop.WaitForExit(2500);}if(!collector.WaitForExit(3000))collector.Kill();}}
  finally{if(collector!=null)collector.Dispose();if(pending!=null)pending.Wait(1000);CollectProbe();S.Save(Dir);Game.Dispose();}
 }
 internal static void Prune(){Directory.CreateDirectory(Root);long used=0;foreach(var d in new DirectoryInfo(Root).GetDirectories().OrderByDescending(x=>x.Name)){
  if((d.Attributes&FileAttributes.ReparsePoint)!=0)continue;used+=d.GetFiles().Sum(x=>x.Length);if(used>512L*1024*1024)d.Delete(true);}}
}
}
