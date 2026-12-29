using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        bool first;
        using (var mutex = new Mutex(true, @"Local\TrainerShelf_85cb4ff9", out first))
        {
            if (!first) { MessageBox.Show("修改器书架已在运行。请从任务栏切换到已打开的窗口。"); return; }
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TrainerShelf");
            string file=Path.Combine(dir,"library-v3.xml");
            string previous=Path.Combine(dir,"library-v2.xml");
            try { Application.Run(new Shelf(Catalog.Read(File.Exists(file)?file:File.Exists(previous)?previous:Path.Combine(dir,"library.xml")), file)); }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message + "\n\n数据路径：" + file,
                "修改器书架无法运行", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}

partial class Shelf : Form
{
    static readonly Color Navy = Color.FromArgb(16,35,57), Ink = Color.FromArgb(24,44,64),
        Muted = Color.FromArgb(78,99,119), Line = Color.FromArgb(223,231,237),
        Soft = Color.FromArgb(242,246,249), Teal = Color.FromArgb(0,112,92),
        Mint = Color.FromArgb(222,247,240), Amber = Color.FromArgb(154,75,7);
    const AnchorStyles Wide = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
    const AnchorStyles RightTop = AnchorStyles.Top | AnchorStyles.Right;
    readonly Catalog data;
    readonly string storage;
    readonly DownloadLibrary library;
    readonly Button manage;
    readonly ToolTip tips = new ToolTip { AutoPopDelay = 12000 };
    readonly float scale;
    readonly Font small, normal, bold, title, big;
    readonly Panel details, area;
    readonly Button all, old, local, confirmed, sync, check, choose, start, unlink, browse, download, mark;
    readonly Label name, english, source, comparison, pathLabel, checkedAt, hint, status, lastSync, empty, advice;
    readonly TextBox query;
    readonly ListBox results;
    readonly ComboBox versions, remote;
    enum View { All, Archives, Local, Confirmed }
    View view;
    bool updating, changing, dirty, downloading;
    Game Current { get { return results.SelectedItem as Game; } }
    int U(int unit) { return (int)Math.Round(unit * scale); }
    Font Face(int size, bool strong = false)
    {
        return new Font("Microsoft YaHei UI", U(size), strong ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }
    T Put<T>(Control parent, T ctl, int x, int y, int w, int h, AnchorStyles anchor = AnchorStyles.Top | AnchorStyles.Left) where T : Control
    {
        ctl.SetBounds(U(x), U(y), U(w), U(h));
        parent.Controls.Add(ctl);
        ctl.Anchor = anchor;
        return ctl;
    }
    Label TextAt(Control p, string s, int x, int y, int w, int h, Font f, Color color, AnchorStyles a = Wide)
    {
        return Put(p, new Label { UseMnemonic = false, Text = s, Font = f, ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, BackColor = Color.Transparent }, x,y,w,h,a);
    }
    Button Btn(Control p, string s, int x, int y, int w, int h, Action action, AnchorStyles a = AnchorStyles.Top | AnchorStyles.Left)
    {
        var b = Put(p, new Button { Text = s, Font = bold, ForeColor = Ink, BackColor = Soft,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false }, x,y,w,h,a);
        b.FlatAppearance.BorderSize = 0;
        b.Click += delegate { action(); };
        return b;
    }
    void Rule(Control p, int y) { Put(p,new Panel {BackColor=Line},26,y,494,1,Wide); }
    public Shelf(Catalog catalog, string file)
    {
        data = catalog; storage = file;
        library = new DownloadLibrary(data,storage);
        using (Graphics graphics = CreateGraphics()) scale = graphics.DpiX / 96f;
        small=Face(13); normal=Face(14); bold=Face(14,true); title=Face(21,true); big=Face(25,true);
        AutoScaleMode = AutoScaleMode.None;
        Font = normal; Text = "修改器书架 2.2  ·  Trainer Shelf";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Line;
        ClientSize = new Size(U(946),U(700));
        MinimumSize = SizeFromClientSize(new Size(U(860),U(476)));
        var top = Put(this,new Panel {BackColor=Navy},0,0,946,70,Wide);
        Put(top,new PictureBox { Image=Icon.ToBitmap(), SizeMode=PictureBoxSizeMode.Zoom },21,17,36,36);
        TextAt(top,"修改器书架",68,8,222,32,title,Color.White);
        TextAt(top,"TRAINER SHELF    /    非官方工具",69,38,309,21,small,Color.FromArgb(154,201,207));
        lastSync = TextAt(top,"",333,18,330,34,small,Color.FromArgb(196,214,224),Wide);
        lastSync.TextAlign = ContentAlignment.MiddleRight;
        manage=Btn(top,"下载管理",678,16,130,38,()=>ShowDownloads(null),RightTop);
        tips.SetToolTip(manage,library.Root);
        sync = Btn(top,"同步目录",819,16,106,38,()=>Sync(true),RightTop);
        sync.BackColor = Color.FromArgb(125,232,203);
        var left = Put(this,new Panel {BackColor=Color.White},0,70,369,590,AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left);
        TextAt(left,"搜索游戏  /  中文、英文或别名",18,10,330,27,small,Muted);
        var box = Put(left,new Panel { BackColor=Soft },18,42,333,40);
        query=Put(box,new TextBox { Font=Face(16), BorderStyle=BorderStyle.None, BackColor=Soft,
            ForeColor=Ink, AccessibleName="搜索游戏", TabIndex=0 },11,8,268,26);
        Btn(box,"清空",278,1,54,38,()=>{ query.Clear(); query.Focus(); }).ForeColor=Muted;
        all=Btn(left,"全部",18,95,97,35,()=>Filter(View.All));
        old=Btn(left,"归档",119,95,88,35,()=>Filter(View.Archives));
        local=Btn(left,"已导入",211,95,77,35,()=>Filter(View.Local));
        confirmed=Btn(left,"自测",292,95,59,35,()=>Filter(View.Confirmed));
        tips.SetToolTip(confirmed,"只显示你自己确认过免费、独立运行的本地条目");
        results=Put(left,new ListBox { BorderStyle=BorderStyle.None, DrawMode=DrawMode.OwnerDrawFixed,
            ItemHeight=U(62), IntegralHeight=false, AccessibleName="游戏列表", DisplayMember="Label" },
            0,143,369,447,Wide|AnchorStyles.Bottom);
        results.DrawItem += DrawGame;
        results.SelectedIndexChanged += delegate { if (!changing) ShowGame(); };
        empty=TextAt(left,"",24,154,320,86,normal,Muted);
        empty.BringToFront();
        area=Put(this,new Panel {BackColor=Color.White,AutoScroll=true},370,70,576,590,Wide|AnchorStyles.Bottom);
        details=Put(area,new Panel {BackColor=Color.White},0,0,546,582);
        source=TextAt(details,"",26,14,310,28,small,Teal,AnchorStyles.Top|AnchorStyles.Left);
        Btn(details,"编辑别名",426,12,94,31,EditNames,RightTop).ForeColor=Muted;
        name=TextAt(details,"",25,46,496,40,big,Ink);
        english=TextAt(details,"",26,86,494,43,normal,Muted);
        download=Btn(details,"查找附件",26,138,145,42,Download);
        download.BackColor=Teal; download.ForeColor=Color.White;
        check=Btn(details,"查更新",178,138,78,42,Check);
        Btn(details,"官网 ↗",263,138,72,42,OpenPage);
        Btn(details,"验本地包",342,138,94,42,InspectLocal);
        advice=TextAt(details,"",26,184,494,44,small,Muted);
        Rule(details,231);
        TextAt(details,"选择附件",26,240,125,28,bold,Ink,AnchorStyles.Top|AnchorStyles.Left);
        checkedAt=TextAt(details,"",164,240,356,28,small,Muted);
        checkedAt.TextAlign=ContentAlignment.MiddleRight;
        remote=Put(details,new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Font=small,
            DropDownWidth=U(750),MaxDropDownItems=10,AccessibleName="要保存的公开附件"},26,275,494,32,Wide);
        remote.SelectedIndexChanged+=delegate { tips.SetToolTip(remote,remote.Text); };
        comparison=TextAt(details,"",26,311,494,42,bold,Teal);
        Rule(details,358);
        TextAt(details,"本地文件",26,368,106,32,bold,Ink,AnchorStyles.Top|AnchorStyles.Left);
        mark=Btn(details,"标记自测",196,368,117,31,Mark,RightTop);
        browse=Btn(details,"所在目录",322,368,95,31,Folder,RightTop);
        unlink=Btn(details,"移除关联",425,368,95,31,Remove,RightTop);
        pathLabel=TextAt(details,"",26,401,494,45,small,Muted);
        hint=TextAt(details,"本地版本",26,453,82,28,small,Muted,AnchorStyles.Top|AnchorStyles.Left);
        versions=Put(details,new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList,Font=small,
            DropDownWidth=U(640),MaxDropDownItems=9,AccessibleName="指定本地版本"},108,454,412,32,Wide);
        versions.SelectionChangeCommitted += delegate {
            var g = Current;
            if (g == null || !g.Local) return;
            g.Chosen = versions.SelectedIndex > 0 ? g.Editions[versions.SelectedIndex-1].Name : null;
            Persist(); Describe(g); results.Invalidate();
        };
        choose=Btn(details,"导入本地 EXE",26,502,196,45,Import);
        start=Btn(details,"启动修改器",234,502,196,45,Launch);
        TextAt(details,"「下载管理」可切换版本或删除下载。外部文件仅解除关联。",26,551,494,30,small,Muted);
        area.ClientSizeChanged += delegate {
            if (area.IsHandleCreated) area.BeginInvoke((Action)FitDetails);
        };
        FitDetails();
        var bottom = Put(this,new Panel {BackColor=Soft},0,660,946,40,AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom);
        status=TextAt(bottom,"",18,3,910,34,small,Muted);
        query.TextChanged += delegate { RefreshList(Current); };
        query.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape) { query.Clear(); e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Down && Current!=null) { results.Focus(); e.SuppressKeyPress=true; }
        };
        KeyPreview = true;
        KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.Control && e.KeyCode==Keys.F) { query.Focus(); query.SelectAll(); e.SuppressKeyPress=true; }
        };
        Shown += delegate {
            query.Focus();
            if ((DateTime.Now-data.Synced).TotalHours >= 24) Sync(false);
        };
        FormClosing += delegate(object sender, FormClosingEventArgs e) {
            if(downloading && e.CloseReason==CloseReason.UserClosing && MessageBox.Show(this,
                "正在下载，退出会放弃本次下载。仍要退出吗？","修改器书架",MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) { e.Cancel=true; return; }
            if (dirty && !Persist() && MessageBox.Show(this,"更改未保存，仍要退出吗？","修改器书架",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) e.Cancel=true;
        };
        Filter(View.All); Stamp(); Note("Ctrl + F 搜索。主站按游戏列出，旧站按归档包列出；同一游戏可能有多条。",false);
        var screen=Screen.FromControl(this).WorkingArea;
        Size=new Size(Math.Min(Width,screen.Width), Math.Min(Height,screen.Height));
    }
    void FitDetails()
    {
        int width=area.Width-(area.Height<details.Height ? SystemInformation.VerticalScrollBarWidth : 0);
        details.Width=Math.Max(U(432),width);
        area.PerformLayout();
    }
    void DrawGame(object sender, DrawItemEventArgs e)
    {
        if (e.Index<0 || e.Index>=results.Items.Count) return;
        var g=(Game)results.Items[e.Index];
        bool active=(e.State & DrawItemState.Selected)!=0;
        Rectangle r=e.Bounds;
        using (var brush=new SolidBrush(active?Mint:Color.White)) e.Graphics.FillRectangle(brush,r);
        if (active) using (var brush=new SolidBrush(Teal)) e.Graphics.FillRectangle(brush,0,r.Top,U(4),r.Height);
        const TextFormatFlags flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
        string cn=String.IsNullOrWhiteSpace(g.Aliases) ? g.Title : g.Aliases;
        TextRenderer.DrawText(e.Graphics,cn,bold,new Rectangle(U(17),r.Y+U(5),r.Width-U(100),U(26)),active?Teal:Ink,flags);
        string tag=g.Newer?"有新版":g.Confirmed?"自测免费":g.Local?(library.Active(g)!=null?"已下载":"已导入"):
            g.OnDisk?"已入库":g.Archive?"旧归档":"主站";
        TextRenderer.DrawText(e.Graphics,tag,small,new Rectangle(r.Width-U(80),r.Y+U(5),U(65),U(26)),
            g.Newer?Amber:g.OnDisk||g.Archive?Teal:Muted,flags|TextFormatFlags.Right);
        TextRenderer.DrawText(e.Graphics,g.Title,small,new Rectangle(U(17),r.Y+U(29),r.Width-U(32),U(26)),Muted,flags);
    }
    void Filter(View mode)
    {
        view=mode;
        Button[] tabs={all,old,local,confirmed};
        for(int i=0;i<tabs.Length;i++) {
            tabs[i].BackColor=i==(int)view?Navy:Soft;
            tabs[i].ForeColor=i==(int)view?Color.White:Muted;
        }
        RefreshList(Current);
    }
    void RefreshList(Game keep)
    {
        string[] tokens=query.Text.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Select(Game.Key).Where(k=>k.Length>0).ToArray();
        var hits=data.Games.Where(g=>(view==View.All || (view==View.Archives && g.Archive)
            || (view==View.Local && g.OnDisk) || (view==View.Confirmed && g.Local && g.Confirmed)) && g.Matches(tokens)).ToArray();
        if (tokens.Length>0) hits=hits.OrderByDescending(g=>Game.Key(g.Label)==tokens[0] || Game.Key(g.Title)==tokens[0]).ToArray();
        int count=data.Games.Count(g=>g.OnDisk);
        manage.Text="下载管理  "+data.Games.Sum(g=>g.Downloads.Count);
        all.Text="全部 "+data.Games.Count; old.Text="归档 "+data.Games.Count(g=>g.Archive); local.Text="本地 "+count;
        changing=true;
        results.BeginUpdate(); results.Items.Clear(); results.Items.AddRange(hits);
        int selected=Array.IndexOf(hits,keep);
        if(hits.Length>0) results.SelectedIndex=Math.Max(0,selected);
        results.EndUpdate(); changing=false;
        empty.Visible=hits.Length==0;
        empty.Text=view==View.Confirmed ? "没有匹配的自测条目。\n确认本地程序免费独立运行后，点击「标记自测」。"
            :view==View.Local && count==0 ? "还没有本地文件。\n切回「全部」，下载独立版或导入 EXE。" : "没有匹配的游戏。\n试试英文原名、缩短关键词或切换到「全部」。";
        ShowGame();
    }
    void ShowGame()
    {
        Game g=Current;
        details.Visible=g!=null;
        if (g==null) return;
        name.Text=String.IsNullOrWhiteSpace(g.Aliases)?g.Title:g.Aliases;
        english.Text=g.Title;
        source.Text=g.Archive?"FLiNG  /  旧版归档":"FLiNG  /  主站";
        source.Text+=g.Confirmed?"    ·    你已确认本地版免费独立":"    ·    尚未确认免费独立";
        mark.Visible=g.Local; mark.Text=g.Confirmed?"取消自测标记":"标记自测";
        mark.ForeColor=g.Confirmed?Teal:Ink;
        tips.SetToolTip(name,name.Text);
        tips.SetToolTip(english,g.Url);
        var active=library.Active(g);
        pathLabel.Text=active!=null?"书架  ·  "+active.Size+"  ·  "+active.Name:g.Local?"外部关联  ·  "+g.FilePath:
            g.OnDisk?"有 "+g.Downloads.Count+" 个下载。可在下载管理中选用 EXE，压缩包需先手动解压。":
            "下载的 EXE 会自动关联。已有独立版也可直接导入。";
        tips.SetToolTip(pathLabel,g.Local?g.FilePath:library.Root);
        browse.Visible=unlink.Visible=g.OnDisk;
        unlink.Text=active!=null?"删除文件":g.Local?"移除关联":"管理下载";
        unlink.ForeColor=active!=null?Amber:Ink;
        unlink.Enabled=choose.Enabled=!downloading;
        choose.Text=g.Local?"更换本地 EXE":"导入本地 EXE";
        choose.BackColor=g.Local?Soft:Teal; choose.ForeColor=g.Local?Ink:Color.White;
        start.Visible=g.Local; start.BackColor=Teal; start.ForeColor=Color.White;
        versions.Items.Clear(); versions.Items.Add("自动识别文件名");
        foreach (var v in g.Editions) versions.Items.Add(v);
        versions.SelectedIndex=g.Chosen==null ? 0 : g.Match()+1;
        versions.Visible=hint.Visible=g.Local && g.Editions.Count>0;
        check.Text=updating?"查询中":"刷新";
        check.Enabled=!g.Archive && !updating;
        var previous=remote.SelectedItem as Edition;
        remote.Items.Clear();
        if(g.Archive) remote.Items.Add(Uri.UnescapeDataString(new Uri(g.Url).Segments.Last()));
        else foreach(var v in g.Editions) if(global::Site.IsAttachment(v.Url)) remote.Items.Add(v);
        bool hasPackage=remote.Items.Count>0;
        if(!hasPackage) remote.Items.Add("先查找附件，再选择需要的版本");
        remote.SelectedIndex=previous!=null && remote.Items.Contains(previous)?remote.Items.IndexOf(previous):0;
        remote.Enabled=!g.Archive && hasPackage;
        download.Enabled=!downloading && !updating;
        download.Text=downloading?"获取中…":g.Archive?"下载所选包":hasPackage?"下载独立版":"查找独立版";
        advice.Text=g.Archive?"压缩包自动存入下载管理。请手动解压、导入，旧版可能与新版游戏不兼容。":
            "独立版 EXE 自动入库并设为启动文件，不自动运行。不同版本可在下载管理中切换。";
        Describe(g);
    }
    void Describe(Game g)
    {
        checkedAt.Text=g.Archive?"历史版本":g.Checked==default(DateTime)?"尚未查询":"上次查询  "+g.Checked.ToString("yyyy-MM-dd HH:mm");
        comparison.ForeColor=Teal;
        if(g.Archive) comparison.Text="官方归档文件，不代表已验证可用或安全。";
        else if (!(remote.SelectedItem is Edition)) comparison.Text="查询只读游戏详情页，不会运行程序。";
        else if (!g.Local) comparison.Text="官网列出 "+g.Editions.Count+" 个附件，请按游戏版本选择。";
        else if (g.Newer) { comparison.ForeColor=Amber; comparison.Text="有更新的发布包，请先核对游戏版本。"; }
        else if (g.Match()==0) comparison.Text="本地版本与上次查询到的最新发布包一致。";
        else if (g.Match()>0) comparison.Text="同日发布多个文件，请在官网核对。";
        else { comparison.Text="未能匹配，请在下方选定本地版本。"; comparison.ForeColor=Amber; }
    }
    void Stamp()
    {
        lastSync.Text=data.Synced==default(DateTime)?"内置目录  ·  可离线使用":"目录同步于  "+data.Synced.ToString("yyyy-MM-dd HH:mm");
    }
    void Note(string text,bool error)
    {
        status.Text=text; status.ForeColor=error?Amber:Muted; tips.SetToolTip(status,text);
    }
    bool Persist()
    {
        try { data.Save(storage); dirty=false; return true; }
        catch (Exception ex) {
            dirty=true; Note("无法保存："+ex.GetBaseException().Message,true);
            MessageBox.Show(this,status.Text+"\n"+storage,"本地更改尚未保存",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return false;
        }
    }
    static string Reason(Exception ex)
    {
        return ex is TaskCanceledException ? "连接超时" : ex.GetBaseException().Message;
    }
    async void Sync(bool manual)
    {
        if(!sync.Enabled) return;
        sync.Enabled=false; sync.Text="同步中…";
        Note("正在读取主站与归档，仍可使用本地书架。",false);
        try {
            var current=global::Site.Sync();
            var archive=global::Site.SyncOld();
            string errors="";
            int added=0;
            try { added+=data.Merge(await current,false); }
            catch(Exception ex) { errors+="主站："+Reason(ex)+"  "; }
            try { added+=data.Merge(await archive,true); }
            catch(Exception ex) { errors+="归档："+Reason(ex); }
            if(IsDisposed) return;
            Stamp(); RefreshList(Current);
            if(Persist()) Note(errors!=""?"未同步的来源保留缓存。"+errors:
                "主站 "+data.Games.Count(g=>!g.Archive)+" 项，旧站 "+data.Games.Count(g=>g.Archive)+" 个包。"+(manual?"新增 "+added+" 项。":"按 Ctrl + F 搜索。"),errors!="");
        } catch(Exception ex) {
            if(!IsDisposed) Note("同步失败，继续使用本地目录："+Reason(ex),true);
        } finally { if(!IsDisposed) { sync.Enabled=true; sync.Text="同步目录"; } }
    }
    async void Check()
    {
        var g=Current;
        if (g==null || g.Archive || updating) return;
        updating=true; check.Enabled=false; download.Enabled=false; check.Text="查询中";
        Note("正在查询："+g.Title,false);
        try {
            var editions=await global::Site.Check(g.Url);
            if(IsDisposed) return;
            g.Editions=editions; g.Checked=DateTime.Now;
            results.Invalidate();
            if (Persist()) Note(g.Title+"  ·  已读取 "+editions.Count+" 个独立版。",false);
        } catch(Exception ex) {
            if(!IsDisposed) Note(g.Label+" 查询失败，未更新版本信息："+Reason(ex),true);
        } finally {
            if(!IsDisposed) { updating=false; ShowGame(); }
        }
    }
    async void Download()
    {
        var g=Current;
        if(g==null || downloading || updating) return;
        var edition=remote.SelectedItem as Edition;
        if(!g.Archive && edition==null) { Check(); return; }
        string stem=g.Archive?Path.GetFileNameWithoutExtension(remote.Text):edition.Name;
        downloading=true;
        manage.Enabled=choose.Enabled=unlink.Enabled=download.Enabled=false; download.Text="获取中…";
        Note("正在获取 "+stem+"  ·  不自动运行",false);
        try {
            var package=await global::Site.Package(g.Url,edition);
            if(IsDisposed) return;
            var saved=library.Store(g,package,stem,edition==null?null:edition.Name);
            if(Persist()) Note(g.Label+"  ·  "+saved.Size+(saved.Executable?" 已入库并关联，可在「本地」启动。":" 已入库，请在「下载管理」打开目录，解压后导入。"),false);
            RefreshList(Current);
        } catch(Exception ex) {
            if(!IsDisposed) {
                Note(g.Label+" 获取失败："+Reason(ex),true);
                MessageBox.Show(this,status.Text,"未保存附件",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        } finally {
            if(!IsDisposed) { downloading=false; manage.Enabled=true; ShowGame(); }
        }
    }
    void InspectLocal()
    {
        using(var box=new OpenFileDialog {Title="只检查包内文件名，不解压、不运行",Filter="压缩包|*.zip;*.rar|所有文件|*.*",RestoreDirectory=true})
        {
            if(box.ShowDialog(this)!=DialogResult.OK) return;
            try {
                var file=new FileInfo(box.FileName);
                if(file.Length>48*1024*1024) throw new InvalidDataException("只支持 48 MB 以内的压缩包。");
                string ext=global::Site.Inspect(File.ReadAllBytes(box.FileName));
                MessageBox.Show(this,ext+" 包内有文件名含 Trainer 的 EXE，未发现明显的平台安装器名称。\n"+
                    "这不是安全或免费认证，也未验证是否匹配所选游戏。","仅检查文件名");
            } catch(Exception ex) { MessageBox.Show(this,Reason(ex),"未通过压缩包检查",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
        }
    }
    bool Usable(string file)
    {
        try {
            if(!Catalog.LocalExe(file)) throw new IOException("请选择本地磁盘上已解压的 EXE。如文件已移动，请重新关联。");
            if(global::Site.PlatformExe(file)) throw new InvalidDataException("文件名或程序信息含 WeMod、Wand 或安装器标识，已阻止导入或运行。");
            return true;
        } catch(Exception ex) { MessageBox.Show(this,Reason(ex),"无法使用此文件",MessageBoxButtons.OK,MessageBoxIcon.Warning); return false; }
    }
    void Mark()
    {
        var g=Current;
        if(g==null || !g.Local) return;
        if(!g.Confirmed && (!Ready(g) || MessageBox.Show(this,"仅按你的实际体验记录，不是软件自动验证。\n\n"+
            "已确认 "+g.Title+" 的本地修改器可独立运行、所需功能免费且没有每日额度？",
            "标记自测",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)) return;
        g.Confirmed=!g.Confirmed;
        if(Persist()) Note(g.Confirmed?"已加入自测列表。":"已移除自测标记。",false);
        RefreshList(g);
    }
    void OpenPage()
    {
        var g=Current;
        if(g==null) return;
        if(g.Archive) { Run(new ProcessStartInfo(global::Site.OldIndex) { UseShellExecute=true }); return; }
        if(!Catalog.Allowed(g.Url)) { Note("不是受支持的官网地址。",true); return; }
        Run(new ProcessStartInfo(g.Url) { UseShellExecute=true });
    }
    void Run(ProcessStartInfo info)
    {
        try { using (var process=Process.Start(info)) { } }
        catch(Exception ex) { MessageBox.Show(this,ex.Message,"无法打开",MessageBoxButtons.OK,MessageBoxIcon.Error); }
    }
    void Import()
    {
        Game g=Current;
        if (g==null) return;
        using (var box=new OpenFileDialog { Title="关联已解压的修改器  ·  "+g.Title,Filter="本地应用程序 (*.exe)|*.exe",
            CheckFileExists=true,Multiselect=false,RestoreDirectory=true })
        {
            if(box.ShowDialog(this)!=DialogResult.OK) return;
            if(!Usable(box.FileName)) return;
            g.Link(box.FileName);
            if(Persist()) Note("已关联 "+g.Title+"，没有运行或移动文件。",false);
            RefreshList(g);
        }
    }
    bool Ready(Game g)
    {
        if(g==null || !Usable(g.FilePath)) return false;
        var active=library.Active(g);
        if(active==null) return true;
        try {
            if(!library.Unchanged(active)) throw new IOException("文件与下载时不一致，已停止。请核对或重新下载。");
            return true;
        } catch(Exception ex) { MessageBox.Show(this,Reason(ex),"无法使用下载文件",MessageBoxButtons.OK,MessageBoxIcon.Warning); return false; }
    }
    void Launch()
    {
        var g=Current;
        if(!Ready(g)) return;
        if(MessageBox.Show(this,"仅在确认来源可信、游戏处于离线模式时运行。\n\n"+g.Title+"\n"+g.FilePath+
            "\n\n确认启动此文件？","启动修改器",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes)
            Run(new ProcessStartInfo(g.FilePath) { UseShellExecute=true, WorkingDirectory=Path.GetDirectoryName(g.FilePath) });
    }
    void Folder()
    {
        var g=Current;
        if(g==null) return;
        if(!g.Local || library.Active(g)!=null) OpenLibrary();
        else if(Ready(g)) Run(new ProcessStartInfo(Path.GetDirectoryName(g.FilePath)) {UseShellExecute=true});
    }
    void Remove()
    {
        var g=Current;
        if(g==null) return;
        if(!g.Local) { ShowDownloads(g); return; }
        RemoveItem(this,g,library.Active(g));
    }
    void EditNames()
    {
        var g=Current;
        if(g==null) return;
        using(var dlg=new Form {Text="编辑搜索别名",Font=normal,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(U(477),U(178)),FormBorderStyle=FormBorderStyle.FixedDialog,
            MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,BackColor=Color.White })
        {
            TextAt(dlg,g.Title,18,10,440,35,bold,Ink);
            TextAt(dlg,"用空格分隔别名。仅修改本地显示和搜索，不会更改官网链接。",18,45,440,27,small,Muted);
            var edit=Put(dlg,new TextBox { Text=g.Aliases??"", MaxLength=150 },18,78,440,30);
            var ok=Btn(dlg,"保存",353,123,105,37,()=>dlg.DialogResult=DialogResult.OK);
            ok.BackColor=Teal; ok.ForeColor=Color.White; dlg.AcceptButton=ok;
            dlg.CancelButton=Btn(dlg,"取消",240,123,102,37,()=>dlg.DialogResult=DialogResult.Cancel);
            if(dlg.ShowDialog(this)==DialogResult.OK) {
                g.Rename(edit.Text.Trim()); if(Persist()) Note("已更新本地别名。",false); RefreshList(g);
            }
        }
    }
}
