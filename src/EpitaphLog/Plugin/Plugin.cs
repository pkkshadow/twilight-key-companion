using ChaosGate;
using System.Collections.Concurrent;
namespace EpitaphLog;

public sealed class Plugin : IChaosPlugin, IDisposable
{
    sealed class Scene(string key, string pattern) : IDisposable
    {
        RootWatch? watch;
        ulong hits;
        double retry;
        public nint Address {get;private set;}
        public double Seen {get;private set;}=double.NegativeInfinity;
        public string? Error {get;private set;}
        public void Poll(PluginContext ctx,double now)
        {
            if (watch==null && now>=retry)
            {
                retry=now+10;
                if (!ctx.Memory.Available) { Error="Waiting for game memory"; return; }
                var addr=ctx.Memory.Resolve("epitaphlog-"+key,pattern);
                if (addr==0) {Error="Unsupported "+key+" scene";return;}
                foreach (int slot in new[]{2,3,0,1})
                    if ((watch=ctx.Memory.ArmRoot(slot,addr,out _))!=null) break;
                Error=watch==null?"No free "+key+" scene watch":null;
                ctx.Log.Info(Error??key+" reader ready");
            }
            if (watch!=null && watch.Latest(out var args,out var n) && n!=hits)
            {
                Address=(nint)args.Arg2;
                hits=n;
                Seen=now;
            }
        }
        public void Dispose()=>watch?.Dispose();
    }

    readonly Scene field=new("field","55 41 57 41 56 56 57 53 48 81 EC E8 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 60 FE FF FF FF 48 89 D7 48 FF 82 50 B5 00 00");
    Scene town=null!;
    public const string OldTown="55 41 57 41 56 56 57 53 48 81 EC E8 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 60 FE FF FF FF 48 89 D7 48 89 CE 48 FF 82 20 70 00 00";
    public const string UpdatedTown="55 41 57 41 56 56 57 53 48 81 EC E8 00 00 00 48 8D AC 24 80 00 00 00 48 C7 45 60 FE FF FF FF 48 89 D7 48 89 CE 48 FF 82 A8 70 00 00";
    public static int TownOffset(string version) => version.TrimStart('v') switch
    {
        "0.1.825" or "0.1.825.0" or "0.1.825a" => 31872,
        "0.1.825.1" or "0.1.825a_1" => 32008,
        _ => 0
    };
    int townOffset;
    readonly BlockingCollection<Snapshot> queue=new(64);
    PluginContext ctx=null!;
    Reader reader=null!;
    Task? worker;
    double next;
    volatile string? failure;
    string? reported;
    public void Initialize(PluginContext context)
    {
        ctx=context;
        townOffset=TownOffset(ctx.Game.ClientVersion);
        town=new Scene(townOffset==32008?"town-825-1":"town",townOffset==32008?UpdatedTown:OldTown);
        reader=new Reader(ctx.Memory.ReadBytes,townOffset);
        ctx.Log.Info("Epitaph Log started for "+ctx.Game.ClientVersion+" writing to "+Paths.Folder);
        worker=Task.Run(Write);
    }
    void Write()
    {
        var journal=new Journal(Paths.Folder);
        foreach(var sample in queue.GetConsumingEnumerable())
        {
            try { journal.Save(sample); failure=null; }
            catch(Exception e) { failure=e.Message; }
        }
    }
    public void Draw()
    {
        var now=Environment.TickCount64/1000d;
        if (now<next) return;
        next=now+0.2;
        if (failure!=reported) { reported=failure; if (reported!=null) ctx.Log.Error(reported); }
        var at=DateTimeOffset.Now;
        if (townOffset==0)
        {
            queue.TryAdd(new(at,"Unsupported client "+ctx.Game.ClientVersion));
            return;
        }
        field.Poll(ctx,now);
        town.Poll(ctx,now);
        var source=town.Seen>=field.Seen?town:field;
        if (now-source.Seen>0.32 || source.Address==0)
        {
            queue.TryAdd(new(at,town.Error??field.Error??"Waiting for a character"));
            return;
        }
        bool inTown=source==town;
        var place=reader.Area(source.Address,inTown);
        var player=reader.Self(source.Address+(inTown?0:128));
        queue.TryAdd(new(at,player!=null?"Live":"Waiting for player stats",player,place));
    }
    public void Dispose()
    {
        field.Dispose();
        town.Dispose();
        queue.TryAdd(new(DateTimeOffset.Now,"Disconnected"));
        queue.CompleteAdding();
        worker?.Wait(500);
    }
}
