namespace EpitaphLog;

public record Player(string Name, string Class, int? Level, int HP, int MaxHP, int SP, int MaxSP, float? Exp, string[] Effects);
public record Place(string Scene, string Server, string Area, int[] Ids, bool Inferred = false)
{
    public string Label => Server + (Inferred ? " (inferred)" : "");
}
public record Snapshot(DateTimeOffset At, string State, Player? Player = null, Place? Place = null);
public record Visit(DateTimeOffset At, string Player, Place Place);
public static class Paths
{
    public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Epitaph Log");
}
