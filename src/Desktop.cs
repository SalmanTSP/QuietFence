using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Collections.Generic;

[assembly: AssemblyTitle("QuietFence")]
[assembly: AssemblyProduct("QuietFence")]
[assembly: AssemblyCompany("SalmanTSP")]
[assembly: AssemblyCopyright("© SalmanTSP")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace QuietFence {
internal class Desktop : Form {
    readonly TextBox rules=Editor(), exceptions=Editor();
    readonly Label state=new Label(), foot=new Label();
    readonly TabControl tabs=new TabControl();
    readonly Color ink=Color.FromArgb(8,44,47), mint=Color.FromArgb(108,235,185);
    readonly Func<string> read;
    internal Desktop(Func<string> reader) {
        read=reader; Text="QuietFence  •  SalmanTSP"; Font=new Font("Segoe UI",10);
        MinimumSize=new Size(740,540); Size=new Size(920,660); StartPosition=FormStartPosition.CenterScreen;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); BackColor=Color.White;
        var head=new Panel{Dock=DockStyle.Top,Height=88,BackColor=ink};
        var art=new PictureBox{Location=new Point(16,12),Size=new Size(64,64),SizeMode=PictureBoxSizeMode.Zoom,Image=Icon.ToBitmap()};head.Controls.Add(art);
        head.Controls.Add(new Label{Text="QuietFence",AutoSize=true,Location=new Point(90,8),Font=new Font("Segoe UI",24,FontStyle.Bold),ForeColor=Color.White});
        head.Controls.Add(new Label{Text="ДОМЕННЫЙ ФИЛЬТР   /   SalmanTSP",AutoSize=true,Location=new Point(94,57),ForeColor=mint});
        var main=new Panel{Dock=DockStyle.Fill,Padding=new Padding(18)};
        state.Dock=DockStyle.Top;state.Height=36;state.Font=new Font(Font,FontStyle.Bold);
        AddTab("Блокировка","Один домен на строку. Можно вставить блокирующие записи hosts.",rules);
        AddTab("Исключения","Эти точные имена будут исключены из выбранного набора.",exceptions);
        tabs.Dock=DockStyle.Fill;
        var tools=new FlowLayoutPanel{Dock=DockStyle.Top,Height=44};
        Button(tools,"Импорт списка",Import);Button(tools,"Сохранить список",Export);Button(tools,"Добавить базовый набор",()=>{var d=Rules.Parse(rules.Text);d.UnionWith(Rules.Defaults);rules.Lines=d.ToArray();});
        var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=52};
        Button(actions,"Предпросмотр и применение",()=>Preview(false)).BackColor=mint;
        Button(actions,"Снять блокировку",()=>Preview(true));Button(actions,"Проверить домен",Check);
        foot.Dock=DockStyle.Bottom;foot.Height=44;foot.ForeColor=Color.DarkSlateGray;foot.Text="Настройки вступают в силу после применения. Правила действуют и при закрытом окне.";
        main.Controls.Add(tabs);main.Controls.Add(tools);main.Controls.Add(state);main.Controls.Add(actions);main.Controls.Add(foot);
        Controls.Add(main);Controls.Add(head);
        var snap=new Rules.Snapshot(read());rules.Lines=snap.Active.Count==0?Rules.Defaults:snap.Active.ToArray();Status(snap);
    }
    static TextBox Editor(){return new TextBox{Dock=DockStyle.Fill,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,MaxLength=16000000,Font=new Font("Consolas",10),AcceptsReturn=true};}
    void AddTab(string title,string hint,TextBox editor){
        var page=new TabPage(title){Padding=new Padding(12),BackColor=Color.White};
        page.Controls.Add(editor);page.Controls.Add(new Label{Text=hint,Dock=DockStyle.Top,Height=30});tabs.TabPages.Add(page);
    }
    void Status(Rules.Snapshot s){state.Text=s.Active.Count==0?"Фильтр выключен":"Фильтр включён   •   доменов в hosts: "+s.Active.Count;}
    void Error(Exception e){MessageBox.Show(this,e.Message,"QuietFence",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    Button Button(Control panel,string text,Action action){var b=new Button{Text=text,AutoSize=true,Height=34,Padding=new Padding(6,2,6,2),FlatStyle=FlatStyle.Flat};b.Click+=delegate{try{action();}catch(Exception e){Error(e);}};panel.Controls.Add(b);return b;}
    SortedSet<string> Selected(){var names=Rules.Parse(rules.Text);names.ExceptWith(Rules.Parse(exceptions.Text));return names;}
    void Import(){
        using(var dialog=new OpenFileDialog{Title="Добавить домены из файла",Filter="Списки доменов|*.txt;*.hosts;hosts|Все файлы|*.*"}){
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            if(new FileInfo(dialog.FileName).Length>16*1024*1024)throw new IOException("Максимальный размер списка — 16 МБ.");
            var editor=tabs.SelectedIndex==1?exceptions:rules;var names=Rules.Parse(editor.Text);names.UnionWith(Rules.Parse(File.ReadAllText(dialog.FileName)));
            if(names.Count>100000)throw new IOException("В списке больше 100 000 доменов.");editor.Lines=names.ToArray();
        }
    }
    void Export(){using(var d=new SaveFileDialog{Filter="Список доменов|*.txt",FileName="quietfence-domains.txt"}){if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllLines(d.FileName,Selected());}}
    void Check(){
        using(var f=new Form{Text="Проверка точного домена",Size=new Size(510,180),StartPosition=FormStartPosition.CenterParent,Font=Font}){
            var box=new TextBox{Dock=DockStyle.Top};var answer=new Label{Dock=DockStyle.Fill,Padding=new Padding(8)};
            var b=new Button{Text="Проверить",Dock=DockStyle.Top};b.Click+=delegate{try{string d=Rules.Domain(box.Text);var s=new Rules.Snapshot(read());answer.Text=s.Active.Contains(d)?"Есть в активной секции QuietFence.":s.Existing.Contains(d)?"В hosts есть сторонняя запись для этого домена.":"В hosts нет правила для этого домена.";}catch(Exception e){answer.Text=e.Message;}};
            f.Controls.Add(answer);f.Controls.Add(b);f.Controls.Add(box);f.AcceptButton=b;f.ShowDialog(this);
        }
    }
    void Preview(bool disable){
        string before=read();var snap=new Rules.Snapshot(before);
        var desired=disable?new SortedSet<string>():Selected();int skipped=desired.Count(snap.Existing.Contains);
        if(!disable&&desired.Count==0)throw new IOException("Выбери домены для блокировки. Для отключения есть отдельная кнопка.");
        string after=snap.Render(desired);var next=new Rules.Snapshot(after);
        if(!disable&&next.Active.Count==0)throw new IOException("Все домены уже заданы сторонними записями hosts.");
        Status(snap);
        if(before==after){foot.Text="Изменений нет.";return;}
        var add=next.Active.Except(snap.Active).ToArray();var del=snap.Active.Except(next.Active).ToArray();
        using(var f=new Form{Text="Предпросмотр изменений",Size=new Size(660,500),MinimumSize=new Size(500,350),StartPosition=FormStartPosition.CenterParent,Font=Font}){
            var list=Editor();list.ReadOnly=true;list.Lines=add.Select(x=>"+  "+x).Concat(del.Select(x=>"−  "+x)).Take(3000).ToArray();
            var summary=new Label{Dock=DockStyle.Top,Height=65,Text=String.Format("Добавить: {0}   Снять: {1}   Пропустить сторонних: {2}\r\nПоказаны первые 3000 изменений. До записи будет создана резервная копия.",add.Length,del.Length,skipped)};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48};var ok=Button(bar,"Применить к Windows",()=>f.DialogResult=DialogResult.OK);ok.BackColor=mint;var cancel=Button(bar,"Отмена",()=>f.DialogResult=DialogResult.Cancel);f.CancelButton=cancel;
            f.Padding=new Padding(12);f.Controls.Add(list);f.Controls.Add(summary);f.Controls.Add(bar);if(f.ShowDialog(this)!=DialogResult.OK)return;
        }
        var backup=Hosts.Write(Hosts.PathName,before,after);Status(new Rules.Snapshot(read()));
        foot.Text=(Hosts.DnsFlushResolverCache()?"Изменения применены. ":"Применено. Может потребоваться перезапуск браузера. ")+"Копия: "+Path.GetFileName(backup);
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{Application.Run(new Desktop(()=>Hosts.Read(Hosts.PathName)));}catch(Exception e){MessageBox.Show(e.Message,"QuietFence",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
}
