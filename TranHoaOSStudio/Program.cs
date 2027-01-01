using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;

namespace TranHoaOSStudio
{
    internal static class Program
    {
        private const string ShowEventName = @"Global\TranHoaOS_Studio_ShowWindow";

        [STAThread]
        public static void Main(string[] args)
        {
            bool startInTray = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (a.Equals("--tray", StringComparison.OrdinalIgnoreCase))
                        startInTray = true;
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Global\TranHoaOS_Studio_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // Existing --tray or running instance exists: signal it to pop open immediately!
                    if (!startInTray)
                    {
                        try
                        {
                            using (var ev = EventWaitHandle.OpenExisting(ShowEventName))
                                ev.Set();
                        }
                        catch { }
                    }
                    return;
                }

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    app.DispatcherUnhandledException += (s, e) =>
                    {
                        try
                        {
                            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TranHoaOSStudio");
                            Directory.CreateDirectory(dir);
                            File.AppendAllText(Path.Combine(dir, "crash.log"),
                                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + e.Exception + Environment.NewLine + Environment.NewLine,
                                new UTF8Encoding(false));
                        }
                        catch { }
                        e.Handled = true;
                    };

                    var win = new MainWindow(startInTray);
                    app.MainWindow = win;

                    // Background listener: wakes up the running instance whenever user clicks Desktop/Start shortcut
                    var listener = new Thread(() =>
                    {
                        try
                        {
                            while (true)
                            {
                                showEvent.WaitOne();
                                if (app.Dispatcher.HasShutdownStarted) break;
                                app.Dispatcher.BeginInvoke(new Action(() => win.BringToFrontFromExternal()));
                            }
                        }
                        catch { }
                    }) { IsBackground = true };
                    listener.Start();

                    if (!startInTray)
                    {
                        win.Show();
                    }
                    app.Run();
                }
            }
        }
    }
}
