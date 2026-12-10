using System.Text.Json;

namespace KhLauncher;

/// <summary>Installs the launcher on the PC (copy, shortcuts, uninstall entry) and removes it again.</summary>
static class AppInstall
{
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KhDarkRoadLauncher";
    public const string ExeName = "KH DarkRoad.exe";
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "KH DarkRoad");
    static string StartMenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "KH Union χ Dark Road.lnk");
    static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "KH Union χ Dark Road.lnk");
    /// <summary>KH_NO_SHORTCUTS=1 skips start menu, desktop and uninstall entry (for test installs).</summary>
    static bool Integrate => Environment.GetEnvironmentVariable("KH_NO_SHORTCUTS") != "1";

    /// <summary>Copies the running exe into <paramref name="folder"/> and returns the installed exe.</summary>
    public static string CopySelf(string folder)
    {
        Directory.CreateDirectory(folder);
        var dst = Path.Combine(folder, ExeName);
        if (!string.Equals(Path.GetFullPath(Environment.ProcessPath!), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
            File.Copy(Environment.ProcessPath!, dst, true);
        File.WriteAllText(Path.Combine(folder, "install.json"), JsonSerializer.Serialize(new { installed = DateTime.Now, version = Application.ProductVersion }));
        return dst;
    }

    public static void Integrate_(string exe, bool desktop)
    {
        if (!Integrate) return;
        Shortcut(StartMenuLink, exe);
        if (desktop) Shortcut(DesktopLink, exe);
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", "KH Union χ Dark Road – Launcher");
        k.SetValue("Publisher", "Fanprojekt");
        k.SetValue("DisplayIcon", exe);
        k.SetValue("InstallLocation", Path.GetDirectoryName(exe));
        k.SetValue("UninstallString", $"\"{exe}\" --uninstall");
        k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
    }

    static void Shortcut(string lnk, string exe)
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(t);
            dynamic s = sh.CreateShortcut(lnk);
            s.TargetPath = exe; s.WorkingDirectory = Path.GetDirectoryName(exe); s.IconLocation = (File.Exists(Theme.IconFile) ? Theme.IconFile : exe) + ",0";
            s.Save();
        }
        catch { /* a missing shortcut is not worth failing the setup */ }
    }

    /// <summary>Removes shortcuts, uninstall entry and the install folder (save games only if asked).</summary>
    public static void Uninstall()
    {
        var folder = AppContext.BaseDirectory.TrimEnd('\\');
        if (!File.Exists(Path.Combine(folder, "install.json")))
        {
            MessageBox.Show(L.T("Das ist keine installierte Kopie.", "This is not an installed copy."), "KH DarkRoad");
            return;
        }
        if (MessageBox.Show(L.T($"KH Union χ Dark Road (Launcher) deinstallieren?\n\n{folder}\n\nDeine eigenen Spieldateien bleiben unberührt.",
                                $"Uninstall KH Union χ Dark Road (launcher)?\n\n{folder}\n\nYour own game files are not touched."),
                "KH DarkRoad", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        bool keepSaves = MessageBox.Show(L.T("Spielstände behalten? (Ordner \"saves\" bleibt dann liegen)", "Keep save games? (the \"saves\" folder stays)"),
                "KH DarkRoad", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        try { File.Delete(StartMenuLink); } catch { }
        try { File.Delete(DesktopLink); } catch { }
        try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        foreach (var d in Directory.GetDirectories(folder))
        {
            if (keepSaves && Path.GetFileName(d).Equals("saves", StringComparison.OrdinalIgnoreCase)) continue;
            try { DeleteTree(d); } catch { }
        }
        foreach (var f in Directory.GetFiles(folder))
            if (!f.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) try { File.Delete(f); } catch { }
        // the running exe cannot delete itself: let cmd do it a moment later
        var cmd = $"/c ping 127.0.0.1 -n 3 >nul & del /f /q \"{Environment.ProcessPath}\"" + (keepSaves ? "" : $" & rmdir /q \"{folder}\"");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", cmd) { CreateNoWindow = true, UseShellExecute = false });
        MessageBox.Show(L.T("Deinstalliert.", "Uninstalled."), "KH DarkRoad");
    }

    /// <summary>Uninstaller helper: removes what the launcher generated in <paramref name="folder"/>. Never touches the player's game files.</summary>
    public static void RemoveData(string folder, bool keepSaves)
    {
        folder = Path.GetFullPath(folder).TrimEnd('\\');
        foreach (var d in new[] { "data", "build", "game", "winapk", "winapk.part", "logs", "art", "saves" })
        {
            if (d == "saves" && keepSaves) continue;
            var p = Path.Combine(folder, d);
            if (Directory.Exists(p)) try { DeleteTree(p); } catch { }
        }
        foreach (var n in new[] { "install.json", "Win.apk-windows-x64.zip", "Win.apk-windows-x64.zip.download" })
            try { File.Delete(Path.Combine(folder, n)); } catch { }
        if (!keepSaves) try { File.Delete(Path.Combine(folder, "launcher.json")); } catch { }
    }

    // junctions (save folder link inside data) must be removed as links, never followed
    static void DeleteTree(string dir)
    {
        if (Paths.IsJunction(dir)) { Directory.Delete(dir); return; }
        foreach (var d in Directory.GetDirectories(dir)) DeleteTree(d);
        foreach (var f in Directory.GetFiles(dir)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
        Directory.Delete(dir);
    }
}

/// <summary>Small progress window used while the installer builds the game.</summary>
class ProgressForm : Form
{
    readonly Label step = new() { AutoSize = false, Dock = DockStyle.Top, Height = 40, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
    public ProgressForm()
    {
        Text = L.T("KH Union χ Dark Road – Spiel wird eingerichtet", "KH Union χ Dark Road – setting up the game");
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        ClientSize = new Size(520, 300); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ControlBox = false;
        StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9.5f);
        var bar = new ProgressBar { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Top, Height = 14, MarqueeAnimationSpeed = 25 };
        var hint = new Label { Text = L.T("Dauert einige Minuten. Bitte nicht schließen.", "Takes a few minutes. Please do not close."), AutoSize = false, Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter, ForeColor = SystemColors.GrayText };
        var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 10, 24, 10) };
        pad.Controls.Add(hint); pad.Controls.Add(bar); pad.Controls.Add(step);
        Controls.Add(pad);
        Controls.Add(new HeaderPanel { Dock = DockStyle.Top, Height = 170 });
        step.Text = L.T("Starte …", "Starting …");
        Theme.Apply(this);
    }
    public void Step(string s) { if (IsHandleCreated) BeginInvoke(() => step.Text = s); }
}

/// <summary>Installer window (first start of the setup exe) and "change game files" window (from the launcher).
/// Asks for the install folder (install mode only) and the player's game files, then builds everything.</summary>
class SetupForm : Form
{
    readonly bool install;
    readonly TextBox targetDir = new() { Width = 520 }, wwDir = new() { Width = 520 }, jpDir = new() { Width = 520 };
    readonly Label wwState = new() { AutoSize = true, MaximumSize = new Size(640, 0) }, jpState = new() { AutoSize = true, MaximumSize = new Size(640, 0) };
    readonly CheckBox desktop = new() { Text = L.T("Verknüpfung auf dem Desktop", "Desktop shortcut"), AutoSize = true, Checked = true };
    readonly Label stepLabel = new() { AutoSize = true, MaximumSize = new Size(640, 0), Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
    readonly TextBox log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 640, Height = 150, Font = new Font("Consolas", 8.5f) };
    readonly Button go;
    readonly CancellationTokenSource cts = new();
    bool running;
    Installer.GameFiles ww, jp;
    public string InstalledExe { get; private set; }

    public SetupForm(bool install, string gameDir = "", string jpDirValue = "")
    {
        this.install = install;
        Text = install ? L.T("KH Union χ Dark Road – Installation", "KH Union χ Dark Road – Installation") : L.T("Spieldaten ändern", "Change game files");
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Font = new Font("Segoe UI", 9.5f);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        go = new GameButton { Text = install ? L.T("Installieren", "Install") : L.T("Neu einrichten", "Rebuild"), Width = 170, Height = 36, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };

        var f = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Padding = new Padding(18) };
        Label H(string t) => new() { Text = t, AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };
        Label T(string t) => new() { Text = t, AutoSize = true, MaximumSize = new Size(640, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(0, 0, 0, 4) };
        Control Row(TextBox tb, string title)
        {
            var r = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var b = new Button { Text = L.T("Durchsuchen …", "Browse …"), AutoSize = true };
            b.Click += (_, _) =>
            {
                using var d = new FolderBrowserDialog { UseDescriptionForTitle = true, Description = title, SelectedPath = tb.Text };
                if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.SelectedPath;
            };
            tb.TextChanged += (_, _) => Check();
            r.Controls.Add(tb); r.Controls.Add(b);
            return r;
        }

        f.Controls.Add(new Label { Text = "Kingdom Hearts Union χ Dark Road", AutoSize = true, Font = new Font("Segoe UI", 14f, FontStyle.Bold) });
        f.Controls.Add(T(L.T("Der Launcher baut das Spiel aus deinen eigenen Spieldateien zusammen. Deine Dateien werden nur gelesen, nie verändert.",
                             "The launcher builds the game from your own game files. Your files are only read, never changed.")));
        int n = 1;
        if (install)
        {
            f.Controls.Add(H($"{n++}. " + L.T("Installationsordner", "Install folder")));
            f.Controls.Add(T(L.T("Liegt er auf demselben Laufwerk wie deine Spieldaten, werden die großen Dateien nur verknüpft statt kopiert (spart ca. 2 GB).",
                                 "If it is on the same drive as your game files, the big files are linked instead of copied (saves about 2 GB).")));
            targetDir.Text = AppInstall.DefaultFolder;
            f.Controls.Add(Row(targetDir, L.T("Installationsordner wählen", "Choose install folder")));
            f.Controls.Add(desktop);
        }
        f.Controls.Add(H($"{n++}. " + L.T("Spieldaten – Version 5.0.1 (WW)", "Game files – version 5.0.1 (WW)")));
        f.Controls.Add(T(L.T($"Ordner mit der APK und main.76.{Paths.Package}.obb und patch.87.{Paths.Package}.obb (Unterordner werden mitdurchsucht).",
                             $"Folder with the APK and main.76.{Paths.Package}.obb and patch.87.{Paths.Package}.obb (subfolders are searched too).")));
        wwDir.Text = gameDir ?? "";
        f.Controls.Add(Row(wwDir, L.T("Ordner mit APK und OBB-Dateien wählen", "Choose the folder with the APK and OBB files")));
        f.Controls.Add(wwState);
        f.Controls.Add(H($"{n++}. " + L.T("Japanische Version (optional)", "Japanese version (optional)")));
        f.Controls.Add(T(L.T($"Für japanische Sprachausgabe und japanischen Text: Ordner mit APK und OBB-Dateien von {Installer.JpPackage}. Ohne sie gibt es Englisch und Deutsch mit der Original-Tonspur.",
                             $"For Japanese voice-over and Japanese text: folder with the APK and OBB files of {Installer.JpPackage}. Without it you get English and German with the original audio.")));
        jpDir.Text = jpDirValue ?? "";
        f.Controls.Add(Row(jpDir, L.T("Ordner der japanischen Version wählen", "Choose the Japanese version's folder")));
        f.Controls.Add(jpState);
        f.Controls.Add(H($"{n}. " + (install ? L.T("Installieren", "Install") : L.T("Neu einrichten", "Rebuild"))));
        f.Controls.Add(T(L.T("Lädt win.apk 1.1.0 (Open Source, AGPL, ca. 215 MB) von GitHub, falls es fehlt, und baut die Sprachversionen.\nDauert einige Minuten und braucht etwa 4–6 GB freien Platz. Spielstände bleiben erhalten.",
                             "Downloads win.apk 1.1.0 (open source, AGPL, about 215 MB) from GitHub if missing, then builds the language versions.\nTakes a few minutes and needs about 4–6 GB of free space. Save games are kept.")));
        f.Controls.Add(go);
        f.Controls.Add(stepLabel);
        f.Controls.Add(log);
        Controls.Add(f);

        Controls.Add(new HeaderPanel { Dock = DockStyle.Top, Height = 140 });
        Theme.Apply(this);
        go.Click += async (_, _) => await Run();
        FormClosing += (_, e) =>
        {
            if (!running) return;
            if (MessageBox.Show(this, L.T("Abbrechen?", "Cancel?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) cts.Cancel();
            e.Cancel = true;
        };
        Check();
    }

    void Check()
    {
        ww = Installer.Find(wwDir.Text, Paths.Package, out var p1);
        wwState.Text = wwDir.Text.Length == 0 ? "" : ww != null ? "✔ " + Path.GetFileName(ww.Apk) + " · " + Path.GetFileName(ww.MainObb) + " · " + Path.GetFileName(ww.PatchObb) : "✘ " + p1;
        wwState.ForeColor = ww != null ? Color.SeaGreen : Color.Firebrick;
        string p2 = null;
        jp = jpDir.Text.Length == 0 ? null : Installer.Find(jpDir.Text, Installer.JpPackage, out p2);
        jpState.Text = jpDir.Text.Length == 0 ? "" : jp != null ? "✔ " + Path.GetFileName(jp.Apk) + " · " + Path.GetFileName(jp.MainObb) + " · " + Path.GetFileName(jp.PatchObb) : "✘ " + p2;
        jpState.ForeColor = jp != null ? Color.SeaGreen : Color.Firebrick;
        go.Enabled = !running && ww != null && (jpDir.Text.Length == 0 || jp != null) && (!install || targetDir.Text.Trim().Length > 2);
    }

    async Task Run()
    {
        if (!install && Paths.RunningGames().Length > 0)
        {
            MessageBox.Show(this, L.T("Das Spiel läuft noch. Bitte zuerst beenden.", "The game is still running. Please close it first."), Text);
            return;
        }
        running = true; go.Enabled = false; wwDir.Enabled = jpDir.Enabled = targetDir.Enabled = false;
        stepLabel.ForeColor = SystemColors.ControlText;
        log.Clear();
        try
        {
            string exe = null;
            if (install)
            {
                var folder = Path.GetFullPath(targetDir.Text.Trim());
                exe = AppInstall.CopySelf(folder);
                Paths.Root = folder;
            }
            var logFile = Path.Combine(Paths.Root, "logs", "setup.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logFile));
            using (var lw = new StreamWriter(logFile, false) { AutoFlush = true })
            {
                void Log(string s) { lock (lw) lw.WriteLine(s); BeginInvoke(() => log.AppendText(s + Environment.NewLine)); }
                void Step(string s) => BeginInvoke(() => stepLabel.Text = s);
                var (w, j) = (ww, jp);
                await Task.Run(() => Installer.Run(w, j, Step, Log, cts.Token));
            }
            var s = Settings.Load();
            s.GameDir = wwDir.Text.Trim(); s.JpDir = jpDir.Text.Trim();
            if (!Paths.HasLanguage(s.Language)) s.Language = "de";
            s.Save();
            if (install) { AppInstall.Integrate_(exe, desktop.Checked); InstalledExe = exe; }
            running = false;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            running = false;
            log.AppendText("ERROR: " + ex + Environment.NewLine);
            stepLabel.Text = ex is OperationCanceledException ? L.T("Abgebrochen.", "Cancelled.") : L.T("Fehler: ", "Error: ") + ex.Message;
            stepLabel.ForeColor = Color.Firebrick;
            wwDir.Enabled = jpDir.Enabled = targetDir.Enabled = true; Check();
        }
    }
}
