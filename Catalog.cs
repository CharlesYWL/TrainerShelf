using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;

public class Edition
{
    public string Name, Url, Size;
    public DateTime Date;
    public override string ToString() { return (Date==default(DateTime) ? "" : Date.ToString("yyyy-MM-dd")+"   ") + Size + "   " + Name; }
}

public class Game
{
    public string Title, Url, Aliases, FilePath, Chosen;
    public DateTime Checked;
    public bool Confirmed;
    public bool Archive { get { return Site.IsArchive(Url); } }
    public List<Edition> Editions = new List<Edition>();
    public List<DownloadRecord> Downloads = new List<DownloadRecord>();
    public bool Local { get { return !String.IsNullOrEmpty(FilePath); } }
    public bool OnDisk { get { return Local || Downloads.Count>0; } }
    public string Label { get { return String.IsNullOrWhiteSpace(Aliases) ? Title : Aliases.Split(' ')[0]; } }
    private string index;
    public static string Key(string s)
    {
        return new string(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant().Where(Char.IsLetterOrDigit).ToArray());
    }
    public bool Matches(string[] words)
    {
        if (index == null) index = Key(Title) + "|" + Key(Aliases ?? "");
        return words.All(index.Contains);
    }
    public void Rename(string names) { Aliases = names; index = null; }
    public void Link(string path) { FilePath = path; Chosen = null; Confirmed = false; }
    public int Match()
    {
        if (!Local) return -1;
        if (!String.IsNullOrEmpty(Chosen)) return Editions.FindIndex(x => x.Name == Chosen);
        string name = Key(Path.GetFileNameWithoutExtension(FilePath));
        return Editions.FindIndex(x => Key(x.Name) == name || Key(x.Name) == name+"fling");
    }
    public bool Newer { get { int i = Match(); return i > 0 && Editions[i].Date < Editions[0].Date; } }
}

public class Catalog
{
    public List<Game> Games = new List<Game>();
    public DateTime Synced;
    public static bool Allowed(string url)
    {
        return url != null && Regex.IsMatch(url, @"\Ahttps://flingtrainer\.com/trainer/[A-Za-z0-9_-]+/\z");
    }
    public static bool LocalExe(string path)
    {
        if (String.IsNullOrEmpty(path) || !Regex.IsMatch(path, @"\A[A-Za-z]:\\[^:*\x00-\x1F""?<>|]+\.exe\z",RegexOptions.IgnoreCase)
            || !File.Exists(path)) return false;
        DriveType drive = new DriveInfo(path.Substring(0, 3)).DriveType;
        return drive == DriveType.Fixed || drive == DriveType.Removable;
    }
    public static Catalog Read(string file)
    {
        Catalog cache = null;
        if (File.Exists(file))
        {
            using (var reader = XmlReader.Create(file, new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 16000000 }))
            {
                cache = (Catalog)new XmlSerializer(typeof(Catalog)).Deserialize(reader);
                if (cache.Games.Count == 0 || cache.Games.Any(g => (!Allowed(g.Url) && !g.Archive) || String.IsNullOrWhiteSpace(g.Title)))
                    throw new InvalidDataException("本地目录格式无效。");
                foreach (var game in cache.Games)
                    game.Editions.RemoveAll(e=>!Site.Standalone(e.Name));
            }
        }
        var seed = cache ?? new Catalog();
        if (cache == null)
        using (var input = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog")))
        {
            string line;
            while ((line = input.ReadLine()) != null)
            {
                string[] f = line.Split('\t');
                seed.Games.Add(new Game { Title = f[0], Url = f[1], Aliases = f[2] });
            }
        }
        if (!seed.Games.Any(g=>g.Archive))
        using (var input = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("archive")))
        {
            string line;
            while ((line=input.ReadLine())!=null)
            {
                string[] f=line.Split('\t');
                var g=Site.ArchiveGame(f[0]);
                g.Rename(f[1]);
                seed.Games.Add(g);
            }
            seed.Games=seed.Games.OrderBy(g=>g.Title,StringComparer.OrdinalIgnoreCase).ToList();
        }
        return seed;
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp = file + ".tmp";
        using (var output = File.Create(temp)) new XmlSerializer(typeof(Catalog)).Serialize(output, this);
        if (File.Exists(file)) File.Replace(temp, file, null);
        else File.Move(temp, file);
    }
    public int Merge(List<Game> fresh, bool archive)
    {
        var previous = Games.Where(g=>g.Archive==archive).ToList();
        if (fresh.Count < previous.Count * 0.8 || fresh.Any(g=>g.Archive!=archive))
            throw new InvalidDataException("官网目录不完整，已保留本地目录。");
        var existing = previous.ToDictionary(g => archive ? g.Url : g.Title, StringComparer.OrdinalIgnoreCase);
        int added = 0;
        foreach (Game item in fresh)
        {
            Game old;
            if (existing.TryGetValue(archive ? item.Url : item.Title, out old)) old.Url = item.Url;
            else { Games.Add(item); added++; }
        }
        Games = Games.OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase).ToList();
        if(!archive) Synced = DateTime.Now;
        return added;
    }
}

public static partial class Site
{
    public const string Index = "https://flingtrainer.com/all-trainers/";
    public const string OldIndex = "https://archive.flingtrainer.com/";
    public const string Files = OldIndex+"files/";
    public static bool IsArchive(string url)
    {
        if(url==null || !url.StartsWith(Files,StringComparison.Ordinal)) return false;
        string name=Uri.UnescapeDataString(url.Substring(Files.Length));
        return Regex.IsMatch(name,@"\A[A-Za-z0-9 _!&'()+.;-]{1,180}\.(?:rar|zip)\z",RegexOptions.IgnoreCase)
            && !name.Contains("..") && url==Files+Uri.EscapeDataString(name);
    }
    public static Game ArchiveGame(string name)
    {
        string url=Files+Uri.EscapeDataString(name);
        if(!IsArchive(url)) throw new InvalidDataException("不支持的归档文件名。");
        string title=Regex.Split(name,@"[ .](?:v\.?\d|Plus[ .]|Update )",RegexOptions.IgnoreCase)[0];
        title=Regex.Replace(title,@"[._ ]+"," ").Trim();
        return new Game { Title=title, Url=url };
    }
    public static List<Game> Archives(string html)
    {
        var found=new List<Game>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(Match m in Rows(html,@"<a\b[^>]*href=""files/([^""]+\.(?:rar|zip))"""))
        {
            string name=WebUtility.HtmlDecode(m.Groups[1].Value);
            if(seen.Add(name)) found.Add(ArchiveGame(name));
        }
        if(found.Count==0) throw new InvalidDataException("未识别到旧版归档。");
        return found;
    }
    static readonly HttpClient http = new HttpClient(new HttpClientHandler {
        AllowAutoRedirect = false, UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    }) { Timeout = TimeSpan.FromSeconds(14), MaxResponseContentBufferSize = 4000000 };

    static async Task<string> Fetch(string url)
    {
        for (int i = 0; i < 4; i++)
        {
            if (url != Index && url!=OldIndex && !Catalog.Allowed(url)) throw new InvalidDataException("仅支持 FLiNG 官网公开页面。");
            using (var response = await http.GetAsync(url).ConfigureAwait(false))
            {
                int status = (int)response.StatusCode;
                if (status >= 300 && status < 400 && response.Headers.Location != null)
                {
                    url = new Uri(new Uri(url), response.Headers.Location).AbsoluteUri;
                    continue;
                }
                response.EnsureSuccessStatusCode();
                return Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
            }
        }
        throw new InvalidDataException("官网重定向次数过多。");
    }
    public static async Task<List<Game>> Sync() { return Parse(await Fetch(Index).ConfigureAwait(false)); }
    public static async Task<List<Game>> SyncOld() { return Archives(await Fetch(OldIndex).ConfigureAwait(false)); }
    public static async Task<List<Edition>> Check(string url) { return Releases(await Fetch(url).ConfigureAwait(false)); }
    static string Text(string raw) { return Regex.Replace(WebUtility.HtmlDecode(raw), @"\s+", " ").Trim(); }
    static MatchCollection Rows(string html, string expr)
    {
        return Regex.Matches(html, expr, RegexOptions.IgnoreCase | RegexOptions.Singleline, TimeSpan.FromSeconds(2));
    }
    public static List<Game> Parse(string html)
    {
        var result = new List<Game>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match group in Rows(html, @"<ul\b[^>]*class=['""]az-columns\b[^>]*>(.*?)</ul>"))
        foreach (Match m in Rows(group.Groups[1].Value, @"<a\b[^>]*href=['""]([^'""]+)['""][^>]*>([^<]+?)\s+Trainer\s*</a>"))
        {
            string url = m.Groups[1].Value, title = Text(m.Groups[2].Value);
            if (Catalog.Allowed(url) && title.Length > 0 && seen.Add(title))
                result.Add(new Game { Url = url, Title = title });
        }
        if (result.Count == 0) throw new InvalidDataException("未找到游戏列表，官网页面可能已变化。");
        return result;
    }
    public static List<Edition> Releases(string html)
    {
        var found = new List<Edition>();
        foreach (Match row in Rows(html, @"<tr\b[^>]*class=['""](?:zip|exe)['""][^>]*>(.*?)</tr>"))
        {
            string s = row.Groups[1].Value;
            var link = Regex.Match(s, @"<a\b(?=[^>]*class=['""]attachment-link['""])[^>]*href=['""]([^'""]+)['""][^>]*>([^<]+)</a>");
            var size = Regex.Match(s, @"<td\s+class=['""]attachment-size['""][^>]*>([^<]+)</td>");
            var stamp = Regex.Match(s, @"<td\s+class=['""]attachment-date['""][^>]*>([^<]+)</td>");
            DateTime date;
            string name = Regex.Replace(Text(link.Groups[2].Value), @"\.(zip|exe)$", "", RegexOptions.IgnoreCase);
            if (link.Success && Standalone(name) && IsAttachment(link.Groups[1].Value) && DateTime.TryParseExact(Text(stamp.Groups[1].Value),
                new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
                found.Add(new Edition { Name = name,
                    Url=link.Groups[1].Value, Size=Text(size.Groups[1].Value), Date=date });
        }
        if (found.Count == 0) throw new InvalidDataException("未找到独立版附件，请在官网核对 Standalone Versions。");
        return found.OrderByDescending(x => x.Date).ToList();
    }
}
