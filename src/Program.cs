using System;
using System.Threading;
using System.Windows;

namespace KittenTyping;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args is ["--poses", var png]) { Poses.Sheet(png); return; }
        if (args is ["--icon", var ico]) { Poses.Icon(ico); return; }

        using var one = new Mutex(true, "KittenTyping.OneCat", out bool first);
        if (!first) return;

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var config = Config.Load();
        var pet = new PetWindow(config);
        using var tray = new Tray(config, pet, app.Shutdown);
        pet.Show();
        app.Run();
    }
}
