using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
namespace QPro {
internal class Report:Form {
 readonly Session s;readonly Track track;readonly Chart plot=new Chart{Dock=DockStyle.Fill};
 readonly Label summary=new Label{Dock=DockStyle.Top,Height=175};readonly ComboBox marks=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=260};
 readonly NumericUpDown span=new NumericUpDown{Minimum=1,Maximum=14400,Value=25};double start;
 internal Report(string dir,bool last){s=Session.Load(dir);track=Track.Read(dir,s);Text="Разбор сессии · QuietFence Pro";Size=new Size(1000,620);Font=new Font("Segoe UI",10);Padding=new Padding(14);
  var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=80,AutoScroll=true};bar.Controls.Add(marks);bar.Controls.Add(new Label{Text="Окно, с",AutoSize=true});bar.Controls.Add(span);
  UI.Btn(bar,"◀",()=>{start=Math.Max(0,start-(double)span.Value/2);Draw();});UI.Btn(bar,"▶",()=>{start=Math.Min(Math.Max(0,s.Duration-1),start+(double)span.Value/2);Draw();});UI.Btn(bar,"HTML",()=>Export(true));UI.Btn(bar,"CSV",()=>Export(false));
  plot.ChartAreas.Add("time");plot.ChartAreas[0].AxisX.Title="Время с начала сессии, с";plot.ChartAreas[0].AxisY.Title="Время, мс";plot.Legends.Add("sources");
  Controls.Add(plot);Controls.Add(summary);Controls.Add(bar);
  marks.Items.Add("Начало сессии");foreach(var m in s.Marks)marks.Items.Add(m.T.ToString("F1")+" с · "+m.Kind);
  marks.SelectedIndexChanged+=delegate{start=marks.SelectedIndex>0?Math.Max(0,s.Marks[marks.SelectedIndex-1].T-15):0;Draw();};span.ValueChanged+=delegate{Draw();};marks.SelectedIndex=last&&s.Marks.Count>0?s.Marks.Count:0;
 }
 static string F(double x){return x.ToString("0.###",CultureInfo.InvariantCulture);}
 string Network(List<Sample> samples){int segment=0;string prev=null;var groups=samples.Where(x=>x.Sent).GroupBy(x=>{if(x.Route!=prev){segment++;prev=x.Route;}return segment;}).ToList();return String.Join(" | ",groups.Select((g,i)=>{var r=g.Where(x=>x.Rtt.HasValue).Select(x=>x.Rtt.Value).OrderBy(x=>x).ToArray();return "Маршрут "+(i+1)+" · ICMP "+r.Length+"/"+g.Count()+(r.Length==0?"":" · медиана/P95 "+F(Stats.Q(r,.5))+"/"+F(Stats.Q(r,.95))+" мс · разброс P95−P50 "+F(Stats.Q(r,.95)-Stats.Q(r,.5))+" мс");}));}
 string Finding(List<Frame> rows){if(rows.Count==0)return "Кадры не получены. Проверь доступ к ETW и наличие PresentMon.exe.";var stats=Stats.Of(rows,s.Target);return stats.Episodes>0?"Есть локальные скачки времени кадра. Для проверки повтори тот же маршрут с одной изменённой настройкой.":"Критерий скачка не сработал. Если рывок повторится, сопоставь момент со встроенной телеметрией игры.";}
 void Draw(){double end=start+(double)span.Value;var rows=track.Frames.Where(x=>x.T>=start&&x.T<=end).ToList();var samples=s.Samples.Where(x=>x.T>=start&&x.T<=end).ToList();
  summary.Text=Stats.Of(rows,s.Target).Summary()+"\n"+Finding(rows)+"\n"+(s.Probe==""?"Сеть выключена":s.Probe+" · "+Network(samples));
  var picked=marks.SelectedIndex>0?s.Marks[marks.SelectedIndex-1]:null;
  if(picked!=null){var close=samples.OrderBy(x=>Math.Abs(x.T-picked.T)).FirstOrDefault();summary.Text+="\n"+picked.Kind+" "+picked.Note+"  ·  ближайшая проба Windows: "+(close==null?"нет":String.Format("{0:F1} с · CPU процесса {1:F1}% · RAM процесса {2:F0} МиБ",close.T,close.Cpu,close.Memory));if(close!=null)summary.Text+=String.Format("\nДоступная RAM {0:F0} МиБ · I/O процесса чтение/запись {1:F1}/{2:F1} МиБ/с",close.FreeMB,close.ReadMBs,close.WriteMBs);}
  summary.Text+="\nПоток вывода "+track.Chain+" · точки: максимумы внутри интервалов экрана.";
  plot.Series.Clear();var area=plot.ChartAreas[0];area.AxisX.Minimum=start;area.AxisX.Maximum=end;area.AxisX.LabelStyle.Format="0.##";area.AxisX.StripLines.Clear();
  foreach(var m in s.Marks.Where(x=>x.T>=start&&x.T<=end))area.AxisX.StripLines.Add(new StripLine{IntervalOffset=m.T,StripWidth=.03,BackColor=Color.DarkOrange});
  // Peak per horizontal bucket keeps the longest frame visible when zoomed out. Points leave gaps in missing data.
  foreach(var def in new[]{"Кадр приложения","Показ на дисплее","GPU Busy"}){var series=plot.Series.Add(def);series.ChartType=SeriesChartType.FastPoint;series.MarkerSize=3;
   foreach(var bucket in rows.GroupBy(x=>(int)((x.T-start)*900/(end-start)))){var values=bucket.Select(x=>new{Frame=x,Value=def=="GPU Busy"?x.Gpu:def=="Показ на дисплее"?x.Display:(double?)x.Ms}).Where(v=>v.Value.HasValue&&v.Value>0).OrderByDescending(v=>v.Value).FirstOrDefault();if(values!=null)series.Points.AddXY(values.Frame.T,values.Value.Value);}}
 }
 void Export(bool html){using(var d=new SaveFileDialog{Filter=html?"HTML|*.html":"CSV|*.csv",FileName=html?"QuietFence-report.html":"QuietFence-frames.csv"}){if(d.ShowDialog(this)!=DialogResult.OK)return;using(var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){if(!html){w.WriteLine("time_s,app_frame_ms,display_ms,gpu_busy_ms");foreach(var r in track.Frames)w.WriteLine(F(r.T)+","+F(r.Ms)+","+(r.Display.HasValue?F(r.Display.Value):"")+","+(r.Gpu.HasValue?F(r.Gpu.Value):""));return;}
  w.WriteLine("<!doctype html><meta charset=utf-8><title>QuietFence Pro</title><style>body{max-width:760px;margin:5vh auto;padding:20px;font:18px system-ui;color:#173b36}section{border-top:1px solid #aac;padding:12px 0}</style><h1>QuietFence Pro</h1><p>Отчёт сессии · целевой FPS "+s.Target+"</p>");
  w.WriteLine("<p>"+WebUtility.HtmlEncode(Stats.Of(track.Frames,s.Target).Summary())+"</p>");foreach(var m in s.Marks){var rows=track.Frames.Where(x=>x.T>=m.T-15&&x.T<=m.T+10).ToList();w.WriteLine("<section><h2>Отметка "+F(m.T)+" с</h2><p>"+WebUtility.HtmlEncode(Stats.Of(rows,s.Target).Summary())+"</p><p>"+WebUtility.HtmlEncode(Finding(rows))+"</p>"+WebUtility.HtmlEncode(Network(s.Samples.Where(x=>x.T>=m.T-15&&x.T<=m.T+10).ToList()))+"</section>");}
  w.WriteLine("<p>Замеры ETW · основной поток по числу кадров. Системные пробы приблизительно раз в секунду. Контрольный ICMP и игровое соединение измеряются отдельно.</p>");}}}
}
}
