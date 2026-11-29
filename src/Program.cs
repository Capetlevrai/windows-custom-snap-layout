namespace CustomFancyZone;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Coordonnées en pixels physiques sur tous les écrans, quelle que soit leur mise à l'échelle.
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var exeDir = AppContext.BaseDirectory;
        Log.FilePath = Path.Combine(exeDir, "CustomFancyZone.log");

        bool openSettings = args.Length > 0 && args[0].Equals("--settings", StringComparison.OrdinalIgnoreCase);
        if (args.Length > 0 && !openSettings) return Cli.Run(args, exeDir);

        using var mutex = new Mutex(true, @"Local\CustomFancyZone.Instance", out bool firstInstance);
        if (!firstInstance)
        {
            // Déjà lancé : sans argument, rien ne change ; avec --settings, l'instance en cours ouvre ses paramètres.
            if (openSettings && EventWaitHandle.TryOpenExisting(TrayApp.SettingsEventName, out var settings))
            {
                Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                settings.Set();
                settings.Dispose();
            }
            return 0;
        }

        Application.ThreadException += (_, e) => Log.Write("Erreur : " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Erreur fatale : " + e.ExceptionObject);

        Application.Run(new TrayApp(exeDir, openSettings));
        return 0;
    }
}
