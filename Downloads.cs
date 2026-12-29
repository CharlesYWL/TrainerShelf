using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.VisualBasic.FileIO;

public class DownloadRecord
{
    public string Name, Digest, Edition;
    public long Bytes;
    public DateTime Saved;
    public bool Executable { get { return Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase); } }
    public string Size { get { return Bytes<1048576 ? Math.Ceiling(Bytes/1024.0)+" KB" : (Bytes/1048576.0).ToString("0.##")+" MB"; } }
}

public sealed class DownloadLibrary
{
    public readonly string Root;
    readonly Catalog data;
    static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;

    public DownloadLibrary(Catalog catalog,string settings)
    {
        data=catalog;
        Root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settings)),"Downloads");
        foreach(var record in data.Games.SelectMany(g=>g.Downloads)) Location(record);
    }
    public void EnsureRoot()
    {
        Directory.CreateDirectory(Root);
        if((File.GetAttributes(Root) & FileAttributes.ReparsePoint)!=0)
            throw new IOException("下载目录是链接，请改用普通文件夹。");
    }
    public string Location(DownloadRecord record)
    {
        string name=record.Name;
        if(string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
            !new[]{".exe",".rar",".zip"}.Contains(Path.GetExtension(name),Names))
            throw new InvalidDataException("下载记录中的文件名无效。");
        return Path.Combine(Root,name);
    }
    public DownloadRecord Active(Game game)
    {
        return game.Local?game.Downloads.FirstOrDefault(r=>Names.Equals(Location(r),game.FilePath)):null;
    }
    static string Fingerprint(Stream content)
    {
        using(var hash=SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(content));
    }
    public bool Unchanged(DownloadRecord record)
    {
        EnsureRoot();
        var file=new FileInfo(Location(record));
        if(!file.Exists || (file.Attributes & FileAttributes.ReparsePoint)!=0 || file.Length!=record.Bytes) return false;
        using(var stream=file.OpenRead()) return Fingerprint(stream)==record.Digest;
    }
    public void Activate(Game game,DownloadRecord record)
    {
        if(!game.Downloads.Contains(record) || !record.Executable || !Unchanged(record))
            throw new IOException("文件缺失或内容已变更，无法设为启动文件。");
        string path=Location(record);
        if(!Catalog.LocalExe(path) || Site.PlatformExe(path)) throw new InvalidDataException("无法关联此程序。");
        if(!Names.Equals(game.FilePath,path)) game.Link(path);
        game.Chosen=record.Edition;
    }
    public DownloadRecord Store(Game game,TrainerDownload package,string stem,string edition)
    {
        EnsureRoot();
        string digest;
        using(var input=new MemoryStream(package.Bytes,false)) digest=Fingerprint(input);
        var same=game.Downloads.FirstOrDefault(r=>r.Digest==digest && Unchanged(r));
        if(same!=null)
        {
            if(same.Executable) Activate(game,same);
            return same;
        }
        int limit=Math.Min(150,228-Root.Length);
        if(limit<8) throw new PathTooLongException("书架下载路径太长。");
        var invalid=Path.GetInvalidFileNameChars();
        string safe=new string(stem.Where(c=>!invalid.Contains(c)).Take(limit).ToArray()).Trim(' ','.');
        if(safe.Length==0) throw new InvalidDataException("文件名无效。");
        var record=new DownloadRecord { Digest=digest,Edition=edition,Bytes=package.Bytes.Length,Saved=DateTime.Now };
        int number=1;
        do
        {
            record.Name=safe+(number==1?"":" ("+number+")")+package.Extension;
            number++;
        } while(File.Exists(Location(record)) || Directory.Exists(Location(record)) ||
            data.Games.Any(g=>g.Downloads.Any(r=>Names.Equals(record.Name,r.Name))));
        Site.SavePackage(Location(record),package.Bytes);
        game.Downloads.Add(record);
        if(record.Executable)
        {
            game.Link(Location(record));
            game.Chosen=edition;
        }
        return record;
    }
    public void Remove(Game game,DownloadRecord record,bool recycle)
    {
        if(!game.Downloads.Contains(record)) throw new InvalidOperationException("此文件不属于选中的游戏。");
        string path=Location(record);
        if(recycle)
        {
            if(!Unchanged(record)) throw new IOException("文件缺失或已变更，未删除。请重新选择。");
            if(data.Games.Any(g=>g!=game && (Names.Equals(path,g.FilePath) || g.Downloads.Any(r=>Names.Equals(path,Location(r))))))
                throw new IOException("其他游戏仍关联此文件，请先解除关联。");
            FileSystem.DeleteFile(path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
            if(File.Exists(path)) throw new IOException("文件仍在原处，已保留下载记录。");
        }
        if(Names.Equals(path,game.FilePath)) game.Link(null);
        game.Downloads.Remove(record);
    }
}
