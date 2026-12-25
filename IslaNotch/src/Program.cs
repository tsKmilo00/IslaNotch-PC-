using System;
using System.Threading;
using System.Windows;

namespace IslaFlotante
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, "IslaFlotante.SingleInstance", out first))
            {
                if (!first) return;
                var app = new Application();
                app.DispatcherUnhandledException += (s, e) => { Log.Write(e.Exception); e.Handled = true; };
                try
                {
                    // Primer inicio: se piden los permisos antes de mostrar la isla.
                    var settings = Settings.Load();
                    app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    if (!settings.Asked && !Permisos.Ask(settings, true)) return;
                    var island = new IslandWindow();
                    app.MainWindow = island;
                    app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                    app.Run(island);
                }
                catch (Exception ex)
                {
                    Log.Write(ex);
                    MessageBox.Show(ex.Message, "Isla Flotante no pudo abrir");
                }
            }
        }
    }
}
