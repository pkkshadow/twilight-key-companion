using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Twilight;

public partial class MainWindow : Window
{
    readonly LocalData data;
    Profile P=>data.Pref;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly List<Button> tabs=new();
    readonly string[] sections=["Dashboard","Adventure Log","Keywords","Collection","Chronicles","Connection","Settings"];
    readonly string[] icons=["\uE80F","\uE81D","\uE8D7","\uE7B8","\uE9D2","\uE701","\uE713"];
    readonly string[] subtitles=[
        "Your character and latest journeys in The World.",
        "One entry per logged visit. A field and its dungeon normally share one entry.",
        "Review visited areas and bookmarks. Level and element appear when an optional planner preview matches.",
        "Items seen in local notifications across all characters. Quantities reflect the latest snapshot, not lifetime loot or inventory.",
        "Milestones are local to this companion. Recorded time includes only fresh character updates while it is open.",
        "Local client information only. A quiet feed does not establish whether the server is online.",
        "Changes apply to this companion only. Game and ChaosGate settings stay untouched."
    ];
    int page,ticks;
    string? character,server;
    string mode="All";
    readonly string[] queries=Enumerable.Repeat(string.Empty,7).ToArray();
    Action update=()=>{};
    DateTimeOffset noticeUntil;
    double lastBreak;
    readonly DeskLink desk=new();
    DateTimeOffset remindUntil;
    bool keywordIndex;
    internal MainWindow(LocalData source,bool run=true)
    {
        data=source;
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        ApplyTheme();
        for(int i=0;i<sections.Length;i++){
            int n=i;
            var b=Btn("",()=>ShowPage(n));b.HorizontalContentAlignment=HorizontalAlignment.Left;
            b.Padding=new Thickness(12,11,5,11); b.Margin=new Thickness(0,2,0,2);
            var inner=new StackPanel{Orientation=Orientation.Horizontal};
            var glyph=T(icons[i],16);glyph.FontFamily=new FontFamily("Segoe MDL2 Assets");glyph.Width=28;
            inner.Children.Add(glyph);inner.Children.Add(T(sections[i],14,"Ink",true)); b.Content=inner;
            System.Windows.Automation.AutomationProperties.SetName(b,sections[i]);
            Nav.Children.Add(b);tabs.Add(b);
        }
        data.Refresh(true);data.Tick(DateTimeOffset.Now);ShowPage(0);Footer();
        timer.Tick+=(_,_)=>Pulse();
        if(run)timer.Start();
        Closing+=(_,_)=>{timer.Stop();desk.Dispose();data.Save();};
        PreviewKeyDown+=(_,e)=>{
            int k=(int)e.Key-(int)Key.D1;
            if(Keyboard.Modifiers==ModifierKeys.Control && k>=0 && k<7){ShowPage(k);e.Handled=true;}
            if(e.Key==Key.F5){OnReload(this,new());e.Handled=true;}
        };
    }
    Brush C(string id)=>(Brush)FindResource(id);
    void ApplyTheme()
    {
        string[] names=["Base","Panel","Rail","Line","Ink","Soft","Gold","Mint","Violet"];
        string[] colors=P.Contrast?["#030303","#121212","#090909","#424242","#FFFFFF","#EEEEEE","#FFE381","#88FFF1","#DDCAFF"]:
            ["#101426","#1B223C","#151B30","#303B5A","#F4F6FF","#B6C3DC","#FFCD83","#7DE7D2","#B6ACFF"];
        for(int i=0;i<names.Length;i++)Resources[names[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
        Surface.LayoutTransform=new ScaleTransform(P.Large?1.14:1,P.Large?1.14:1);
        Topmost=P.OnTop;
    }
    TextBlock T(string s,int size=14,string color="Ink",bool bold=false)=>new(){Text=s,Foreground=C(color),FontSize=size,TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
    Button Btn(string name,Action act,bool active=false){
        var b=new Button{Content=name,Margin=new Thickness(0,0,7,5),FontWeight=FontWeights.SemiBold};
        b.Background=active?new SolidColorBrush(Color.FromRgb(82,68,147)):C("Line");
        b.Click+=(_,_)=>act();return b;
    }
    static void Put(Panel p,params UIElement[] elements){foreach(var e in elements)p.Children.Add(e);}
    static WrapPanel Bar(params UIElement[] controls){var p=new WrapPanel{Margin=new Thickness(0,1,0,7)};Put(p,controls);return p;}
    Border Card(params UIElement[] elements){
        var p=new StackPanel();
        foreach(FrameworkElement el in elements){
            if(p.Children.Count>0)el.Margin=new Thickness(0,7,0,0);
            p.Children.Add(el);
        }
        return new Border{Background=C("Panel"),CornerRadius=new CornerRadius(10),Padding=new Thickness(17,13,17,14),Child=p,Margin=new Thickness(0,0,0,11)};
    }
    TextBlock SectionTitle(string s)=>new(){Text=s,FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=C("Ink"),Margin=new Thickness(0,4,0,9)};
    UniformGrid Numbers(params (string caption,string value)[] cells){
        var row=new UniformGrid{Rows=1};
        foreach(var x in cells){
            var block=Card(T(x.caption,13,"Soft"),T(x.value,22,"Gold",true));
            if(x!=cells.Last())block.Margin=new Thickness(0,0,9,11);row.Children.Add(block);
        }
        return row;
    }
    internal void ShowPage(int n)
    {
        if(page!=n){mode="All";server=null;}
        page=n;update=()=>{};Body.Children.Clear();Scroller.ScrollToTop();
        for(int i=0;i<tabs.Count;i++)tabs[i].Background=C(i==page?"Line":"Rail");
        Heading.Text=sections[n]; Subtitle.Text=subtitles[n];
        switch(n){
            case 0:Dashboard();break;
            case 1:LogBook();break;
            case 2:Keywords();break;
            case 3:Items();break;
            case 4:Chronicles();break;
            case 5:Connection();break;
            case 6:Settings();break;
        }
        update();
    }
    void Footer()
    {
        Signal.Text=data.Live?.Player!=null?"●  Live character":data.Live!=null?"●  Feed active":"○  Waiting for feed";
        Signal.Foreground=C(data.Live!=null?"Mint":"Gold");
        if(DateTimeOffset.Now<noticeUntil)return;
        Status.Text=!string.IsNullOrEmpty(data.SaveError)?data.SaveError:
            data.Error!=""?data.Error:
            $"Local only    /    {data.Visits.Count} visits    /    {data.Routes.Count} previews    /    {data.Pref.Items.Count} item names"+(data.Skipped>0?$"    /    {data.Skipped} unreadable entries":"");
    }
    void Notice(string message,int seconds=5){Status.Text=message;noticeUntil=DateTimeOffset.Now.AddSeconds(seconds);}
    void Pulse()
    {
        var now=DateTimeOffset.Now;
        data.Tick(now);ticks++;
        if(data.Session==0)remindUntil=default;
        desk.Push(data,now,P.BreakMinutes>0 && now<remindUntil);
        bool changed=ticks%5==0 && data.Refresh();
        if(ticks%10==0)data.Save();
        if(changed && page is 1 or 2 or 3 or 4)update();
        if(page==0 || page==5 || page==6 || (page==4 && ticks%15==0))update();
        if(data.Session<lastBreak)lastBreak=0;
        if(P.BreakMinutes>0 && data.Session-lastBreak>=60*P.BreakMinutes){
            remindUntil=now.AddSeconds(40);lastBreak=data.Session;Notice("Break reminder   /   Take a moment to rest your eyes and stretch.",40);
            if(P.Sound)System.Media.SystemSounds.Asterisk.Play();
        }
        Footer();
    }
    void OnReload(object sender,RoutedEventArgs e){
        data.Tick(DateTimeOffset.Now);data.Refresh(true);ShowPage(page);noticeUntil=default;Footer();
    }
    string DisplayName(string name)=>P.HideNames?"Player":name;
    static string When(DateTimeOffset t)=>t.LocalDateTime.ToString("MMM d, yyyy   HH:mm");
    string Recent(Visit v)=>DisplayName(v.Player)+"   •   "+When(v.At)+"   •   "+v.Place.Label;
    void Copy(string s){
        try{Clipboard.SetText(s);Notice("Copied to clipboard.");}catch(System.Runtime.InteropServices.COMException){Notice("Clipboard busy. Try again.");}
    }
    void Dashboard()
    {
        var identity=T("",22,"Ink",true);var place=T("",15,"Mint");var effects=T("",14,"Soft");
        var gauges=new UniformGrid{Rows=1};
        var bars=new List<(TextBlock,Border,Grid)>();
        foreach(var color in new[]{"Mint","Violet","Gold"}){
            var label=T("",14,"Ink",true);
            var line=new Grid{Height=6,Margin=new Thickness(0,9,0,4),Background=C("Line")};
            var fill=new Border{HorizontalAlignment=HorizontalAlignment.Left,Background=C(color),CornerRadius=new CornerRadius(3)};
            line.Children.Add(fill);
            var box=new StackPanel{Margin=new Thickness(0,6,14,4)};Put(box,label,line);gauges.Children.Add(box);bars.Add((label,fill,line));
            line.SizeChanged+=(_,_)=>fill.Width=line.ActualWidth*(double)(fill.Tag??0.0);
        }
        void Meter(int i,string text,double? value){
            var (label,fill,line)=bars[i];label.Text=text;
            double ratio=Math.Clamp(value??0,0,1);fill.Tag=ratio;fill.Width=line.ActualWidth*ratio;
        }
        var time=T("",14,"Soft");
        var activity=new StackPanel();
        Put(Body,Card(identity,place,gauges,effects,time),activity);
        var prevList=(List<Visit>?)null;
        update=()=>{
            var p=data.Live?.Player;var loc=data.Live?.Place;
            identity.Text=p==null?(data.Live?.State??"Waiting for a character"):DisplayName(p.Name)+"    /    "+p.Class+(p.Level!=null?$"    Lv. {p.Level}":"");
            place.Text=loc==null?(p==null?"Launch Epitaph through ChaosGate to see live stats.":"No current location reported."):loc.Label+"    •    "+loc.Area+"    •    "+loc.Scene;
            gauges.Visibility=p==null?Visibility.Collapsed:Visibility.Visible;
            if(p!=null){
                Meter(0,$"HP   {p.HP:N0} / {p.MaxHP:N0}",p.MaxHP>0?(double)p.HP/p.MaxHP:null);
                Meter(1,$"SP   {p.SP:N0} / {p.MaxSP:N0}",p.MaxSP>0?(double)p.SP/p.MaxSP:null);
                Meter(2,"EXP   "+(p.Exp?.ToString("P1")??"—"),p.Exp);
            }
            effects.Text=p==null?"Your saved journal is available offline.":"Effects   /   "+(p.Effects?.Length>0?string.Join("  •  ",p.Effects):"None reported");
            time.Text=p==null?(data.Last==null?"No local snapshot yet.":"Last snapshot   /   "+When(data.Last.At)):"This session   "+LocalData.Duration(data.Session)+"    •    Updated "+data.Live!.At.LocalDateTime.ToString("HH:mm:ss");
            if(prevList==data.Visits)return;
            prevList=data.Visits;activity.Children.Clear();
            Put(activity,Numbers(("Logged visits",data.Visits.Count.ToString()),("Unique areas",data.Visits.Select(x=>x.Place.Key).Distinct().Count().ToString()),("Words seen",data.Visits.SelectMany(x=>x.Place.Ids??[]).Distinct().Count().ToString())),SectionTitle("Recent journeys"));
            foreach(var v in data.Visits.Take(3)){
                var row=new DockPanel();
                var b=Btn("Copy",()=>Copy(string.Join(" ",v.Place.Words)));DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);
                var text=new StackPanel();Put(text,T(v.Place.Area,16,"Ink",true),T(Recent(v),13,"Soft"));row.Children.Add(text);
                activity.Children.Add(Card(row));
            }
            if(data.Visits.Count==0)activity.Children.Add(Card(T("Your next logged field visit will appear here.")));
            activity.Children.Add(Bar(Btn("Adventure Log",()=>ShowPage(1),true),Btn("Keywords",()=>ShowPage(2))));
        };
    }
    DataGrid Table(params (string title,string field,int width)[] cols)
    {
        var t=new DataGrid{Height=Math.Max(201,Math.Min(590,(ActualHeight>0?ActualHeight:Height)/(P.Large?1.14:1)-(page==2?430:344))),Margin=new Thickness(0,0,0,9)};
        var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.ForegroundProperty,C("Ink")));style.Setters.Add(new Setter(MarginProperty,new Thickness(11,0,6,0)));
        style.Setters.Add(new Setter(VerticalAlignmentProperty,VerticalAlignment.Center));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
        foreach(var c in cols)t.Columns.Add(new DataGridTextColumn{Header=c.title,Binding=new Binding(c.field),ElementStyle=style,
            Width=c.width>0?new DataGridLength(c.width):new DataGridLength(1,DataGridLengthUnitType.Star),MinWidth=c.width>0?c.width:265});
        return t;
    }
    TextBox SearchBox(){
        var q=new TextBox{Text=queries[page],Width=227,Margin=new Thickness(0,0,9,5),ToolTip="Filter rows as you type"};
        q.TextChanged+=(_,_)=>{queries[page]=q.Text;update();};
        System.Windows.Automation.AutomationProperties.SetName(q,"Search "+sections[page]);
        return q;
    }
    bool Match(string text)=>text.Contains(queries[page].Trim(),StringComparison.OrdinalIgnoreCase);
    IEnumerable<Visit> Personal()=>data.Visits.Where(v=>character==null || v.Player==character);
    Button Character(){
        var names=data.Visits.Select(x=>x.Player).Concat(P.History.Keys).Distinct().Order().ToList();
        var b=Btn(character==null?"All characters ▾":DisplayName(character)+" ▾",()=>{});
        var menu=new ContextMenu();
        foreach(string? name in new string?[]{null}.Concat(names)){
            var mi=new MenuItem{Header=new TextBlock{Foreground=Brushes.Black,Text=name==null?"All characters":P.HideNames?"Player "+(names.IndexOf(name)+1):name}};
            mi.Click+=(_,_)=>{character=name;ShowPage(page);};menu.Items.Add(mi);
        }
        b.Click+=(_,_)=>{menu.PlacementTarget=b;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;};return b;
    }
    void Export(DataGrid grid){
        if(grid.Items.Count==0){Notice("No rows to export.");return;}
        var dlg=new SaveFileDialog{Filter="CSV files|*.csv",FileName=sections[page]+" "+DateTime.Now.ToString("yyyy-MM-dd")+".csv"};
        if(dlg.ShowDialog(this)!=true)return;
        try{WriteCsv(grid,dlg.FileName);Notice("Exported "+grid.Items.Count+" rows.");}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){Notice("Export failed. Choose a writable file.");}
    }
    internal static void WriteCsv(DataGrid grid,string file){
            string Escape(string s){
                if(s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@')s="'"+s;
                return "\""+s.Replace("\"","\"\"")+"\"";
            }
            var cols=grid.Columns.Cast<DataGridTextColumn>().OrderBy(c=>c.DisplayIndex).ToArray();
            using var sw=new StreamWriter(file,false,new System.Text.UTF8Encoding(true));
            sw.WriteLine(string.Join(",",cols.Select(c=>Escape(c.Header.ToString()!))));
            foreach(var r in grid.Items){
                sw.WriteLine(string.Join(",",cols.Select(c=>Escape(r.GetType().GetProperty(((Binding)c.Binding).Path.Path)?.GetValue(r)?.ToString()??""))));
            }
    }
    internal void EditNote(string id,string name,bool rating)
    {
        var current=data.GetNote(id);
        var w=new Window{Title="Personal notes",Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=506,SizeToContent=SizeToContent.Height,Background=C("Base"),FontSize=P.Large?17:14};
        var stack=new StackPanel{Margin=new Thickness(20)};w.Content=stack;
        var text=new TextBox{Text=current.Text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MaxLength=2000,Height=120,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=C("Panel"),Foreground=C("Ink"),CaretBrush=C("Ink"),Padding=new Thickness(7)};
        var pin=new CheckBox{Content=T(rating?"Bookmark this area":"Favorite item"),IsChecked=current.Pinned,Foreground=C("Ink"),Margin=new Thickness(0,12,0,12)};
        var stars=new ComboBox{SelectedIndex=current.Rating,Margin=new Thickness(0,3,0,12),Visibility=rating?Visibility.Visible:Visibility.Collapsed};
        foreach(var option in new[]{"Unrated","1 / 5","2 / 5","3 / 5","4 / 5","5 / 5"})
            stars.Items.Add(new ComboBoxItem{Content=new TextBlock{Text=option,Foreground=Brushes.Black}});
        stars.SelectedIndex=current.Rating;
        var save=Btn("Save",()=>{
            P.Notes[id]=new(text.Text.Trim(),stars.SelectedIndex,pin.IsChecked==true);data.Dirty=true;data.Save();w.Close();update();
        },true);
        w.Resources.MergedDictionaries.Add(Resources);
        Put(stack,SectionTitle(name),text,pin,stars,Bar(save,Btn("Cancel",()=>w.Close())));
        w.ShowDialog();
    }
    record Line(string Id,string Phrase,string Server,string Date,string Player,string Count,string Info,string Mark,string Note,string Kind="",string Last="");
    Button ActionFor(DataGrid grid,string label,Action<Line> a)=>Btn(label,()=>{
        if(grid.SelectedItem is Line l)a(l);else Notice("Select a row first.");
    });
    static void Rows(DataGrid grid,List<Line> rows,TextBlock count){
        var prev=grid.SelectedItem as Line;
        grid.ItemsSource=rows;
        grid.SelectedItem=rows.FirstOrDefault(x=>x.Id==prev?.Id&&x.Date==prev?.Date)??rows.FirstOrDefault();
        count.Text=rows.Count==0?"No matching records.":rows.Count==1?"1 record":$"{rows.Count:N0} records";
    }
    void LogBook()
    {
        var grid=Table(("Visited","Date",169),("Server","Server",122),("Area","Phrase",0),("Character","Player",105),("Entry","Kind",90),("Rating","Mark",94),("Notes","Note",180));
        void Edit(Line l)=>EditNote(l.Id,l.Phrase,true);
        var count=T("",13,"Soft");
        var info=T("",14,"Mint");
        grid.SelectionChanged+=(_,_)=>{
            var r=grid.SelectedItem as Line;
            info.Text=r==null?"":r.Count+(r.Count=="1"?" visit":" visits")+" to this area    •    "+r.Info;
        };
        grid.MouseDoubleClick+=(_,_)=>{if(grid.SelectedItem is Line r)Edit(r);};
        Put(Body,Bar(T("Find   "),SearchBox(),Character(),Btn("Export CSV",()=>Export(grid))),grid,
            Bar(ActionFor(grid,"Notes & rating",Edit),ActionFor(grid,"Copy phrase",x=>Copy(x.Phrase)),count),info);
        update=()=>{
            var visits=Personal().ToList();
            var summary=visits.GroupBy(x=>x.Place.Key).ToDictionary(g=>g.Key,g=>(g.Count(),When(g.Last().At),When(g.First().At)));
            var rows=new List<Line>();
            foreach(var v in visits){
                var pl=v.Place;var n=data.GetNote(pl.Key);var a=summary[pl.Key];
                var phrase=string.Join(" ",pl.Words);
                if(!Match($"{DisplayName(v.Player)} {pl.Label} {phrase} {n.Text} {When(v.At)} {pl.Scene}"))continue;
                rows.Add(new(pl.Key,phrase,pl.Label,When(v.At),DisplayName(v.Player),a.Item1.ToString(),$"First {a.Item2}    •    Last {a.Item3}",(n.Pinned?"★  ":"")+(n.Rating>0?n.Rating+"/5":"—"),n.Text,pl.Scene));
            }
            Rows(grid,rows,count);
        };
    }
    static readonly string[] servers=["Delta","Theta","Lambda","Sigma","Omega"];
    void Keywords()
    {
        var count=T("",13,"Soft");
        var progress=T("",14,"Mint");
        var grid=keywordIndex?Table(("Word","Phrase",0),("Seen","Count",82),("Part","Info",80),("Servers visited","Server",196),("Last visit","Date",168)):
            Table(("Server","Server",110),("Phrase","Phrase",0),("Level","Info",73),("Element","Kind",96),("Visits","Count",76),("Bookmark","Mark",112),("Notes","Note",150));
        var choose=Btn((server??"All servers")+" ▾",()=>{});
        var menu=new ContextMenu();
        foreach(string? n in new string?[]{null}.Concat(servers)){
            var mi=new MenuItem{Header=new TextBlock{Text=n??"All servers",Foreground=Brushes.Black}};
            mi.Click+=(_,_)=>{server=n;ShowPage(page);};menu.Items.Add(mi);
        }
        choose.Click+=(_,_)=>{menu.PlacementTarget=choose;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;};
        var controls=Bar(Btn("Phrases",()=>{keywordIndex=false;mode="All";ShowPage(page);},!keywordIndex),
            Btn("Words seen",()=>{keywordIndex=true;mode="All";ShowPage(page);},keywordIndex),choose,
            Btn("Export CSV",()=>Export(grid)));
        var filters=Bar(T("Find   "),SearchBox());
        if(!keywordIndex){
            foreach(var m in new[]{"All","Visited","Bookmarked","Previewed"})
                filters.Children.Add(Btn(m,()=>{mode=m;ShowPage(page);},mode==m));
        }
        var actions=Bar(ActionFor(grid,"Copy",x=>Copy(x.Phrase)));
        if(!keywordIndex)actions.Children.Add(ActionFor(grid,"Bookmark & notes",x=>EditNote(x.Id,x.Phrase,true)));
        actions.Children.Add(count);
        Put(Body,controls,filters,grid,actions,progress,T(keywordIndex?"Words seen on visits across all characters. This does not verify unlocks.":"A dash means no gate preview. Use Bookmark & notes to save an area locally.",13,"Soft"));
        update=()=>{
            var visits=data.Visits.Where(v=>server==null||Route.Short(v.Place.Server)==server).ToArray();
            var groups=visits.GroupBy(v=>v.Place.Key).ToDictionary(g=>g.Key,g=>g.ToArray());
            var seen=visits.SelectMany(v=>v.Place.Words.Select((word,i)=>new{word,v,i,id=v.Place.Ids is {Length:3}?v.Place.Ids[i]:-1})).ToArray();
            var known=seen.Select(x=>x.id).Distinct().Count(id=>data.Catalog.TryGetValue(id,out var entry)&&(server==null||(entry.Mask&(1<<Array.IndexOf(servers,server)))!=0));
            int total=data.Catalog.Values.Count(x=>server==null||(x.Mask&(1<<Array.IndexOf(servers,server)))!=0);
            progress.Text=$"{known} of {total} catalog words seen    •    {groups.Count} areas visited    •    {server??"All servers"}";
            var list=new List<Line>();
            if(keywordIndex){
                foreach(var g in seen.GroupBy(x=>x.word).OrderBy(g=>g.Key)){
                    var areas=string.Join(", ",g.Select(x=>x.v.Place.Label).Distinct());
                    if(Match(g.Key+" "+areas))list.Add(new(g.Key,g.Key,areas,When(g.First().v.At),"",g.Count().ToString(),
                        string.Join(", ",g.Select(x=>"ABC"[x.i]).Distinct()),"",""));
                }
            }else{
                var ids=groups.Keys.Union(data.Routes.Where(k=>server==null||k.Value.Server==server).Select(k=>k.Key));
                foreach(var id in ids){
                    var r=data.Routes.GetValueOrDefault(id);var entries=groups.GetValueOrDefault(id);
                    var pl=entries?.First().Place;var note=data.GetNote(id);
                    var mark=r?.Saved==true?(note.Pinned?"Both":"Planner"):note.Pinned?"Local":"";
                    if(mode=="Bookmarked"&&mark==""||mode=="Visited"&&pl==null||mode=="Previewed"&&r==null)continue;
                    string phrase=string.Join(" ",r?.Words??pl!.Words);
                    string loc=pl?.Label??r!.Server;
                    if(!Match($"{phrase} {loc} {note.Text} {r?.Element} {r?.Level}"))continue;
                    list.Add(new(id,phrase,loc,"","",(entries?.Length??0).ToString(),r?.Level.ToString()??"—",mark,note.Text,r?.Element??"—"));
                }
                list=list.OrderByDescending(x=>x.Mark!="").ThenByDescending(x=>int.Parse(x.Count)).ThenBy(x=>x.Phrase).ToList();
            }
            Rows(grid,list,count);
        };
    }
    void Items(){
        var count=T("",13,"Soft");
        var grid=Table(("Item","Phrase",0),("Latest qty","Count",100),("First observed","Date",164),("Last update","Last",164),("Favorite","Mark",90),("Notes","Note",160));
        var bar=Bar(T("Find   "),SearchBox(),Btn("Export CSV",()=>Export(grid)));
        foreach(var opt in new[]{"All","Current","Favorites"})bar.Children.Add(Btn(opt,()=>{mode=opt;ShowPage(page);},mode==opt));
        Put(Body,bar,grid,Bar(ActionFor(grid,"Favorite & notes",x=>EditNote(x.Id,x.Phrase,false)),count),
            T(P.TrackItems?"Dates show companion observations. A dash means the item is no longer in the notification snapshot.":"Item tracking is paused. Previously observed names are retained.",13,"Soft"));
        update=()=>{
            var list=new List<Line>();
            foreach(var it in P.Items.Values.OrderBy(x=>x.Name)){
                string id="item|"+it.Name;var n=data.GetNote(id);var q=data.Quantities.GetValueOrDefault(it.Name);
                if(!Match(it.Name+" "+n.Text)||mode=="Current"&&q==0||mode=="Favorites"&&!n.Pinned)continue;
                list.Add(new(id,it.Name,"",When(it.First),"",q==0?"—":q.ToString(),"",n.Pinned?"★ Yes":"",n.Text,"",When(it.Last)));
            }
            Rows(grid,list,count);
        };
    }
    void Chronicles(){
        var p=new StackPanel();Put(Body,Bar(Character()),p);
        update=()=>{
            p.Children.Clear();
            var v=Personal().ToArray();
            var areas=v.Select(x=>x.Place.Key).Distinct().Count();
            var words=v.SelectMany(x=>x.Place.Ids??[]).Distinct().Count();
            var s=v.Where(x=>!x.Place.Inferred).Select(x=>Route.Short(x.Place.Server)).Intersect(servers).Count();
            var logs=P.History.Where(x=>character==null||x.Key==character).SelectMany(x=>x.Value.Select(k=>(Day:k.Key,Who:x.Key,Time:k.Value))).ToList();
            double seconds=logs.Sum(x=>x.Time.Seconds);
            var scenes=logs.SelectMany(x=>x.Time.Scenes).GroupBy(x=>x.Key).Select(g=>g.Key+"  "+LocalData.Duration(g.Sum(x=>x.Value)));
            Put(p,Numbers(("Visits",v.Length.ToString()),("Unique areas",areas.ToString()),("Words seen",words.ToString()),("Recorded time",LocalData.Duration(seconds))),
                T(seconds==0?"Time starts with the next live character update.":"Time by scene    /    "+string.Join("     •     ",scenes),14,"Soft"),SectionTitle("Milestones"));
            void Badge(string name,string unit,int done,int goal){
                var panel=new DockPanel();
                var total=T(done>=goal?"Achieved":$"{done:N0} / {goal:N0}   {unit}",14,done>=goal?"Mint":"Soft");
                DockPanel.SetDock(total,Dock.Right);panel.Children.Add(total);
                panel.Children.Add(T((done>=goal?"✓   ":"◇   ")+name,15,done>=goal?"Gold":"Ink",true));
                p.Children.Add(Card(panel));
            }
            Badge("First Steps","visits",v.Length,1);Badge("World Traveler","verified servers",s,5);
            Badge("Keyword Collector","words",words,100);Badge("Cartographer","areas",areas,100);
            Badge("Seasoned Adventurer","hours",(int)(seconds/3600),100);Badge("The World Is Mine","areas",areas,500);
            if(logs.Count>0){
                p.Children.Add(SectionTitle("Recent activity"));
                foreach(var l in logs.OrderByDescending(x=>x.Day).Take(14)){
                    var level=l.Time.LatestLevel!=null?$"Lv. {l.Time.FirstLevel} → {l.Time.LatestLevel}":"Level unavailable";
                    p.Children.Add(T($"{l.Day}    /    {DisplayName(l.Who)}    /    {level}    /    {LocalData.Duration(l.Time.Seconds)}",14,"Soft"));
                }
            }
        };
    }
    void Connection(){
        var live=T("",19,"Mint",true);var place=T("");var age=T("",14,"Soft");
        string Flag(string p)=>data.Enabled.Contains(p)?"Enabled in configuration":"Not listed as enabled";
        Put(Body,Card(live,place,age),SectionTitle("Local installation"),
            Card(T("Epitaph    /    "+data.Version,17,"Ink",true),T("Channel    "+data.Channel+"    •    "+Path.GetFileName(data.Gate),14,"Soft")),
            Card(T("Epitaph Log    /    "+data.PluginVersion,17,"Ink",true),T(Flag("EpitaphLog"),14,"Mint"),
              T("Journal files    /    "+data.Log,13,"Soft")),
            Card(T("Latency & packet loss",17,"Ink",true),T("ChaosGate Ping    /    "+Flag("Ping")),
              T("Open the Ping display in-game for current readings. No network probes are sent by this app.",14,"Soft")));
        update=()=>{
            live.Text=data.Live==null?"No fresh update":data.Live.State;
            place.Text=data.Live?.Place is Place p?p.Label+"   /   "+p.Area:"No current server reported";
            age.Text=data.Last==null?"Waiting for Live.json":$"Last snapshot   /   {When(data.Last.At)}    •    {Math.Max(0,(DateTimeOffset.Now-data.Last.At).TotalSeconds):N0} s ago";
        };
    }
    void Settings(){
        void Change(Action action){action();desk.Push(data,DateTimeOffset.Now,false);data.Dirty=true;data.Save();ApplyTheme();data.Refresh(true);ShowPage(page);Footer();}
        Border Setting(string text,string detail,bool state,Action action){
            var row=new DockPanel();
            var b=Btn(state?"On":"Off",()=>Change(action),state);b.MinWidth=70;b.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);
            var labels=new StackPanel();Put(labels,T(text,15,"Ink",true),T(detail,13,"Soft"));row.Children.Add(labels);
            return Card(row);
        }
        var ports=Bar(Btn("Off",()=>Change(()=>P.DeskPort=""),P.DeskPort==""));
        foreach(var port in System.IO.Ports.SerialPort.GetPortNames().Append(P.DeskPort).Where(x=>!string.IsNullOrEmpty(x)).Distinct().Order())
            ports.Children.Add(Btn(port,()=>Change(()=>P.DeskPort=port),P.DeskPort==port));
        var link=T(desk.Status,14,"Mint",true);
        update=()=>link.Text=desk.Status;
        Put(Body,SectionTitle("Desk display   /   USB"),Card(T("Select the ESP32 native USB port. Press F5 to scan again.",13,"Soft"),ports,link));
        var reminder=Bar();
        foreach(int minutes in new[]{0,30,45,60,90})reminder.Children.Add(Btn(minutes==0?"Off":minutes+" min",()=>Change(()=>{P.BreakMinutes=minutes;lastBreak=data.Session;}),P.BreakMinutes==minutes));
        Put(Body,Setting("Large interface","Enlarge text and controls by 14%.",P.Large,()=>P.Large=!P.Large),
            Setting("High contrast","Use darker panels and brighter text.",P.Contrast,()=>P.Contrast=!P.Contrast),
            Setting("Always on top","Keep this window visible over other windows.",P.OnTop,()=>P.OnTop=!P.OnTop),
            Setting("Hide character names","Mask the character column and names in the interface and exports. Notes stay visible.",P.HideNames,()=>P.HideNames=!P.HideNames),
            Setting("Observe item notifications","Remember item names locally across sessions.",P.TrackItems,()=>P.TrackItems=!P.TrackItems),
            SectionTitle("Break reminder"),reminder,Setting("Reminder sound","Also play a system sound when the reminder appears.",P.Sound,()=>P.Sound=!P.Sound),
            T("Ctrl + 1 through 7 switches tabs. F5 refreshes local data. Notes, settings and recorded time are saved under %LOCALAPPDATA%\\Twilight Key.",13,"Soft"));
    }
}
