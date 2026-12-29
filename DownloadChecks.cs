using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Diagnostics;

class DownloadChecks
{
    static void Require(bool ok,string label) { if(!ok) throw new InvalidOperationException(label); }
    static void LibraryChecks()
    {
        string dir=Path.Combine(Path.GetTempPath(),"Shelf-"+Guid.NewGuid().ToString("N"));
        string path=Path.Combine(dir,"test.xml");
        var catalog=new Catalog();
        var game=new Game {Title="Sample",Url="https://flingtrainer.com/trainer/sample/"};
        var other=new Game {Title="Other",Url="https://flingtrainer.com/trainer/other/"};
        catalog.Games.Add(game); catalog.Games.Add(other);
        var store=new DownloadLibrary(catalog,path);
        string original=typeof(DownloadChecks).Assembly.Location;
        game.Link(original);
        var copy=new TrainerDownload(File.ReadAllBytes(original),".exe");
        var first=store.Store(game,copy,"Sample Trainer","v1");
        var second=store.Store(game,new TrainerDownload(File.ReadAllBytes(typeof(Catalog).Assembly.Location),".exe"),"Sample Trainer","v2");
        Require(first.Name!=second.Name && store.Active(game)==second && game.Chosen=="v2","new version");
        Require(store.Store(game,copy,"Sample Trainer","v1")==first && game.Downloads.Count==2,"duplicate");
        catalog.Save(path);
        var loaded=Catalog.Read(path).Games.Single(g=>g.Title=="Sample");
        Require(loaded.Downloads.Count==2 && store.Active(loaded).Name==first.Name && loaded.Chosen=="v1","reload");
        other.Link(game.FilePath);
        try { store.Remove(game,first,true); throw new Exception("shared file deleted"); } catch(IOException) {}
        other.Link(null);
        File.AppendAllText(game.FilePath,"modified");
        try { store.Remove(game,first,true); throw new Exception("modified file deleted"); } catch(IOException) {}
        Require(File.Exists(game.FilePath),"preserve changed file");
        store.Remove(game,first,false);
        Require(!game.Local && game.OnDisk && File.Exists(original),"external file");
        store.Activate(game,second);
        Require(game.Chosen=="v2" && store.Active(game)==second,"switch back");
        try {store.Location(new DownloadRecord {Name=@"..\original.exe"});throw new Exception("unsafe name");}
        catch(InvalidDataException) {}
        var pack=store.Store(game,new TrainerDownload(new byte[]{80,75,5,6},".zip"),"Sample package",null);
        Require(store.Active(game)==second && game.Downloads.Contains(pack),"archive does not replace exe");
        File.Delete(store.Location(pack));
        store.Remove(game,pack,false);
        Require(store.Active(game)==second && game.Downloads.Count==1,"missing record");
        File.Delete(store.Location(first)); File.Delete(store.Location(second));
        File.Delete(path); Directory.Delete(store.Root); Directory.Delete(dir);
        Console.WriteLine("Managed downloads OK");
    }
    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        string row="<tr class=\"zip\"><td><a class=\"attachment-link\" href=\"https://flingtrainer.com/downloads/example,,\">{name}</a></td>"+
            "<td class=\"attachment-date\">2026-09-03 23:22</td><td class=\"attachment-size\">13.67 MB</td></tr>";
        string standalone="Onimusha.Way.of.the.Sword.v1.0.Plus.20.Trainer-FLiNG";
        string auto="Onimusha.Way.of.the.Sword.LatestVersion.Plus.39.Trainer-FLiNG";
        var editions=Site.Releases(row.Replace("{name}",auto)+row.Replace("{name}",standalone));
        Require(editions.Single().Name==standalone,"auto-updating installer listed");
        Require(!Site.Standalone("WandSetup.Trainer.exe") && !Site.Standalone("Game.Auto-Updating.Trainer") &&
            !Site.Standalone("WeMod-Trainer.exe") && Site.Standalone("Wandering.Sword.v1.0.Plus.10.Trainer-FLiNG"),"filter");
        Console.WriteLine("Standalone selection OK");
        LibraryChecks();
        if(args.Length==0) return;
        foreach(string slug in args)
        {
            try {
                string page="https://flingtrainer.com/trainer/"+slug+"/";
                var available=Site.Check(page).GetAwaiter().GetResult();
                var selected=slug=="onimusha-way-of-the-sword-trainer"?available.Single(x=>x.Name==standalone):available.First();
                Console.WriteLine(selected);
                var result=Site.Package(page,selected).GetAwaiter().GetResult();
                string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".tmp");
                try {
                    Site.SavePackage(path,result.Bytes);
                    Require(new FileInfo(path).Length==result.Bytes.Length,"saved size");
                    Console.WriteLine("Saved test data: {0} bytes, {1}",result.Bytes.Length,result.Extension);
                    if(result.Extension==".exe") {
                        Require(!Site.PlatformExe(path),"platform installer");
                        Console.WriteLine(FileVersionInfo.GetVersionInfo(path).OriginalFilename);
                    }
                } finally {if(File.Exists(path)) File.Delete(path);}
            } catch(Exception ex) {Console.WriteLine("FAIL: "+ex.GetBaseException().Message); Environment.ExitCode=1;}
        }
    }
}
