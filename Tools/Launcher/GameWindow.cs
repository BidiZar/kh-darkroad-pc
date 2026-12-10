using System.Diagnostics;
using System.Runtime.InteropServices;

namespace KhLauncher;

/// <summary>The game window: hosts the win.apk runtime's surface as a child window.
/// Window mode = movable frame of fixed size; fullscreen = borderless over the whole screen.
/// The game cannot handle its surface changing size while running (it stays black), so the game area is sized once and never resized.</summary>
class GameWindow : Form
{
    readonly Settings settings;
    readonly Panel host = new() { BackColor = Color.Black };
    Process proc;
    IntPtr child;
    Trainer trainer;
    ModsForm mods;
    int speedTicks;
    bool versionHidden;
    // save mods from the launcher: applied for a few seconds once Dark Road is loaded, done once the game has saved
    int saveModTicks = -1;
    DateTime saveModAppliedAt;
    bool SaveModsPending => settings.UnlockAllPending || settings.PendingValues.Count > 0;
    readonly System.Windows.Forms.Timer timer = new() { Interval = 150 };
    bool fullscreen, hotkeys, laidOut;
    Rectangle windowBounds;
    public string ExitInfo { get; private set; }

    const int HK_F11 = 1, HK_ALTENTER = 2, HK_MODS = 3, SC_MODS = 0x1F00;

    const string BaseTitle = "Kingdom Hearts Union χ Dark Road";

    public GameWindow(Settings s)
    {
        settings = s;
        Text = BaseTitle;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.Black;
        KeyPreview = true;
        Controls.Add(host);
        StartPosition = FormStartPosition.Manual;
        var saved = s.WindowX == int.MinValue ? (Point?)null : new Point(s.WindowX, s.WindowY);
        var wa = (saved.HasValue ? Screen.FromPoint(saved.Value) : Screen.PrimaryScreen).WorkingArea;
        // the window (frame included) must fit on the screen, else the title bar ends up off-screen and it cannot be moved
        var client = new Size(s.WindowWidth, s.WindowHeight);
        var frame = SizeFromClientSize(Size.Empty);
        if (client.Width + frame.Width > wa.Width || client.Height + frame.Height > wa.Height)
        {
            int w = wa.Width - frame.Width, h = w * 9 / 16;
            if (h > wa.Height - frame.Height) { h = wa.Height - frame.Height; w = h * 16 / 9; }
            client = new Size(w, h);
        }
        var size = SizeFromClientSize(client);
        var loc = saved ?? new Point(wa.Left + (wa.Width - size.Width) / 2, wa.Top + (wa.Height - size.Height) / 2);
        loc.X = Math.Clamp(loc.X, wa.Left, wa.Right - size.Width);
        loc.Y = Math.Clamp(loc.Y, wa.Top, wa.Bottom - size.Height);
        windowBounds = new Rectangle(loc, size);
        Bounds = windowBounds;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        timer.Tick += (_, _) => Tick();
        if (s.Fullscreen) SetFullscreen(true);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Directory.CreateDirectory(Paths.Logs);
        var psi = new ProcessStartInfo(Paths.Runtime)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(Paths.Runtime),
        };
        psi.ArgumentList.Add("--data"); psi.ArgumentList.Add(Paths.Data);
        psi.ArgumentList.Add("--apk"); psi.ArgumentList.Add(Paths.ActiveApk);
        psi.Environment["WINAPK_EMBED_PARENT"] = host.Handle.ToInt64().ToString();
        psi.Environment["WINAPK_PHONE_SIZE"] = settings.PhoneSize;
        psi.Environment["WINAPK_DENSITY"] = "160";
        proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var log = new StreamWriter(Path.Combine(Paths.Logs, "runtime.log"), false) { AutoFlush = true };
        proc.ErrorDataReceived += (_, a) => { if (a.Data != null) { lock (log) log.WriteLine(a.Data); trainer?.OnLogLine(a.Data); } };
        proc.OutputDataReceived += (_, a) => { if (a.Data != null) { lock (log) log.WriteLine(a.Data); trainer?.OnLogLine(a.Data); } };
        proc.Exited += (_, _) =>
        {
            lock (log) log.Dispose();
            BeginInvoke(() => { ExitInfo = proc.ExitCode == 0 ? null : L.T($"Das Spiel wurde mit Code {proc.ExitCode} beendet (Details in logs\\runtime.log).", $"The game exited with code {proc.ExitCode} (details in logs\\runtime.log)."); Close(); });
        };
        proc.Start();
        try { trainer = new Trainer(proc); } catch { trainer = null; }
        var sys = GetSystemMenu(Handle, false);
        AppendMenu(sys, 0x800, IntPtr.Zero, null);
        AppendMenu(sys, 0, (IntPtr)SC_MODS, L.T("Spielgeschwindigkeit …\tF9", "Game speed …\tF9"));
        proc.BeginErrorReadLine(); proc.BeginOutputReadLine();
        timer.Start();
        LayoutHost();
    }

    void Tick()
    {
        if (trainer is { Ready: true })
        {
            if (!versionHidden) versionHidden = trainer.HideVersion();
            if (SaveModsPending) ApplySaveMods();
            // keep the chosen speed; the game may build new schedulers on scene changes
            if (settings.GameSpeed != 1f || speedTicks < 40) { if (++speedTicks % 4 == 0) trainer.SetSpeed(settings.GameSpeed); }
        }
        if (child == IntPtr.Zero)
        {
            child = GetWindow(host.Handle, GW_CHILD);
            if (child != IntPtr.Zero) LayoutHost();
        }
    }

    void ApplySaveMods()
    {
        if (saveModTicks < 0)
        {
            if (trainer.Get(Trainer.NextOpenId) == null) return; // Dark Road save not loaded yet
            saveModTicks = 0;
        }
        if (saveModTicks < 40) // ~6 s: in case the game reloads the save right after loading
        {
            if (settings.UnlockAllPending) trainer.Set(Trainer.NextOpenId, Trainer.UnlockAllStage);
            foreach (var (name, v) in settings.PendingValues)
            {
                var f = Array.Find(Trainer.Fields, x => x.Name == name);
                if (f != null) trainer.Set(f, v);
            }
            if (++saveModTicks == 40)
            {
                saveModAppliedAt = DateTime.Now;
                Text = BaseTitle + L.T("  –  Spielstand-Mods angewendet (dauerhaft nach dem nächsten Speichern des Spiels)", "  –  save mods applied (permanent after the game next saves)");
            }
            return;
        }
        // finished once the game has written its save files after we changed the values
        if (++saveModTicks % 20 != 0) return;
        var dir = Path.Combine(Saves.Dir(settings.ActiveSave), "files");
        bool saved = Directory.Exists(dir) && Directory.EnumerateFiles(dir).Any(x => File.GetLastWriteTime(x) > saveModAppliedAt);
        if (!saved) return;
        settings.UnlockAllPending = false;
        settings.PendingValues.Clear();
        settings.Save();
        Text = BaseTitle + L.T("  –  Spielstand-Mods gespeichert", "  –  save mods saved");
    }

    protected override void WndProc(ref Message m)
    {
        if ((m.Msg == WM_SYSCOMMAND && ((int)m.WParam & 0xFFF0) == SC_MODS) || (m.Msg == WM_HOTKEY && (int)m.WParam == HK_MODS)) { ToggleMods(); return; }
        base.WndProc(ref m);
    }

    // F9 (game speed) only while this window is in front (registered on activate, released on deactivate)
    protected override void OnActivated(EventArgs e) { base.OnActivated(e); RegisterHotKey(Handle, HK_MODS, 0, (uint)Keys.F9); }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); UnregisterHotKey(Handle, HK_MODS); }

    void ToggleMods()
    {
        if (trainer == null) { MessageBox.Show(this, L.T("Nicht verfügbar (kein Zugriff auf den Spielprozess).", "Not available (no access to the game process)."), Text); return; }
        mods ??= new ModsForm(trainer, settings) { Owner = this };
        if (mods.Visible) { mods.Hide(); return; }
        var b = Bounds;
        mods.Location = new Point(Math.Max(0, b.Right - mods.Width - 16), b.Top + 40);
        if (fullscreen) mods.TopMost = true;
        mods.Show();
    }

    void SetFullscreen(bool on)
    {
        if (on == fullscreen) return;
        if (on)
        {
            windowBounds = Bounds;
            var sc = Screen.FromRectangle(Bounds);
            FormBorderStyle = FormBorderStyle.None;
            Bounds = sc.Bounds;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Bounds = windowBounds;
        }
        fullscreen = on;
        LayoutHost();
    }


    /// <summary>Keeps the game area at 16:9 in the middle of the window (black bars elsewhere).</summary>
    void LayoutHost()
    {
        if (WindowState == FormWindowState.Minimized || (child != IntPtr.Zero && laidOut)) return;
        var c = ClientSize;
        if (c.Width <= 0 || c.Height <= 0) return;
        int w = c.Width, h = w * 9 / 16;
        if (h > c.Height) { h = c.Height; w = h * 16 / 9; }
        host.Bounds = new Rectangle((c.Width - w) / 2, (c.Height - h) / 2, w, h);
        if (child != IntPtr.Zero) { SetWindowPos(child, IntPtr.Zero, 0, 0, w, h, SWP_NOZORDER | SWP_NOACTIVATE); laidOut = true; }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (proc != null && !proc.HasExited && e.CloseReason == CloseReason.UserClosing)
        {
            var r = MessageBox.Show(this, L.T("Spiel beenden?\n\nNicht gespeicherter Fortschritt seit dem letzten Speicherpunkt geht verloren.", "Quit the game?\n\nProgress since the last save point will be lost."),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (r != DialogResult.Yes) { e.Cancel = true; return; }
        }
        timer.Stop();
        UnregisterHotKey(Handle, HK_MODS);
        mods?.Dispose();
        trainer?.Dispose();
        if (hotkeys) { UnregisterHotKey(Handle, HK_F11); UnregisterHotKey(Handle, HK_ALTENTER); }
        if (!fullscreen && WindowState == FormWindowState.Normal)
        {
            settings.WindowWidth = ClientSize.Width; settings.WindowHeight = ClientSize.Height;
            settings.WindowX = Left; settings.WindowY = Top;
        }
        settings.Fullscreen = fullscreen;
        try { if (proc != null && !proc.HasExited) { proc.Kill(true); proc.WaitForExit(5000); } } catch { }
        base.OnFormClosing(e);
    }

    const int WM_HOTKEY = 0x0312, WM_SYSCOMMAND = 0x0112, GW_CHILD = 5;
    const uint MOD_ALT = 1, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr h, bool revert);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
