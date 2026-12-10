namespace KhLauncher;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // helper mode: the launcher runs its bundled BgadTool in a child process of itself
        if (args.Length > 0 && args[0] == "--bgad") return BgadRunner.RunInProcess(args[1..]);

        // --ui de|en: language chosen in the installer (launcher UI and, on a fresh install, game text)
        int ui = Array.IndexOf(args, "--ui");
        if (ui >= 0 && ui + 1 < args.Length) { uiArg = args[ui + 1] == "de" ? "de" : "en"; args = args.Where((_, i) => i != ui && i != ui + 1).ToArray(); }
        L.En = uiArg != null ? uiArg == "en" : Settings.Load().UiLanguage == "en";
        ApplicationConfiguration.Initialize();
        if (args.Contains("--uninstall")) { AppInstall.Uninstall(); return 0; }
        // silent install: --install <folder> <game files> [<japanese version>]
        if (args.Length >= 3 && args[0] == "--install") return SilentInstall(args[1], args[2], args.Length > 3 ? args[3] : "");
        // called by the installer: --build <game files> [<japanese version>] builds next to this exe, with a progress window
        if (args.Length >= 2 && args[0] == "--build") return BuildWithProgress(args[1], args.Length > 2 ? args[2] : "");
        // called by the uninstaller: removes everything the launcher generated (saves only without --keep-saves)
        if (args[0..].Contains("--remove-data")) { AppInstall.RemoveData(AppContext.BaseDirectory, args.Contains("--keep-saves")); return 0; }

        using var single = new Mutex(true, "KhDarkRoadLauncher", out bool first);
        if (!first) return 0;

        if (!Paths.IsInstalled)
        {
            // not set up yet: the setup exe installs itself; an installed copy (or the dev build) just rebuilds in place
            bool install = !Paths.IsInstalledCopy && !File.Exists(Path.Combine(Paths.Root, "launcher.json"));
            var s0 = Settings.Load();
            using var setup = new SetupForm(install, s0.GameDir, s0.JpDir);
            if (setup.ShowDialog() != DialogResult.OK) return 1;
            if (setup.InstalledExe != null)
            {
                // continue in the installed copy, so settings and saves live there
                single.ReleaseMutex();
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setup.InstalledExe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(setup.InstalledExe) });
                return 0;
            }
        }

        Installer.EnsureIcon();
        bool autoPlay = args.Contains("--play");
        while (true)
        {
            L.En = Settings.Load().UiLanguage == "en";
            var form = new LauncherForm(autoPlay);
            Application.Run(form);
            if (!form.RestartRequested) break; // launcher language changed: rebuild the window
            autoPlay = false;
        }
        return 0;
    }

    static string uiArg;

    static int BuildWithProgress(string gameDir, string jpDir)
    {
        bool fresh = !File.Exists(Path.Combine(AppContext.BaseDirectory, "launcher.json"));
        var ww = Installer.Find(gameDir, Paths.Package, out var p1);
        Installer.GameFiles jp = null; string p2 = null;
        if (ww == null || (jpDir.Length > 0 && (jp = Installer.Find(jpDir, Installer.JpPackage, out p2)) == null))
        {
            MessageBox.Show(L.T("Spieldaten nicht vollständig:\n", "Game files incomplete:\n") + (p1 ?? p2), "KH DarkRoad", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }
        var folder = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\');
        Paths.Root = folder;
        File.WriteAllText(Path.Combine(folder, "install.json"), "{}");
        using var w = new ProgressForm();
        int code = 1;
        w.Shown += async (_, _) =>
        {
            var logFile = Path.Combine(folder, "logs", "setup.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logFile));
            try
            {
                using (var lw = new StreamWriter(logFile, false) { AutoFlush = true })
                    await Task.Run(() => Installer.Run(ww, jp, s => w.Step(s), s => { lock (lw) lw.WriteLine(s); }, CancellationToken.None));
                var s = Settings.Load();
                s.GameDir = gameDir; s.JpDir = jpDir;
                if (fresh && uiArg != null) { s.UiLanguage = uiArg; s.Language = uiArg; }
                if (!Paths.HasLanguage(s.Language)) s.Language = "en";
                s.Save();
                code = 0;
            }
            catch (Exception ex)
            {
                File.AppendAllText(logFile, "ERROR: " + ex + Environment.NewLine);
                MessageBox.Show(w, L.T("Einrichtung fehlgeschlagen:\n", "Setup failed:\n") + ex.Message + "\n\n" + logFile, "KH DarkRoad", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            w.Close();
        };
        Application.Run(w);
        return code;
    }

    static int SilentInstall(string folder, string gameDir, string jpDir)
    {
        var ww = Installer.Find(gameDir, Paths.Package, out var p1);
        if (ww == null) { Console.Error.WriteLine(p1); return 2; }
        Installer.GameFiles jp = null;
        if (jpDir.Length > 0 && (jp = Installer.Find(jpDir, Installer.JpPackage, out var p2)) == null) { Console.Error.WriteLine(p2); return 2; }
        folder = Path.GetFullPath(folder);
        var exe = AppInstall.CopySelf(folder);
        Paths.Root = folder;
        var logFile = Path.Combine(folder, "logs", "setup.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logFile));
        using var lw = new StreamWriter(logFile, false) { AutoFlush = true };
        try { Installer.Run(ww, jp, s => lw.WriteLine("## " + s), s => lw.WriteLine(s), CancellationToken.None); }
        catch (Exception ex) { lw.WriteLine("ERROR: " + ex); return 1; }
        var s = Settings.Load();
        s.GameDir = gameDir; s.JpDir = jpDir;
        if (!Paths.HasLanguage(s.Language)) s.Language = "de";
        s.Save();
        AppInstall.Integrate_(exe, false);
        return 0;
    }
}
