using System.IO;
using System.IO.Ports;
using System.Text.Json;
namespace Twilight;

sealed class DeskLink : IDisposable
{
    // The worker owns the COM handle. Keep only the newest frame during reconnects.
    record Pending(string Port,string Frame,long Created);
    volatile Pending pending=new("","",0);
    volatile bool quit;
    volatile string status="Off";
    public string Status=>status;
    Task? worker;
    public static string Frame(LocalData d,DateTimeOffset now,bool reminder=false){
        string Clean(string? s,int limit=30)=>new((s??"").Take(limit)
            .Select(c=>c is >= ' ' and <= '~'?c:c=='’'?'\'':'?').ToArray());
        var s=d.Live;
        var clock=now.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture);
        var ttl=s==null?0:Math.Clamp((int)(4000-(now-s.At).TotalMilliseconds),0,4000);
        if(s?.Player is not Player p || ttl==0)
            return JsonSerializer.Serialize(new{tk=1,clock,state=ttl==0?"Waiting for game":"Select character"});
        var a=s.Place;
        var route=a==null?null:d.Routes.GetValueOrDefault(a.Key);
        return JsonSerializer.Serialize(new{
            tk=1,clock,ttl,name=d.Pref.HideNames?"Player":Clean(p.Name,20),job=Clean(p.Class),
            lv=p.Level,hp=p.HP,mh=p.MaxHP,sp=p.SP,ms=p.MaxSP,xp=p.Exp,
            effects=(p.Effects??[]).Take(12).Select(e=>Clean(e,24)),
            server=a==null?"":Clean(Route.Short(a.Server??""))+(a.Inferred?" (?)":""),
            scene=Clean(a?.Scene),area=Clean(a?.Area,96),
            preview=route==null?"":Clean($"Lv {route.Level}  {route.Element}"),
            seconds=(int)d.Session,reminder
        });
    }
    public void Push(LocalData d,DateTimeOffset now,bool reminder){
        var port=d.Pref.DeskPort??"";
        pending=new(port,port==""?"":Frame(d,now,reminder),Environment.TickCount64);
        if(port==""){status="Off";return;}
        if(worker==null){status="Connecting";worker=Task.Run(Run);}
    }
    internal static string ForWire(string frame,int delayMs){
        var packet=System.Text.Json.Nodes.JsonNode.Parse(frame)!;
        if(packet["ttl"] is not {} ttl)return frame;
        int remaining=ttl.GetValue<int>()-Math.Max(0,delayMs);
        if(remaining<=0)return "{\"tk\":1,\"state\":\"Waiting for game\"}";
        packet["ttl"]=remaining;
        return packet.ToJsonString();
    }
    void Run(){
        while(!quit){
            var port=pending.Port;
            if(port==""){Thread.Sleep(150);continue;}
            try{
                status="Waiting for "+port;
                using var usb=new SerialPort(port,115200){ReadTimeout=350,WriteTimeout=400};
                usb.Open();
                status="Waiting for Twilight Key on "+port;
                long seen=0;
                while(!quit && pending.Port==port){
                    string line;
                    try{line=usb.ReadLine().Trim();}catch(TimeoutException){
                        if(Environment.TickCount64-seen>3500)status="Waiting for device on "+port;
                        continue;
                    }
                    if(line!="TK1?" && line!="TK1+")continue;
                    seen=Environment.TickCount64;
                    var next=pending;
                    if(quit||next.Port!=port)break;
                    if(seen-next.Created>1600)continue;
                    usb.WriteLine(ForWire(next.Frame,(int)(seen-next.Created)));
                    status=(line=="TK1+"?"Connected on ":"Sending to ")+port;
                }
            }catch(Exception e) when(e is IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException or TimeoutException){
                if(pending.Port==port)status=port+" unavailable, retrying";
                Thread.Sleep(1200);
            }
        }
    }
    public void Dispose()=>quit=true;
}
