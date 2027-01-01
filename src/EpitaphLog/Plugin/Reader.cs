using System.Text;
namespace EpitaphLog;

public delegate int ReadBlock(nint address, Span<byte> buffer);

public sealed class Reader(ReadBlock read, int townOffset)
{
    static readonly string[] Servers = ["Unknown", "Δ Delta", "Θ Theta", "Λ Lambda", "Σ Sigma", "Ω Omega"];
    static readonly string[] Towns = ["", "Mac Anu", "Dun Loireag", "Carmina Gadelica", "Fort Ouph", "Lia Fail", "Net Slum"];
    static readonly string[] Classes = ["Twin Blade", "Blademaster", "Heavy Blade", "Heavy Axeman", "Long Arm", "Wavemaster"];
    static Dictionary<int,string[]> Table(string file)
    {
        using var stream = typeof(Reader).Assembly.GetManifestResourceStream("EpitaphLog." + file + ".csv")!;
        using var input = new StreamReader(stream);
        input.ReadLine();
        var rows = new Dictionary<int,string[]>();
        while (input.ReadLine() is string line)
        {
            var parts = line.Trim('"').Split("\",\"");
            rows.Add(int.Parse(parts[0]), parts);
        }
        return rows;
    }
    static readonly Dictionary<int,string[]> Words = Table("Keywords"), Icons = Table("Conditions");
    bool Fetch(nint address, Span<byte> data) => address > 65536 && address < 0x7fffffffffffL && read(address,data)==data.Length;
    int Byte(nint address)
    {
        Span<byte> data = stackalloc byte[1];
        return Fetch(address,data) ? data[0] : -1;
    }
    public Place? Area(nint scene, bool town)
    {
        Span<byte> buf = stackalloc byte[12];
        if (town)
        {
            if (!Fetch(scene+townOffset,buf[..2])) return null;
            int t = BitConverter.ToUInt16(buf);
            return t is >=1 and <=6 ? new("Town",t==6?"—":Servers[t],Towns[t],[]) : null;
        }
        int s=Byte(scene+20440), dungeon=Byte(scene+28217);
        if (dungeon<0 || !Fetch(scene+13660,buf)) return null;
        int[] ids=[BitConverter.ToInt32(buf),BitConverter.ToInt32(buf[4..]),BitConverter.ToInt32(buf[8..])];
        if (ids.Any(id=>!Words.ContainsKey(id)) || ids.Distinct().Count()!=3) return null;
        int mask=ids.Aggregate(31,(m,id)=>m & int.Parse(Words[id][2]));
        if (mask==0) return null;
        bool inferred=s is <1 or >5 || (mask & (1<<(s-1)))==0;
        if (inferred) s=mask switch {1=>1,2=>2,4=>3,8=>4,16=>5,_=>0};
        return new(dungeon==0?"Field":"Dungeon", Servers[s], string.Join("  /  ",ids.Select(id=>Words[id][1])),ids,inferred && s!=0);
    }
    string Name(ReadOnlySpan<byte> entry)
    {
        long len=BitConverter.ToInt64(entry[16..]);
        if (len is <1 or >64 || len>BitConverter.ToInt64(entry)) return "";
        Span<byte> text=stackalloc byte[(int)len];
        if (!Fetch((nint)BitConverter.ToInt64(entry[8..]),text)) return "";
        var name=Encoding.UTF8.GetString(text);
        return name.Any(c=>char.IsControl(c)||c=='\ufffd')?"":name;
    }
    public Player? Self(nint h)
    {
        Span<byte> entry=stackalloc byte[40], header=stackalloc byte[16], aux=stackalloc byte[24];
        if (!Fetch(h+10096,entry) || !Fetch(h+5536,header)) return null;
        string name=Name(entry);
        long count=BitConverter.ToInt64(header[8..]);
        if (name.Length==0 || count is <0 or >3) return null;
        int index=0;
        if (count>0)
        {
            // Skip ambiguous matches instead of showing another party member.
            index=-1;
            Span<byte> other=stackalloc byte[40];
            for(int i=0;i<count;i++)
            {
                if (!Fetch((nint)BitConverter.ToInt64(header)+56*i,other)) return null;
                if (Name(other)!=name) continue;
                if (index>=0) return null;
                index=i;
                other.CopyTo(entry);
            }
            if (index<0) return null;
        }
        int mh=BitConverter.ToUInt16(entry[26..]), ms=BitConverter.ToUInt16(entry[30..]);
        if (mh is <1 or >9999 || ms>9999) return null;
        int hp=Math.Clamp((int)BitConverter.ToInt16(entry[24..]),0,mh), sp=Math.Clamp((int)BitConverter.ToInt16(entry[28..]),0,ms);
        ulong mask=BitConverter.ToUInt64(entry[32..]);
        var effects=new List<string>();
        for(int i=0;i<64;i++) if ((mask&(1UL<<i))!=0)
            effects.Add(i==35?"Slow icon":i==19 || i>35?$"Effect {i}":Icons[i][1].Replace('-',' '));
        int? level=null;
        float? exp=null;
        int cls=-1;
        int valid=Byte(h+400);
        if (valid>0 && (valid&1)!=0)
        {
            cls=Byte(h+20938);
            if (Fetch(h+460,aux[..2]) && BitConverter.ToUInt16(aux) is >=1 and <=200) level=BitConverter.ToUInt16(aux);
        }
        if (Byte(h+21372)==1 && Fetch(h+20356+index*28,aux) && aux[0]==1)
        {
            int lv=BitConverter.ToUInt16(aux[18..]);
            if (lv is >=1 and <=99) level=lv;
            float value=BitConverter.ToSingle(aux[20..]);
            if (value is >=0 and <=1) exp=value;
        }
        return new(name,cls>=0 && cls<Classes.Length?Classes[cls]:"",level,hp,mh,sp,ms,exp,effects.ToArray());
    }
}
