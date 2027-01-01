using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace Twilight;
static class Verify
{
    static int checks;
    static void Check(bool ok,string condition){
        if(!ok)throw new Exception(condition);
        checks++;
    }
    internal static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var result=Path.Combine(outDir,"verification.txt");
        try{
            string scratch=Path.Combine(outDir,Guid.NewGuid().ToString("N"));
            var root=Path.Combine(scratch,"demo","Companion");
            var feed=Path.Combine(scratch,"demo","log");
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(feed);
            var now=DateTimeOffset.Now;
            var sample=new Player("Mira","Wavemaster",16,374,420,79,120,.62,["HP regen", "Haste"]);
            Place[] fields=[
                new("Field","Δ Delta","Sweet  /  Quicksilver  /  Aqua Field",[308,76,26]),
                new("Field","Δ Delta","Writhing  /  Bounded  /  Aqua Field",[260,49,26]),
                new("Field","Δ Delta","Unmatched  /  Prejudiced  /  Aqua Field",[265,225,26])
            ];
            File.WriteAllLines(Path.Combine(feed,"Visits-sample.jsonl"),fields.Select((f,i)=>JsonSerializer.Serialize(new Visit(now.AddMinutes(-48+i*20),sample.Name,f))));
            File.WriteAllText(Path.Combine(feed,"Live.json"),JsonSerializer.Serialize(new Sample(now,"Active",sample,fields[2])));
            var src=new LocalData(root,feed,Path.Combine(scratch,"demo","settings"));
            src.Pref.Notes[fields[1].Key]=new("Take the eastern path.",4,true);
            src.Pref.Notes[fields[2].Key]=new("Return here with the party.",5,true);
            var w=new MainWindow(src,false);
            void Render(int index,string tag,int width=1260,int height=808)
            {
                w.ShowPage(index);
                var content=(FrameworkElement)w.Content;
                content.Measure(new Size(width,height));
                content.Arrange(new Rect(0,0,width,height));content.UpdateLayout();
                var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);img.Render(content);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));
                using var stream=File.Create(Path.Combine(outDir,tag+".png"));png.Save(stream);
                Check(content.ActualWidth*(w.Surface.LayoutTransform.Value.M11)>=width-2,"Layout width");
            }
            for(int i=0;i<7;i++)Render(i,"tab"+i);
            w.ShowPage(2);
            var keywordButtons=w.Body.Children.OfType<WrapPanel>().SelectMany(x=>x.Children.OfType<Button>()).ToList();
            keywordButtons.Single(x=>x.Content.ToString()=="Bookmarked").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(w.Body.Children.OfType<DataGrid>().Single().Items.Count>=2,"Bookmarks filter");
            keywordButtons.Single(x=>x.Content.ToString()=="Words seen").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(2,"words");
            Check(w.Body.Children.OfType<DataGrid>().Single().Items.Count==src.Visits.SelectMany(x=>x.Place.Words).Distinct().Count(),"Visited words");
            Check(src.Routes.Count==0,"Standalone startup without a planner");
            Check(src.Visits.Count==3,"Synthetic visit history");
            Check(src.Catalog.Count==362,"Embedded keyword catalog");
            Check(src.Catalog.ContainsKey(322),"Epitaph word table");
            var log=Path.Combine(scratch,"feed");Directory.CreateDirectory(log);
            var shared=Path.Combine(scratch,"sandbox");
            var root2=Path.Combine(shared,"test-app");
            var ni=Path.Combine(shared,"Epitaph","Data","Notifications");
            Directory.CreateDirectory(ni);Directory.CreateDirectory(root2);
            var home=Path.Combine(scratch,"settings");
            var d=new LocalData(root2,log,home);
            var live=Path.Combine(log,"Live.json");
            var at=DateTimeOffset.Now;
            var loc=new Place("Field","Δ Delta","Unmatched  /  Prejudiced  /  Aqua Field",[265,225,26]);
            var p=new Player("Demo","Wavemaster",16,315,420,54,120,.372,["Poison","Speed up"]);
            var v=new Visit(at,p.Name,loc);
            string json=JsonSerializer.Serialize(v);
            File.WriteAllText(Path.Combine(log,"Visits-demo.jsonl"),json+"\n"+json+"\n{unfinished");
            var xml=Path.Combine(ni,"Public-demo.xml");
            File.WriteAllText(xml,"<notifications><item><name>Test item</name><quantity>2</quantity></item></notifications>");
            d.Refresh();d.Refresh(true);
            Check(d.Visits.Count==1&&d.Skipped==1,"Log deduplication / partial line");
            Check(d.Quantities["Test item"]==2&&d.Pref.Items.Count==1,"No double counting");
            File.WriteAllText(xml,"<notifications/>");d.Refresh();
            Check(!d.Quantities.Any()&&d.Pref.Items.Count==1,"Remember names only");
            void SampleAt(int second,Player? who){
                File.WriteAllText(live,JsonSerializer.Serialize(new Sample(at.AddSeconds(second),"Active",who,loc)));
                d.Tick(at.AddSeconds(second));
            }
            SampleAt(0,p);SampleAt(1,p);SampleAt(1,p);
            Check(d.Session==1,"Clock counts only fresh deltas");
            Check(d.Live?.Player?.Exp==.372,"Live EXP");
            string Packet()=>DeskLink.Frame(d,at.AddSeconds(1));
            using(var doc=JsonDocument.Parse(Packet())){
                var r=doc.RootElement;
                Check(r.GetProperty("hp").GetInt32()==315&&r.GetProperty("xp").GetDouble()==.372&&r.GetProperty("effects")[0].GetString()=="Poison","Desk meters and effects");
                Check(r.GetProperty("server").GetString()=="Delta"&&r.GetProperty("seconds").GetInt32()==1,"Desk location and time");
            }
            Check(DeskLink.ForWire(Packet(),500).Contains("\"ttl\":3500")&&!DeskLink.ForWire(Packet(),4000).Contains("Demo"),"Desk queue expiry");
            d.Pref.HideNames=true;
            Check(!Packet().Contains("Demo")&&Packet().Contains("Player"),"Desk privacy");
            d.Pref.HideNames=false;
            Check(!DeskLink.Frame(d,at.AddSeconds(6)).Contains("hp"),"Desk expires stale feed");
            var demo=new MainWindow(d,false);
            w=demo;
            SampleAt(2,p);
            Render(0,"active");
            d.Tick(at.AddSeconds(7));Check(d.Live==null&&d.Session==0,"Stale timeout");
            SampleAt(8,p with {Name="Second",Exp=null});
            Check(d.Session==0&&d.Live?.Player?.Exp==null,"New character and missing EXP");
            var swapped=DeskLink.Frame(d,at.AddSeconds(8));
            Check(swapped.Contains("Second")&&!swapped.Contains("Demo"),"Desk character switch");
            d.Pref.Notes[loc.Key]=new("example",4,true);d.Dirty=true;d.Save();
            var restored=new LocalData(root2,log,home);
            Check(restored.Pref.History.Count==2 && restored.GetNote(loc.Key).Pinned,"Persistence");
            restored.Pref.Large=true;restored.Pref.Contrast=true;restored.Pref.HideNames=true;
            w=new MainWindow(restored,false);
            Render(1,"compact",860,568);
            var sheet=w.Body.Children.OfType<DataGrid>().Single();
            var file=Path.Combine(scratch,"visits.csv");
            MainWindow.WriteCsv(sheet,file);
            var exported=File.ReadAllText(file);
            Check(exported.Contains("Unmatched Prejudiced Aqua Field")&&!exported.Contains("Demo"),"Export and name masking");
            w.ShowInTaskbar=false;w.Opacity=0;w.ShowActivated=false;w.Show();
            w.Dispatcher.BeginInvoke(new Action(()=>{
                var note=Application.Current.Windows.OfType<Window>().Single(x=>x.Owner==w);
                note.Opacity=0;
                var stack=(StackPanel)note.Content;
                stack.Children.OfType<TextBox>().Single().Text="Changed locally";
                stack.Children.OfType<WrapPanel>().Single().Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }),System.Windows.Threading.DispatcherPriority.Loaded);
            w.EditNote(loc.Key,"Preview",true);
            Check(restored.GetNote(loc.Key).Text=="Changed locally"&&restored.GetNote(loc.Key).Rating==4,"Edit and save a note");
            w.Close();
            File.WriteAllText(result,$"{checks} checks passed. Synthetic data: {src.Visits.Count} visits, {src.Routes.Count} previews, {src.Catalog.Count} words, {src.Pref.Items.Count} items. {src.Error}");
            return 0;
        }catch(Exception e){File.WriteAllText(result,e.ToString());return 2;}
    }
}
