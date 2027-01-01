using System.Text.Json;
namespace EpitaphLog;

public sealed class Journal(string folder)
{
    string? active, candidate;
    int hits;
    DateTimeOffset lastSeen;
    string? lastJson;
    DateTimeOffset lastWrite;
    readonly string session=Guid.NewGuid().ToString("N")[..8];

    public void Save(Snapshot sample)
    {
        Directory.CreateDirectory(folder);
        if (sample.At-lastSeen>TimeSpan.FromSeconds(45)) { active=null; candidate=null; }
        var p=sample.Place;
        if (p==null) candidate=null;
        else
        {
            lastSeen=sample.At;
            string key=p.Scene=="Town"?"town":string.Join(",",p.Ids);
            string identity=key+"|"+p.Server;
            if (identity!=candidate) { candidate=identity; hits=0; }
            hits++;
            if (hits>=2 && key=="town") active=null;
            else if (hits>=3 && key!="town" && (p.Server!="Unknown" || hits>=10))
            {
                string current=identity;
                if (active!=current && active!=key+"|Unknown" && !(p.Server=="Unknown" && active?.StartsWith(key+"|")==true))
                {
                    var visit=new Visit(sample.At,sample.Player?.Name??"",p);
                    string path=Path.Combine(folder,$"Visits-{sample.At:yyyy-MM-dd}-{session}.jsonl");
                    File.AppendAllText(path,JsonSerializer.Serialize(visit)+"\n");
                    active=current;
                }
            }
        }
        string payload=JsonSerializer.Serialize(sample with { At=default });
        if (payload==lastJson && sample.At-lastWrite<TimeSpan.FromSeconds(1)) return;
        var target=Path.Combine(folder,"Live.json");
        File.WriteAllText(target+"."+session,JsonSerializer.Serialize(sample));
        File.Move(target+"."+session,target,true);
        lastWrite=sample.At;
        lastJson=payload;
    }
}
