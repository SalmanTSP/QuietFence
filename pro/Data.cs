using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic.FileIO;

namespace QPro {
public class Mark { public double T; public string Kind,Note; }
public class Sample { public double T; public double? Cpu,Memory,Rtt,ReadMBs,WriteMBs,FreeMB; public string Route; public bool Sent; }
public class Session {
 public string Game,Scene,Version,Probe; public int Pid,Target; public long Origin,Frequency; public double Duration;
 public List<Mark> Marks=new List<Mark>(); public List<Sample> Samples=new List<Sample>();
 public void Save(string dir){var file=Path.Combine(dir,"session.json");File.WriteAllText(file+".new",new JavaScriptSerializer{MaxJsonLength=32000000}.Serialize(this));if(File.Exists(file))File.Replace(file+".new",file,null);else File.Move(file+".new",file);}
 public static Session Load(string dir){string path=Path.Combine(dir,"session.json");if(new FileInfo(path).Length>32000000)throw new IOException("Слишком большой файл сессии.");var s=new JavaScriptSerializer{MaxJsonLength=32000000}.Deserialize<Session>(File.ReadAllText(path));if(s==null||s.Frequency<=0||s.Target<1||s.Marks==null||s.Samples==null)throw new IOException("Повреждён заголовок сессии.");return s;}
 public double Now(){return (Stopwatch.GetTimestamp()-Origin)/(double)Frequency;}
}
public class Frame { public double T,Ms; public double? Display,Gpu; }
public class Track {
 public List<Frame> Frames=new List<Frame>();public string Chain="—";
 static string Field(string[] row,Dictionary<string,int> cols,params string[] names){foreach(var n in names){int i;if(cols.TryGetValue(n,out i)&&i<row.Length)return row[i];}return "";}
 static double? Number(string s){double v;return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out v)&&!double.IsNaN(v)&&!double.IsInfinity(v)?(double?)v:null;}
 public static Track Read(string dir,Session session){
  var result=new Track();string path=Path.Combine(dir,"frames.csv");if(!File.Exists(path))return result;
  var groups=new Dictionary<string,List<Frame>>();using(var f=new TextFieldParser(path)){
   f.SetDelimiters(",");if(f.EndOfData)return result;var cols=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);var header=f.ReadFields();for(int i=0;i<header.Length;i++)cols[header[i]]=i;
   if(!cols.ContainsKey("CPUStartQPC"))return result;
   while(!f.EndOfData){string[] r=f.ReadFields();int pid;long q;if(!int.TryParse(Field(r,cols,"ProcessID"),out pid)||pid!=session.Pid||!long.TryParse(Field(r,cols,"CPUStartQPC"),out q))continue;
    string type=Field(r,cols,"FrameType");if(type.Length>0&&type!="Application"&&type!="NotSet"&&type!="NA"&&type!="Unspecified")continue;
    double? ms=Number(Field(r,cols,"FrameTime","MsBetweenAppStart","MsBetweenPresents"));if(!ms.HasValue||ms<=0)continue;
    double t=(q-session.Origin)/(double)session.Frequency;if(t<0||t>session.Duration+0.001)continue;
    string chain=Field(r,cols,"SwapChainAddress");List<Frame> rows;if(!groups.TryGetValue(chain,out rows))groups[chain]=rows=new List<Frame>();
    if(rows.Count>0&&t<=rows[rows.Count-1].T)continue;
    rows.Add(new Frame{T=t,Ms=ms.Value,Display=Number(Field(r,cols,"DisplayedTime","MsDisplayedTime")),Gpu=Number(Field(r,cols,"GPUBusy","MsGPUBusy"))});
   }
  }
  if(groups.Count>0){var best=groups.OrderByDescending(g=>g.Value.Count).First();result.Chain=best.Key;result.Frames=best.Value;}return result;
 }
}
public class Stats {
 public double Average,P95,P99,Max,Within,Rate;public int Episodes,Count;
 public static double Q(double[] sorted,double p){return sorted[(int)Math.Ceiling(p*sorted.Length)-1];}
 public static Stats Of(List<Frame> rows,int target){
  var s=new Stats{Count=rows.Count};if(rows.Count==0)return s;
  var v=rows.Select(x=>x.Ms).OrderBy(x=>x).ToArray();double budget=1000.0/target,sum=v.Sum();
  s.Average=1000*v.Length/sum;s.P95=Q(v,.95);s.P99=Q(v,.99);s.Max=v.Last();s.Within=100.0*v.Count(x=>x<=budget)/v.Length;
  var recent=new Queue<double>();bool active=false;double previous=-1;
  foreach(var row in rows){if(previous>=0&&row.T-previous>Math.Max(.5,row.Ms/1000+.1)){recent.Clear();active=false;}bool spike=recent.Count>=5&&row.Ms>2*Q(recent.OrderBy(x=>x).ToArray(),.5)&&row.Ms>budget;
   if(spike&&!active)s.Episodes++;active=spike;recent.Enqueue(row.Ms);if(recent.Count>30)recent.Dequeue();previous=row.T;}
  s.Rate=s.Episodes*60000.0/sum;return s;
 }
 public string Summary(){return Count==0?"Нет валидных кадров":String.Format("Средний FPS {0:F1}   ·   P95 {1:F1} мс   ·   P99 {2:F1} мс   ·   макс. {3:F1} мс\nВ бюджете {4:F1}%   ·   эпизодов {5}   ·   кадров {6}",Average,P95,P99,Max,Within,Episodes,Count);}
}
}
