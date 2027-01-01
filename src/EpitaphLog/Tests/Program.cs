using EpitaphLog;
using System.Text;
using ChaosGate;
int checks=0;
void Check(bool ok,string name)
{
    if(!ok) throw new Exception(name);
    Console.WriteLine($"PASS {++checks}  {name}");
}
Check(new Plugin() is IChaosPlugin,"framework interface");
byte[] data=new byte[260000];
int Read(nint addr, Span<byte> buf)
{
    if (addr<0 || addr>data.Length-buf.Length) return 0;
    data.AsSpan((int)addr,buf.Length).CopyTo(buf);
    return buf.Length;
}
var reader=new Reader(Read,Plugin.TownOffset("0.1.825.0"));
const int s=100000,h=s+128;
void Set(int at,long value)=>BitConverter.GetBytes(value).CopyTo(data,at);
void Short(int at,short value)=>BitConverter.GetBytes(value).CopyTo(data,at);
void Member(int entry, int ptr, string name, short hp)
{
    var text=Encoding.UTF8.GetBytes(name);
    text.CopyTo(data,ptr);
    Set(entry,text.Length); Set(entry+8,ptr); Set(entry+16,text.Length);
    Short(entry+24,hp);Short(entry+26,1200);Short(entry+28,240);Short(entry+30,480);
    Set(entry+32,(1L<<20)|(1L<<22));
}
Check(reader.Area(s,false)==null,"reject empty scene");
data[s+20440]=1;
Short(s+13664,13);Short(s+13668,26);
var area=reader.Area(s,false)!;
Check(area.Area=="Bursting  /  Passed Over  /  Aqua Field" && area.Server=="Δ Delta","three keyword IDs + server");
data[s+20440]=0;
Check(reader.Area(s,false)!.Inferred,"infer unique server");
data[s+20440]=1; data[s+28217]=1;
var dungeon=reader.Area(s,false)!;
Check(dungeon.Scene=="Dungeon","dungeon transition");
Short(s+31872,2);
var town=reader.Area(s,true)!;
Check(town.Area=="Dun Loireag","town");
Check(Plugin.TownOffset("0.1.825.1")==32008 && Plugin.TownOffset("v0.1.825a_1")==32008,"updated build");
Check(Plugin.TownOffset("0.1.825.2")==0,"reject unverified build");
var updated=new Reader(Read,Plugin.TownOffset("0.1.825.1"));
Short(s+32008,3);
Check(updated.Area(s,true)?.Area=="Carmina Gadelica" && reader.Area(s,true)?.Area=="Dun Loireag","separate town layouts");
Check(updated.Area(s,false)?.Area==area.Area,"new build keyword lookup");
Member(h+10096,190000,"Mira",900);
data[h+400]=1;data[h+20938]=5;Short(h+460,37);
data[h+21372]=1;data[h+20356]=1;BitConverter.GetBytes(.72f).CopyTo(data,h+20376);
var player=reader.Self(h)!;
Check(player is {Name:"Mira",Class:"Wavemaster",HP:900,SP:240,Level:37,Exp:.72f},"solo stats");
Check(player.Effects.SequenceEqual(new[]{"hp regen","haste"}),"status bits");
Set(h+5536,150000); Set(h+5544,2);
Member(150000,191000,"Other",1200); Member(150056,192000,"Mira",0);
Check(reader.Self(h) is {HP:0,Exp:null},"party self and down state");
Member(150000,191000,"Mira",1200);
Check(reader.Self(h)==null,"ambiguous party");
var folder=Path.Combine(Path.GetTempPath(),"EpitaphCheck-"+Guid.NewGuid().ToString("N"));
var journal=new Journal(folder);
var time=DateTimeOffset.Now.AddSeconds(-3);
void Feed(Place? place,int n)
{
    for(int i=0;i<n;i++) journal.Save(new(time=time.AddMilliseconds(100),"Live",player,place));
}
int Count()=>Directory.GetFiles(folder,"Visits*").Sum(f=>File.ReadLines(f).Count());
Feed(area,2);Check(Count()==0,"ignore transient scene");
Feed(area,4);Feed(null,4);Feed(dungeon,5);Check(Count()==1,"no duplicate on dungeon or missing frames");
Feed(town,4);Feed(area,10);Check(Count()==2,"log return visit");
Console.WriteLine(folder);
