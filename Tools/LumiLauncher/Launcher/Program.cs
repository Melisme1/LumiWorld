using System.Windows;
using Velopack;
namespace LumiWorld.Launcher;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        var app = new Application();
        app.Run(new MainWindow());
    }
}
