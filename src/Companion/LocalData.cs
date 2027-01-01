using System.IO;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.VisualBasic.FileIO;
using System.Runtime.InteropServices;

namespace Twilight;

record Player(string Name,string Class,int? Level,int HP,int MaxHP,int SP,int MaxSP,double? Exp,string[]? Effects);
record Place(string Scene,string Server,string Area,int[]? Ids,bool Inferred=false)
{
    public string Label => Server+(Inferred?" (inferred)":"");
    public string[] Words => (Area??"").Split('/',StringSplitOptions.TrimEntries);
    public string Key => Route.KeyFor(Server,Words);
}
record Sample(DateTimeOffset At,string State,Player? Player,Place? Place);
record Visit(DateTimeOffset At,string Player,Place Place);
record Route(string Server,string[] Words,int Level,string Element,bool Saved)
{
    public string Key => KeyFor(Server,Words);
    public static string KeyFor(string server,string[] words) =>
        string.Join("|",new[]{Short(server)}.Concat(words)).Trim().Replace('’','\'').ToLowerInvariant();
    public static string Short(string server) => server.Trim().Split(' ').Last();
}
record Item(string Name, DateTimeOffset First, DateTimeOffset Last);
record Note(string Text,int Rating,bool Pinned);
class TimeLog
{
    public double Seconds {get;set;}
    public Dictionary<string,double> Scenes {get;set;} = new();
    public int? FirstLevel {get;set;}
    public int? LatestLevel {get;set;}
}
class Profile
{
    public string DeskPort {get;set;}="";
    public bool Contrast {get;set;}
    public bool OnTop {get;set;}
    public bool Large {get;set;}
    public bool HideNames {get;set;}
    public int BreakMinutes {get;set;}
    public bool TrackItems {get;set;}=true;
    public bool Sound {get;set;}
    public Dictionary<string,Note> Notes {get;set;}=new();
    public Dictionary<string,Item> Items {get;set;}=new();
    public Dictionary<string, Dictionary<string,TimeLog>> History {get;set;}=new();
}
class LocalData
{
    public readonly string Root, Log, Home, Game, Gate;
    public readonly string Store;
    public Profile Pref;
    public List<Visit> Visits=new();
    public Dictionary<string,Route> Routes=new();
    public Dictionary<string,int> Quantities=new();
    public Dictionary<int,(string Name,int Mask)> Catalog=new();
    public HashSet<string> Enabled=new();
    public string Version="Unavailable",Channel="—",PluginVersion="—";
    public Sample? Live, Last;
    public string Error="", SaveError="";
    public int Skipped;
    public double Session;
    public string SessionPlayer="";
    public bool Dirty;
    string visitStamp="", itemStamp="", dbStamp="";
    DateTimeOffset? previous;
    public LocalData(string root,string log,string home)
    {
        Root=root;Log=log;Home=home;
        var baseDir=Directory.GetParent(Path.TrimEndingDirectorySeparator(root))?.FullName??root;
        Game=Path.Combine(baseDir,"Epitaph");
        Gate=Directory.GetDirectories(baseDir,"ChaosGate-*").OrderByDescending(p=>p).FirstOrDefault()??Path.Combine(baseDir,"ChaosGate");
        Store=Path.Combine(home,"companion.json");
        Pref=File.Exists(Store)? Read<Profile>(Store)??throw new InvalidDataException("Unreadable settings. Restore companion.json from a backup."):new();
        ReadSetup();
    }
    static FileStream Open(string path) => File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
    static T? Read<T>(string file)
    {
        try{using var s=Open(file);return JsonSerializer.Deserialize<T>(s);}
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return default;}
    }
    public void ReadSetup()
    {
        var v=Read<Dictionary<string,JsonElement>>(Path.Combine(Game,"Data","public-install.json"));
        Version=v?.GetValueOrDefault("version").ToString()??"Unavailable";
        Channel=v?.GetValueOrDefault("channel").ToString()??"—";
        var setup=Read<Dictionary<string,JsonElement>>(Path.Combine(Gate,"data","plugins.json"));
        Enabled=setup?.GetValueOrDefault("Enabled") is {ValueKind:JsonValueKind.Array} plugins ?
            plugins.EnumerateArray().Select(x=>x.ToString()).ToHashSet():new();
        var plugin=Read<Dictionary<string,JsonElement>>(Path.Combine(Gate,"data","plugins","EpitaphLog","plugin.json"));
        PluginVersion=plugin?.GetValueOrDefault("Version").ToString()??"—";
        using var table=typeof(LocalData).Assembly.GetManifestResourceStream("Twilight.Keywords.csv");
        Catalog.Clear();
        if(table!=null){
            using var csv=new TextFieldParser(table);
            csv.SetDelimiters(",");csv.ReadFields();
            while(!csv.EndOfData){
                var c=csv.ReadFields();
                if(c?.Length>=3 && int.TryParse(c[0],out var id) && int.TryParse(c[2],out var mask))Catalog[id]=(c[1],mask);
            }
        }
    }
    public void Save()
    {
        if(!Dirty)return;
        try {
            Directory.CreateDirectory(Home);
            File.WriteAllText(Store+".tmp",JsonSerializer.Serialize(Pref));
            File.Move(Store+".tmp",Store,true);
            Dirty=false;SaveError="";
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException){ SaveError="Could not save personal history. Check folder permissions."; }
    }
    public void Tick(DateTimeOffset now)
    {
        var s=Read<Sample>(Path.Combine(Log,"Live.json"));
        if(s!=null)Last=s;
        Live=Last!=null && (now-Last.At).TotalSeconds is >=-1 and <=4 ? Last:null;
        var p=Live?.Player;
        if(p==null || string.IsNullOrWhiteSpace(p.Name)){
            previous=null;Session=0;SessionPlayer="";return;
        }
        var at=Live!.At;
        if(SessionPlayer!=p.Name || previous==null || (at-previous.Value).TotalSeconds>5){
            Session=0;previous=at;SessionPlayer=p.Name;
        }
        var delta=(at-previous!.Value).TotalSeconds;
        if(delta<0)return;
        previous=at;
        if(!Pref.History.TryGetValue(p.Name,out var days))Pref.History[p.Name]=days=new();
        var day=at.LocalDateTime.ToString("yyyy-MM-dd");
        if(!days.TryGetValue(day,out var times))days[day]=times=new();
        if(p.Level!=null && times.LatestLevel!=p.Level){times.FirstLevel??=p.Level;times.LatestLevel=p.Level;Dirty=true;}
        if(delta==0)return;
        var scene=Live.Place?.Scene??"Other";
        Session+=delta;times.Seconds+=delta;times.Scenes[scene]=times.Scenes.GetValueOrDefault(scene)+delta;Dirty=true;
    }
    static string Stamp(IEnumerable<string> files)=>string.Join(";",files.Order().Select(f=>$"{f}|{File.GetLastWriteTimeUtc(f).Ticks}|{new FileInfo(f).Length}"));
    public bool Refresh(bool force=false)
    {
        var errors=new List<string>(); bool changed=force;
        void Try(string kind,Action action){
            try{action();}catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or System.Xml.XmlException or FormatException or DllNotFoundException or MalformedLineException){errors.Add(kind+" unavailable");}
        }
        if(force)Try("Setup",ReadSetup);
        Try("Visits",()=>{
            var files=Directory.Exists(Log)? Directory.GetFiles(Log,"Visits-*.jsonl"):[];
            var stamp=Stamp(files);
            if(!force&&stamp==visitStamp)return;
            var list=new List<Visit>();int skipped=0;
            foreach(var f in files){
                using var sr=new StreamReader(Open(f));
                while(sr.ReadLine() is string line){
                    try{
                        var r=JsonSerializer.Deserialize<Visit>(line);
                        if(r?.Place?.Words.Length==3 && r.Place.Server!=null && r.At!=default)
                            list.Add(r with {Player=string.IsNullOrWhiteSpace(r.Player)?"Unknown":r.Player});
                        else skipped++;
                    }catch(JsonException){skipped++;}
                }
            }
            Visits=list.DistinctBy(x=>(x.At,x.Player,x.Place.Key)).OrderByDescending(x=>x.At).ToList();
            Skipped=skipped;visitStamp=stamp;changed=true;
        });
        Try("Items",()=>{
            if(!Pref.TrackItems){Quantities.Clear();itemStamp="";return;}
            var dir=Path.Combine(Game,"Data","Notifications");
            var files=Directory.Exists(dir)?Directory.GetFiles(dir,"Public-*.xml"):[];
            var stamp=Stamp(files);
            if(!force && itemStamp==stamp)return;
            Dictionary<string,int> qty=new();
            foreach(var path in files){
                using var stream=Open(path);
                foreach(var item in XDocument.Load(stream).Descendants("item")){
                    string? name=item.Element("name")?.Value.Trim();
                    if(!string.IsNullOrEmpty(name)&&int.TryParse(item.Element("quantity")?.Value,out int n)&&n>0)
                        qty[name]=qty.GetValueOrDefault(name)+n;
                }
            }
            var now=DateTimeOffset.Now;
            foreach(var name in qty.Keys){
                if(!Pref.Items.TryGetValue(name,out var item))Pref.Items[name]=new(name,now,now);
                else if(Quantities.GetValueOrDefault(name)!=qty[name])Pref.Items[name]=item with {Last=now};
                Dirty=true;
            }
            Quantities=qty;itemStamp=stamp;changed=true;
        });
        Try("Planner",()=>{
            var db=Path.Combine(Root,"app","twilight.sqlite3");
            if(!File.Exists(db))db=Path.Combine(Path.GetDirectoryName(Game)!,"Twilight Key","app","twilight.sqlite3");
            var stamp=File.Exists(db)?Stamp([db]):"missing";
            if(!force && dbStamp==stamp)return;
            Routes=File.Exists(db)?Planner.Read(db):new();
            dbStamp=stamp;changed=true;
        });
        Error=string.Join("   •   ",errors);
        return changed;
    }
    public Note GetNote(string k)=>Pref.Notes.GetValueOrDefault(k)??new("",0,false);
    public static string Duration(double s)=>$"{(int)s/3600:00}:{(int)s/60%60:00}:{(int)s%60:00}";
}

static class Planner
{
    // Use Windows' SQLite provider in read-only mode. A busy file is retried at the next refresh.
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)]string name,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,int n,out IntPtr stmt,IntPtr tail);
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_column_text(IntPtr stmt,int index);
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
    public static Dictionary<string,Route> Read(string path)
    {
        var result=new Dictionary<string,Route>();
        var rc=sqlite3_open_v2(path,out var db,1,IntPtr.Zero);
        try{
            if(rc!=0||sqlite3_prepare_v2(db,"SELECT server,a,b,c,level,element,saved FROM previews",-1,out var stmt,IntPtr.Zero)!=0)throw new IOException();
            try{
                string Col(int i)=>Marshal.PtrToStringUTF8(sqlite3_column_text(stmt,i))??"";
                while((rc=sqlite3_step(stmt))==100){
                    var r=new Route(Col(0),[Col(1),Col(2),Col(3)],int.Parse(Col(4)),Col(5),Col(6)=="1");
                    result[r.Key]=r;
                }
                if(rc!=101)throw new IOException();
            }finally{sqlite3_finalize(stmt);}
        }finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
        return result;
    }
}
