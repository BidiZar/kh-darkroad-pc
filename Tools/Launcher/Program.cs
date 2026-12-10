namespace KhLauncher;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var single = new Mutex(true, "KhDarkRoadLauncher", out bool first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        bool autoPlay = args.Contains("--play");
        while (true)
        {
            L.En = Settings.Load().UiLanguage == "en";
            var form = new LauncherForm(autoPlay);
            Application.Run(form);
            if (!form.RestartRequested) break; // launcher language changed: rebuild the window
            autoPlay = false;
        }
    }
}
