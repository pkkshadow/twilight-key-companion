using System.IO;
using System.Windows;
namespace Twilight;
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        var app=new Application();
        var root=AppContext.BaseDirectory;
        if(args.Length==2 && args[0]=="--verify")return Verify.Run(args[1]);
        using var instance=new System.Threading.Mutex(true,@"Local\TwilightKeyCompanion_v1",out var first);
        if(!first){MessageBox.Show("The companion is already running. Check the taskbar.","Twilight Key");return 0;}
        var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        try{
            var data=new LocalData(root,Path.Combine(local,"Epitaph Log"),Path.Combine(local,"Twilight Key"));
            return app.Run(new MainWindow(data));
        }catch(Exception e){MessageBox.Show(e.Message,"Twilight Key Companion");return 1;}
    }
}
