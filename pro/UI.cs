using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("QuietFence Pro")]
[assembly:AssemblyCompany("SalmanTSP")]
[assembly:AssemblyVersion("2.0.0.0")]
namespace QPro {
internal class UI:Form {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 readonly TabControl tabs=new TabControl{Dock=DockStyle.Fill};
 readonly ComboBox game=new ComboBox{Width=175,Text="cs2"},key=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},kind=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 readonly NumericUpDown fps=Num(144,1000),offsetA=Num(0,14400),offsetB=Num(0,14400),length=Num(60,14400);
 readonly TextBox scene=new TextBox{Width=240},ip=new TextBox{Width=150,Text="1.1.1.1"},note=new TextBox{Width=230},change=new TextBox{Width=245};
 readonly CheckBox online=new CheckBox{Text="Контрольный ICMP",AutoSize=true};
 readonly Label status=new Label{AutoSize=true},info=new Label{AutoSize=true},comp=new Label{AutoSize=true};
 readonly ListBox history=new ListBox{Width=575,Height=210};readonly ComboBox a=new ComboBox{Width=235,DropDownStyle=ComboBoxStyle.DropDownList},b=new ComboBox{Width=235,DropDownStyle=ComboBoxStyle.DropDownList};
 readonly Timer timer=new Timer{Interval=1000};Recorder rec;bool armed=true,hot;string latest;
 static NumericUpDown Num(int value,int max){return new NumericUpDown{Minimum=value==0?0:1,Maximum=max,Value=value,Width=75};}
 internal static Button Btn(Control c,string text,Action action){var btn=new Button{Text=text,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(5,3,5,3),BackColor=Color.White};btn.Click+=delegate{try{action();}catch(Exception e){MessageBox.Show(e.Message,"QuietFence Pro");}};c.Controls.Add(btn);return btn;}
 static void Row(Control p,string caption,params Control[] c){var row=new FlowLayoutPanel{AutoSize=true,WrapContents=true,MaximumSize=new Size(850,0),Margin=new Padding(0,5,0,5)};if(caption!="")row.Controls.Add(new Label{Text=caption,AutoSize=true,Margin=new Padding(3,8,8,0)});row.Controls.AddRange(c);p.Controls.Add(row);}
 FlowLayoutPanel Page(string name){var t=new TabPage(name){BackColor=Color.White};tabs.TabPages.Add(t);var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(16)};t.Controls.Add(p);return p;}
 internal UI(bool test=false){
  Text="QuietFence Pro · SalmanTSP";Font=new Font("Segoe UI",10);Size=new Size(970,720);MinimumSize=new Size(740,540);StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);var head=new Panel{Dock=DockStyle.Top,Height=88,BackColor=Color.FromArgb(8,41,46)};
  head.Controls.Add(new PictureBox{Location=new Point(16,12),Size=new Size(64,64),SizeMode=PictureBoxSizeMode.Zoom,Image=Icon.ToBitmap()});head.Controls.Add(new Label{Location=new Point(94,8),AutoSize=true,ForeColor=Color.White,Font=new Font("Segoe UI",23,FontStyle.Bold),Text="QuietFence Pro"});head.Controls.Add(new Label{Location=new Point(98,54),AutoSize=true,ForeColor=Color.Aquamarine,Text="ИГРОВЫЕ СЕССИИ   /   SalmanTSP"});Controls.Add(tabs);Controls.Add(head);
  var now=Page("Сейчас");game.DropDown+=delegate{string txt=game.Text;game.Items.Clear();foreach(var proc in Process.GetProcesses()){using(proc){try{if(proc.MainWindowHandle!=IntPtr.Zero)game.Items.Add(proc.ProcessName+" #"+proc.Id);}catch{}}}game.Text=txt;};
  var browse=new Button{Text="Выбрать EXE",AutoSize=true};browse.Click+=delegate{using(var dlg=new OpenFileDialog{Filter="Программа|*.exe"})if(dlg.ShowDialog()==DialogResult.OK)game.Text=Path.GetFileNameWithoutExtension(dlg.FileName);};
  Row(now,"Игра",game,browse);Row(now,"Целевой FPS",fps);Row(now,"Сцена, разрешение, лимит / Гц (вручную)",scene);Row(now,"Проба до IP",online,ip);ip.Enabled=false;online.CheckedChanged+=delegate{ip.Enabled=online.Checked;};
  key.Items.AddRange(new[]{"Ctrl + Alt + F8","Ctrl + Alt + F9","Ctrl + Alt + F10"});key.SelectedIndex=0;Row(now,"Запомнить лаг",key);key.SelectedIndexChanged+=delegate{Bind();};
  kind.Items.AddRange(new[]{"Рывок","Меню","Загрузка","Компиляция шейдеров","Геймплей","HUD CS2 (вручную)"});kind.SelectedIndex=0;Row(now,"Отметка / наблюдение",kind,note);
  var buttons=new FlowLayoutPanel{AutoSize=true};Btn(buttons,"Поставить отметку",()=>MarkNow(false));Btn(buttons,"Остановить / ждать игру",()=>{if(rec!=null){Stop();armed=false;}else armed=!armed;UpdateStatus();});Btn(buttons,"Разобрать последний рывок",()=>OpenReport(latest,true));now.Controls.Add(buttons);Row(now,"",status);Row(now,"",info);
  now.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(650,0),Text="CS2 → Настройки → Игра → Телеметрия. При повторении рывка отметь время и показания HUD. Пинг контрольного узла и доставка пакетов матча — отдельные источники."});
  var h=Page("Сессии");Row(h,"История на этом ПК",history);var hb=new FlowLayoutPanel{AutoSize=true};Btn(hb,"Открыть отчёт",()=>OpenReport(Selected(history.SelectedItem),false));Btn(hb,"Удалить выбранную",()=>Delete(false));Btn(hb,"Очистить историю",()=>Delete(true));h.Controls.Add(hb);
  var cp=Page("Сравнение");Row(cp,"До",a,offsetA);Row(cp,"После",b,offsetB);Row(cp,"Начало участков указано в секундах. Длительность, с",length);Row(cp,"Что менялось (вручную)",change);Btn(cp,"Сравнить участки",Compare);Row(cp,"",comp);
  var filter=Page("Фильтр доменов");filter.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(650,0),Text="Отдельный модуль QuietFence Classic управляет доменными правилами. Для изменения hosts Windows запросит права администратора. Игровая диагностика работает отдельно."});Btn(filter,"Открыть фильтр доменов",()=>Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"QuietFence.exe")){UseShellExecute=true}));
  if(!test){Recorder.Prune();RefreshList();Shown+=delegate{Bind();timer.Start();};timer.Tick+=delegate{try{Tick();}catch(Exception e){armed=false;try{Stop();}catch{}status.Text="Запись остановлена: "+e.Message;}};
   SystemEvents.PowerModeChanged+=Power;FormClosing+=delegate{timer.Stop();SystemEvents.PowerModeChanged-=Power;UnregisterHotKey(Handle,1);Stop();};}
  UpdateStatus();
 }
 void Bind(){UnregisterHotKey(Handle,1);hot=RegisterHotKey(Handle,1,0x4003,(uint)((int)Keys.F8+key.SelectedIndex));UpdateStatus();}
 void Power(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Suspend&&IsHandleCreated)BeginInvoke((Action)(()=>Stop()));}
 protected override void WndProc(ref Message m){base.WndProc(ref m);if(m.Msg==0x312&&m.WParam.ToInt32()==1){try{MarkNow(true);}catch(Exception e){status.Text=e.Message;}}}
 void MarkNow(bool lag){if(rec!=null){rec.Mark(lag?"Рывок":kind.Text,lag?"":note.Text);info.Text="Отметка сохранена · "+rec.S.Now().ToString("F1")+" с";}}
 void UpdateStatus(){status.Text=(rec!=null?(rec.Issue==null?"Запись · ":"Запись с ограничениями · ")+rec.S.Game+" · "+rec.S.Now().ToString("F0")+" с":armed?"Ожидание игры":"Готов отчёт / ожидание выключено")+"   |   "+(hot?key.Text:"Горячая клавиша недоступна: выбери другую");
  if(rec!=null&&rec.Issue!=null)info.Text=rec.Issue;else if(rec==null)info.Text=File.Exists(Recorder.PM)?"PresentMon в комплекте · доступ к ETW проверяется при захвате.":"PresentMon.exe отсутствует · доступен ограниченный режим.";}
 void Tick(){if(rec!=null){if(rec.Game.HasExited){Stop();}else if(rec.Limit()){Stop();armed=false;}else rec.Tick();UpdateStatus();return;}if(!armed)return;
  string[] parts=game.Text.Split('#');string name=Path.GetFileNameWithoutExtension(parts[0].Trim());if(String.IsNullOrEmpty(name))return;
  var found=Process.GetProcessesByName(name);int picked;Process chosen=null;
  if(parts.Length==2&&int.TryParse(parts[1],out picked))chosen=found.FirstOrDefault(x=>x.Id==picked);else if(found.Length==1)chosen=found[0];
  foreach(var proc in found)if(proc!=chosen)proc.Dispose();if(chosen==null){if(found.Length>1)info.Text="Несколько процессов. Выбери игру с PID в списке.";return;}
  IPAddress target;if(online.Checked&&!IPAddress.TryParse(ip.Text.Trim(),out target)){chosen.Dispose();info.Text="Укажи числовой IP контрольного узла.";return;}
  rec=new Recorder(chosen,(int)fps.Value,scene.Text,online.Checked?ip.Text.Trim():"");UpdateStatus();
 }
 void Stop(){if(rec==null)return;var old=rec;rec=null;old.Stop();latest=old.Dir;Recorder.Prune();RefreshList();UpdateStatus();}
 void RefreshList(){Directory.CreateDirectory(Recorder.Root);var dirs=Directory.GetDirectories(Recorder.Root).Where(x=>rec==null||x!=rec.Dir).OrderByDescending(x=>x).Select(Path.GetFileName).ToArray();
 foreach(var list in new[]{a,b}){list.Items.Clear();list.Items.AddRange(dirs);if(dirs.Length>0)list.SelectedIndex=0;}if(dirs.Length>1)a.SelectedIndex=1;history.Items.Clear();history.Items.AddRange(dirs);if(dirs.Length>0)history.SelectedIndex=0;latest=dirs.Length==0?null:Selected(dirs[0]);}
 string Selected(object item){if(item==null)throw new IOException("Сначала выбери сессию.");return Path.Combine(Recorder.Root,item.ToString());}
 void OpenReport(string dir,bool last){if(dir==null)throw new IOException("Завершённых сессий пока нет.");using(var f=new Report(dir,last))f.ShowDialog(this);}
 void Delete(bool all){if(history.Items.Count==0)return;if(MessageBox.Show(all?"Удалить всю завершённую историю?":"Удалить выбранную сессию?","QuietFence Pro",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  foreach(string dir in (all?history.Items.Cast<string>().ToArray():new[]{history.SelectedItem.ToString()})){Directory.Delete(Selected(dir),true);}RefreshList();}
 void Compare(){if(a.Text==b.Text)throw new IOException("Выбери две разные сессии.");var sa=Session.Load(Selected(a.SelectedItem));var sb=Session.Load(Selected(b.SelectedItem));
  int seconds=(int)length.Value;var left=Window(a,sa,(int)offsetA.Value,seconds);var right=Window(b,sb,(int)offsetB.Value,seconds);
  comp.Text=change.Text+"\nP99: "+Delta(left.P99,right.P99,"мс")+"\nЭпизодов/мин: "+Delta(left.Rate,right.Rate,"")+"\nВ бюджете: "+Delta(left.Within,right.Within,"%")+"\nДо: "+sa.Scene+" · "+sa.Target+" FPS\nПосле: "+sb.Scene+" · "+sb.Target+" FPS\nСопоставляй одинаковые сцены. Повтори прогоны для проверки результата.";}
 Stats Window(ComboBox box,Session s,int from,int len){if(from+len>s.Duration)throw new IOException("Выбери участки, целиком входящие в обе записи.");var rows=Track.Read(Selected(box.SelectedItem),s).Frames.Where(x=>x.T>=from&&x.T<from+len).ToList();if(rows.Count==0)throw new IOException("В выбранном участке нет кадров.");return Stats.Of(rows,s.Target);}
 static string Delta(double a,double b,string unit){return String.Format("{0:F2} → {1:F2} {2}   Δ {3:+0.00;-0.00;0}   ({4})",a,b,unit,b-a,a==0?"—":((b-a)*100/a).ToString("+0.0;-0.0;0")+"%");}
 [STAThread] public static void Main(string[] args){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);try{
 if(args.Length==1&&args[0]=="--smoke"){Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);SelfTest.Run();return;}
 using(var gate=new System.Threading.Mutex(true,"Local\\QuietFencePro-"+System.Diagnostics.Process.GetCurrentProcess().SessionId,out boolNew)){if(!boolNew)return;Application.Run(new UI());}
 }catch(Exception e){if(args.Contains("--smoke")){System.IO.File.WriteAllText("smoke-error.txt",e.ToString());Environment.Exit(1);}else MessageBox.Show(e.Message,"QuietFence Pro");}}
 static bool boolNew;
}
}
