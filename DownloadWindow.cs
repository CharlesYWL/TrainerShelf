using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Shelf
{
    void OpenLibrary()
    {
        try {
            library.EnsureRoot();
            Run(new ProcessStartInfo(library.Root) { UseShellExecute=true });
        } catch(Exception ex) {
            MessageBox.Show(this,Reason(ex),"无法打开下载目录",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }

    void RemoveItem(IWin32Window owner,Game game,DownloadRecord record)
    {
        try {
            bool recycle=record!=null && library.Unchanged(record);
            string path=record==null?game.FilePath:library.Location(record);
            string action=record==null?"移除外部关联？原文件将保留。":
                recycle?"将这一个文件移到 Windows 回收站？不会删除其他版本或解压出的文件。":
                "文件已丢失或内容已变化。仅清除书架记录，不删除磁盘文件？";
            if(MessageBox.Show(owner,action+"\n\n"+game.Title+"\n"+path,"确认操作",
                MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            if(record==null) game.Link(null);
            else library.Remove(game,record,recycle);
            if(Persist()) Note(recycle?"已移到回收站："+record.Name:"已移除记录，未删除磁盘文件。",false);
            RefreshList(Current);
        } catch(OperationCanceledException) {
            Note("已取消删除。",false);
        } catch(Exception ex) {
            MessageBox.Show(owner,Reason(ex),"无法删除，已保留记录",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }

    void ShowDownloads(Game focus)
    {
        using(var dlg=new Form { Text="下载管理  ·  修改器书架",Icon=Icon,Font=normal,BackColor=Color.White,
            StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MinimizeBox=false,
            ClientSize=new Size(U(830),U(456)) })
        {
            dlg.MinimumSize=new Size(U(725),U(390));
            var header=TextAt(dlg,"下载管理",20,10,625,35,title,Ink);
            var root=TextAt(dlg,library.Root,20,47,635,24,small,Muted);
            tips.SetToolTip(root,library.Root);
            Btn(dlg,"打开下载目录",674,20,136,38,OpenLibrary,RightTop);
            var list=Put(dlg,new ListView { View=System.Windows.Forms.View.Details, FullRowSelect=true, ShowItemToolTips=true,
                HideSelection=false,MultiSelect=false,BorderStyle=BorderStyle.FixedSingle,Font=normal,
                HeaderStyle=ColumnHeaderStyle.Nonclickable,AccessibleName="书架下载与外部关联" },
                20,84,790,259,Wide|AnchorStyles.Bottom);
            list.Columns.Add("游戏",U(154));
            list.Columns.Add("状态",U(102));
            list.Columns.Add("文件名",U(312));
            list.Columns.Add("大小",U(86),HorizontalAlignment.Right);
            list.Columns.Add("入库时间",U(110));
            list.SizeChanged+=delegate { list.Columns[2].Width=Math.Max(U(140),list.ClientSize.Width-U(477)); };
            const AnchorStyles bottom=AnchorStyles.Left|AnchorStyles.Bottom;
            var info=TextAt(dlg,"",20,349,790,38,small,Muted,bottom|AnchorStyles.Right);
            Action refresh=null;
            Func<Tuple<Game,DownloadRecord>> selected=()=>list.SelectedItems.Count==0?null:
                (Tuple<Game,DownloadRecord>)list.SelectedItems[0].Tag;
            var use=Btn(dlg,"设为启动文件",20,399,152,39,delegate {
                var row=selected();
                if(row==null) return;
                Game g=row.Item1;
                try {
                    if(row.Item2==null)
                    {
                        if(!Ready(g)) return;
                        if(MessageBox.Show(dlg,"只复制此 EXE 到书架并切换到副本，原文件会保留。依赖同目录其他文件的程序可能无法单独运行。\n\n"+
                            g.FilePath,"复制到书架",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                        if(new FileInfo(g.FilePath).Length>48*1024*1024) throw new IOException("仅支持复制 48 MB 以内的单文件 EXE。");
                        library.Store(g,new TrainerDownload(File.ReadAllBytes(g.FilePath),".exe"),
                            Path.GetFileNameWithoutExtension(g.FilePath),g.Chosen);
                    }
                    else library.Activate(g,row.Item2);
                    if(Persist()) Note(g.Label+" 已设为启动文件："+Path.GetFileName(g.FilePath),false);
                    focus=g; RefreshList(Current); refresh();
                } catch(Exception ex) {
                    MessageBox.Show(dlg,Reason(ex),"未能切换文件",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                }
            },bottom);
            use.BackColor=Teal; use.ForeColor=Color.White;
            var remove=Btn(dlg,"删除文件",184,399,119,39,delegate {
                var row=selected();
                if(row==null) return;
                focus=row.Item1;
                RemoveItem(dlg,row.Item1,row.Item2);
                refresh();
            },bottom);
            remove.ForeColor=Amber;
            dlg.CancelButton=Btn(dlg,"关闭",709,399,101,39,()=>dlg.Close(),AnchorStyles.Right|AnchorStyles.Bottom);
            Action update=delegate {
                var row=selected();
                remove.Enabled=use.Enabled=row!=null;
                if(row==null) {
                    info.Text=list.Items.Count==0?"下载后会自动入库。已有文件可先在主窗口导入，再选择「复制到书架」。":"选择文件后可切换版本或删除。";
                    return;
                }
                var r=row.Item2;
                use.Text=r==null?"复制到书架":"设为启动文件";
                use.Enabled=r==null || (r.Executable && library.Active(row.Item1)!=r);
                use.BackColor=use.Enabled?Teal:Soft;
                remove.Text=r==null?"移除关联":"删除文件";
                info.Text=r==null?"外部关联，不会删除原件： "+row.Item1.FilePath:r.Executable?
                    library.Location(r):"请在下载目录中手动解压，然后从主窗口导入 EXE。删除压缩包不会删除解压文件。";
            };
            list.SelectedIndexChanged+=delegate { update(); };
            refresh=delegate {
                var files=data.Games.SelectMany(g=>g.Downloads).ToArray();
                int external=data.Games.Count(g=>g.Local && library.Active(g)==null);
                header.Text="下载管理    书架 "+files.Length+"  ·  "+(files.Sum(r=>r.Bytes)/1048576.0).ToString("0.##")+" MB    外部 "+external;
                list.BeginUpdate(); list.Items.Clear();
                ListViewItem first=null;
                foreach(var game in data.Games.Where(g=>g.OnDisk))
                {
                    var active=library.Active(game);
                    var entries=game.Downloads.OrderByDescending(r=>r.Saved).ToList();
                    if(game.Local && active==null) entries.Insert(0,null);
                    foreach(var r in entries)
                    {
                        string file=r==null?game.FilePath:library.Location(r);
                        string state=r==null?"外部关联":!File.Exists(file)?"文件缺失":
                            r==active?"当前版本":r.Executable?"可切换":"待解压";
                        var item=new ListViewItem(new[]{String.IsNullOrWhiteSpace(game.Aliases)?game.Title:game.Aliases,state,Path.GetFileName(file),
                            r==null?"—":r.Size,r==null?"—":r.Saved.ToString("MM-dd HH:mm")});
                        item.ToolTipText=game.Title+"\n"+file;
                        item.Tag=Tuple.Create(game,r);
                        if(r!=null && r==active) item.ForeColor=Teal;
                        list.Items.Add(item);
                        if(game==focus && (first==null || r==active)) first=item;
                    }
                }
                list.EndUpdate();
                if(first!=null) { first.Selected=true; first.EnsureVisible(); }
                update();
            };
            dlg.Shown+=delegate { refresh(); list.Focus(); };
            dlg.ShowDialog(this);
            tips.SetToolTip(root,null);
        }
    }
}
