using Snipglass.Services;
using Velopack;

namespace Snipglass;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ => AutostartService.RemoveAllEntries())
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
