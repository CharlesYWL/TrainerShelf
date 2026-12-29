using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

public sealed class TrainerDownload
{
    public readonly byte[] Bytes;
    public readonly string Extension;
    public TrainerDownload(byte[] bytes,string extension) { Bytes=bytes; Extension=extension; }
}

public static partial class Site
{
    public static bool Standalone(string name)
    {
        if(string.IsNullOrWhiteSpace(name) || Installer(name)) return false;
        string key=Game.Key(name);
        return key.Contains("trainer");
    }
    public static bool IsAttachment(string url)
    {
        return url!=null && Regex.IsMatch(url,@"\Ahttps://flingtrainer\.com/downloads/[a-zA-Z0-9,=_-]{1,200}/?\z");
    }
    static bool DownloadTarget(string url)
    {
        if(IsAttachment(url) || IsArchive(url)) return true;
        Uri uri;
        return Uri.TryCreate(url,UriKind.Absolute,out uri) && uri.Scheme=="https" && uri.Host=="flingtrainer.com"
            && uri.IsDefaultPort && uri.UserInfo=="" && (uri.AbsolutePath=="/download-trainer.php"
            || uri.AbsolutePath.StartsWith("/wp-content/uploads/",StringComparison.Ordinal));
    }
    static readonly HttpClient packages = new HttpClient(new HttpClientHandler {
        AllowAutoRedirect=false, UseCookies=false
    }) {Timeout=TimeSpan.FromSeconds(35),MaxResponseContentBufferSize=48*1024*1024};

    // One explicit user selection only. Never follow an off-site download or install a response.
    public static async Task<TrainerDownload> Package(string page, Edition selected)
    {
        bool archive=IsArchive(page);
        string url=page;
        if(!archive)
        {
            if(!Catalog.Allowed(page) || selected==null || !Standalone(selected.Name))
                throw new InvalidDataException("请先选择独立版。");
            // Resolve the selection on the public page again: cached attachment links can change.
            var current=await Check(page).ConfigureAwait(false);
            var match=current.FirstOrDefault(v=>v.Name==selected.Name && v.Date==selected.Date);
            if(match==null) throw new InvalidDataException("所选版本已不在官网列表中，请刷新后重新选择。");
            url=match.Url;
        }
        for(int i=0;i<5;i++)
        {
            if (!DownloadTarget(url)) throw new InvalidDataException("已阻止跳往非官方附件地址。");
            using(var request=new HttpRequestMessage(HttpMethod.Get,url) { Headers={ Referrer=new Uri(archive?OldIndex:page) } })
            using(var r=await packages.SendAsync(request).ConfigureAwait(false))
            {
                int code=(int)r.StatusCode;
                if(code>=300 && code<400 && r.Headers.Location!=null)
                {
                    url=new Uri(new Uri(url),r.Headers.Location).AbsoluteUri;
                    continue;
                }
                if(code==403) throw new InvalidDataException("官网拒绝下载（403），未保存。可手动查看官网，注意避开平台安装包。");
                if(code!=200) throw new InvalidDataException("官网返回 HTTP "+code+"，未取得完整文件。");
                var disposition=r.Content.Headers.ContentDisposition;
                if(disposition!=null && Installer((disposition.FileNameStar??disposition.FileName??"").Trim('"')))
                    throw new InvalidDataException("发现平台或安装包文件名，已拦截。");
                var data=await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                if(!archive && data.Length>2 && data[0]=='M' && data[1]=='Z')
                {
                    string delivered=Uri.UnescapeDataString(new Uri(url).Segments.Last());
                    VerifyStandalone(data,delivered,selected.Name);
                    return new TrainerDownload(data,".exe");
                }
                return new TrainerDownload(data,Inspect(data));
            }
        }
        throw new InvalidDataException("下载跳转次数过多。");
    }
    static bool Installer(string name)
    {
        return Regex.IsMatch(name,@"wemod|(?:^|[\W_])wand(?:$|[\W_]|setup|install|app)|latest[\W_]*version|auto[\W_]*updat|setup\.exe|installer|安装程序|安装包",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    static string TrainerKey(string name)
    {
        return Regex.Replace(Game.Key(Path.GetFileNameWithoutExtension(name)),"fling$","");
    }
    static void VerifyStandalone(byte[] bytes,string delivered,string selected)
    {
        string expected=TrainerKey(selected+".exe");
        if(!Standalone(delivered) || !delivered.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)
            || TrainerKey(delivered)!=expected)
            throw new InvalidDataException("返回的程序文件名与所选独立版不符，未保存。");
        // Read the version resource without launching the file or using an executable extension.
        string temp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".tmp");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                stream.Write(bytes,0,bytes.Length);
            var v=FileVersionInfo.GetVersionInfo(temp);
            if(PlatformInfo(v) || !Regex.IsMatch(v.CompanyName??"",@"\A(?:3DMGAME|FLiNG)\z",RegexOptions.IgnoreCase)
                || !Standalone(v.OriginalFilename) || TrainerKey(v.OriginalFilename)!=expected
                || !Standalone(v.ProductName) || TrainerKey(v.ProductName+".exe")!=expected)
                throw new InvalidDataException("程序信息与所选 FLiNG 独立版不符，未保存。");
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
    static bool PlatformInfo(FileVersionInfo v)
    {
        return new[]{v.ProductName,v.CompanyName,v.OriginalFilename,v.FileDescription,v.InternalName}
            .Any(s=>!string.IsNullOrEmpty(s) && Installer(s));
    }
    public static bool PlatformExe(string path)
    {
        string name=Path.GetFileName(path);
        return Installer(name) || PlatformInfo(FileVersionInfo.GetVersionInfo(path));
    }
    static bool TrainerEntry(string name)
    {
        if (Installer(name) || name.StartsWith("/") || name.StartsWith("\\") || name.Contains(":")
            || name.Split('/','\\').Contains("..") || Regex.IsMatch(name,@"\.(?:msi|cmd|bat|com|scr|lnk|ps1|vbs|js|hta)$",RegexOptions.IgnoreCase))
            throw new InvalidDataException("包内发现安装器、脚本或异常路径，已拦截。");
        if(!name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) return false;
        if(Path.GetFileName(name).IndexOf("trainer",StringComparison.OrdinalIgnoreCase)<0)
            throw new InvalidDataException("包内有无法识别的 EXE，未保存。");
        return true;
    }
    public static string Inspect(byte[] b)
    {
        if(b.Length<8) throw new InvalidDataException("附件不完整。");
        bool seen=false;
        string extension;
        if(BitConverter.ToUInt32(b,0)==0x04034b50)
        {
            extension=".zip";
            using(var z=new ZipArchive(new MemoryStream(b,false),ZipArchiveMode.Read))
            {
                if(z.Entries.Count>256) throw new InvalidDataException("包内文件过多，未保存。");
                foreach(var e in z.Entries) seen |= TrainerEntry(e.FullName);
            }
        }
        else if(b.Take(7).SequenceEqual(new byte[]{82,97,114,33,26,7,0}))
        {
            extension=".rar";
            // Legacy RAR 4 headers: inspect names only. No decompression or execution.
            int p=7;
            while(p+7<=b.Length)
            {
                int type=b[p+2], flags=BitConverter.ToUInt16(b,p+3), n=BitConverter.ToUInt16(b,p+5);
                bool large=(flags & 0x8000)!=0;
                if(n<(large?11:7) || p+n>b.Length) throw new InvalidDataException("RAR 头部不完整。");
                long end=p+n+(large?(long)BitConverter.ToUInt32(b,p+7):0);
                if(end>b.Length) throw new InvalidDataException("RAR 包不完整。");
                if(type==0x74)
                {
                    if(!large || n<32 || (flags & 0x107)!=0) throw new InvalidDataException("不支持此 RAR 格式。");
                    int len=BitConverter.ToUInt16(b,p+26);
                    if(len==0 || len+32>n) throw new InvalidDataException("RAR 文件名无效。");
                    seen |= TrainerEntry(Encoding.UTF8.GetString(b,p+32,len).Split('\0')[0]);
                }
                p=(int)end;
            }
            if(p!=b.Length) throw new InvalidDataException("RAR 尾部不完整。");
        }
        else throw new InvalidDataException("返回的不是受支持的 ZIP / RAR 4 包，已拒绝 EXE、网页或未知格式。");
        if(!seen) throw new InvalidDataException("未找到文件名带 Trainer 的 EXE，不保存此附件。");
        return extension;
    }

    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool WritePrivateProfileString(string section,string key,string value,string file);
    public static void SavePackage(string path,byte[] bytes)
    {
        string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".part");
        try
        {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                stream.Write(bytes,0,bytes.Length);
            if(!WritePrivateProfileString("ZoneTransfer","ZoneId","3",temp+":Zone.Identifier"))
                throw new IOException("无法标记文件的网络来源，请选择本地 NTFS 文件夹。");
            File.Move(temp,path);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
