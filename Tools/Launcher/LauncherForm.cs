namespace KhLauncher;

class LauncherForm : Form
{
    readonly Settings s = Settings.Load();
    public bool RestartRequested { get; private set; }
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 0, 0) };
    readonly TableLayoutPanel summary = new() { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(18, 14, 10, 10), AutoSize = false };
    readonly RadioButton modeWindow = new() { Text = L.T("Fenster (frei verschiebbar)", "Window (movable)"), AutoSize = true };
    readonly RadioButton modeFull = new() { Text = L.T("Vollbild", "Fullscreen"), AutoSize = true };
    readonly ComboBox winSize = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380 };
    readonly RadioButton[] langs = { new() { Text = "Deutsch", AutoSize = true }, new() { Text = "English", AutoSize = true }, new() { Text = L.T("日本語 (Japanisch)", "日本語 (Japanese)"), AutoSize = true } };
    readonly RadioButton uiDe = new() { Text = "Deutsch", AutoSize = true }, uiEn = new() { Text = "English", AutoSize = true };
    readonly ComboBox startSpeed = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    readonly ComboBox expMul = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    readonly CheckBox oneHit = new() { Text = L.T("1-Hit-Kill – jeder Gegner (auch Bosse) hat nur 1 HP", "One-hit kill – every enemy (bosses too) has 1 HP"), AutoSize = true, Margin = new Padding(2, 8, 0, 2) };
    readonly CheckBox god = new() { Text = L.T("God-Modus – Gegner haben Angriff 0", "God mode – enemies have 0 attack"), AutoSize = true, Margin = new Padding(2, 6, 0, 2) };
    readonly CheckBox unlockAll = new() { Text = L.T("Alles freischalten (Dark Road)", "Unlock everything (Dark Road)"), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 6, 0, 2) };
    readonly Dictionary<string, (CheckBox on, NumericUpDown val)> valueRows = new();
    readonly Label saveModTarget = new() { AutoSize = true, Margin = new Padding(2, 2, 0, 6) };
    readonly ListView saveList = new() { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Dock = DockStyle.Fill };
    static readonly Size[] WinSizes = { new(1280, 720), new(1600, 900), new(1920, 1080), new(2560, 1440) };
    static string SizeLabel(Size z) => $"{z.Width} × {z.Height}" + (z.Width switch
    {
        1280 => L.T("  (niedrig)", "  (low)"),
        1600 => L.T("  (mittel)", "  (medium)"),
        1920 => L.T("  (hoch, empfohlen)", "  (high, recommended)"),
        2560 => L.T("  (sehr hoch, experimentell)", "  (very high, experimental)"),
        _ => ""
    });

    public LauncherForm(bool autoPlay = false)
    {
        Text = "Kingdom Hearts Union χ Dark Road – Launcher";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(820, 800);
        MinimumSize = new Size(720, 620);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        // tab pages without their own header row: the game-style button bar below the logo selects them
        var tabs = new TabControl { Appearance = TabAppearance.FlatButtons, ItemSize = new Size(0, 1), SizeMode = TabSizeMode.Fixed };
        // the TabControl draws a light frame: let it overhang its host so only the page area is visible
        var host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        host.Controls.Add(tabs);
        host.Resize += (_, _) => tabs.Bounds = new Rectangle(-4, -5, host.Width + 8, host.Height + 9);
        tabs.TabPages.Add(OverviewTab());
        tabs.TabPages.Add(GraphicsTab());
        tabs.TabPages.Add(LanguageTab());
        tabs.TabPages.Add(SavesTab());
        tabs.TabPages.Add(ModsTab());
        tabs.TabPages.Add(GameFilesTab());
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(10, 8, 10, 4), WrapContents = false, BackColor = Theme.Bg };
        var tabButtons = new List<GameButton>();
        int current = 0;
        for (int i = 0; i < tabs.TabPages.Count; i++)
        {
            int idx = i;
            var b = new GameButton { Text = tabs.TabPages[i].Text, Height = 36, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 0, 2, 0) };
            b.Width = TextRenderer.MeasureText(b.Text, b.Font).Width + 34;
            b.Click += (_, _) => { current = idx; tabs.SelectedIndex = idx; MarkTab(); };
            tabButtons.Add(b); bar.Controls.Add(b);
        }
        void MarkTab() { for (int i = 0; i < tabButtons.Count; i++) { tabButtons[i].Selected = i == current; tabButtons[i].Invalidate(); } }
        MarkTab();
        tabs.SelectedIndexChanged += (_, _) => { Store(); RefreshSummary(); RefreshSaves(); MarkTab(); };
        var play = new GameButton { Text = L.T("▶   SPIELEN", "▶   PLAY"), Dock = DockStyle.Fill, Orange = true, Font = new Font("Segoe UI", 16f, FontStyle.Bold) };
        play.Click += (_, _) => Play();
        AcceptButton = play;
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 70, Padding = new Padding(120, 8, 120, 8) };
        bottom.Controls.Add(play);
        var header = new HeaderPanel { Dock = DockStyle.Top };
        var art = Theme.Art("icon.png");
        if (art != null) try { Icon = Icon.FromHandle(new Bitmap(art, 64, 64).GetHicon()); } catch { }
        Controls.Add(host);
        Controls.Add(bar);
        Controls.Add(header);
        Controls.Add(bottom);
        Controls.Add(status);
        Theme.Apply(this);
        status.BackColor = Theme.Panel;
        LoadIntoControls();
        RefreshSaves();
        RefreshSummary();
        if (!File.Exists(Paths.Runtime)) SetStatus(L.T("win.apk fehlt: ", "win.apk missing: ") + Paths.Runtime, true);
        if (autoPlay) Shown += (_, _) => BeginInvoke(Play);
    }

    // ---------- tabs ----------
    TabPage OverviewTab()
    {
        var p = new TabPage(L.T("Übersicht", "Overview"));
        summary.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        summary.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.Controls.Add(summary);
        return p;
    }

    TabPage GraphicsTab()
    {
        var p = new TabPage(L.T("Grafik", "Graphics"));
        var f = Flow(p);
        f.Controls.Add(Heading(L.T("Anzeige", "Display")));
        f.Controls.Add(modeWindow);
        f.Controls.Add(modeFull);
        f.Controls.Add(Hint(L.T("Wechsel zwischen Fenster und Vollbild hier im Launcher, vor dem Start.", "Switch between window and fullscreen here, before starting.")));
        f.Controls.Add(Heading(L.T("Auflösung / Grafikqualität im Fenster", "Resolution / graphics quality in window mode")));
        var scr = Screen.PrimaryScreen.WorkingArea;
        foreach (var sz in WinSizes) winSize.Items.Add(SizeLabel(sz) + (sz.Width > scr.Width || sz.Height + 40 > scr.Height ? L.T("  – größer als dein Bildschirm, wird verkleinert", "  – larger than your screen, will be scaled down") : ""));
        f.Controls.Add(winSize);
        f.Controls.Add(Hint(L.T("Das Spiel rendert genau in dieser Größe: höher = schärfer. Das Fenster lässt sich frei verschieben.", "The game renders at exactly this size: higher = sharper. The window can be moved freely.")));
        f.Controls.Add(Hint(L.T("Im Vollbild rendert das Spiel in der Auflösung deines Bildschirms.", "In fullscreen the game renders at your screen's resolution.")));
        f.Controls.Add(Hint(L.T("Bis 1920 × 1080 läuft es flüssig mit 60 FPS; 2560 × 1440 kann in großen Kämpfen ruckeln.", "Up to 1920 × 1080 it runs smoothly at 60 FPS; 2560 × 1440 may stutter in big battles.")));
        f.Controls.Add(Heading(L.T("Bildrate", "Frame rate")));
        f.Controls.Add(Hint(L.T("60 FPS – vom Spiel fest vorgegeben.", "60 FPS – fixed by the game.")));
        modeWindow.CheckedChanged += (_, _) => winSize.Enabled = modeWindow.Checked;
        return p;
    }

    TabPage GameFilesTab()
    {
        var p = new TabPage(L.T("Spieldaten", "Game files"));
        var f = Flow(p);
        Label Val(string t) => new() { Text = string.IsNullOrEmpty(t) ? L.T("(nicht gesetzt)", "(not set)") : t, AutoSize = true, MaximumSize = new Size(680, 0), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(2, 0, 0, 6) };
        f.Controls.Add(Heading(L.T("Spieldaten 5.0.1 (WW)", "Game files 5.0.1 (WW)")));
        f.Controls.Add(Val(s.GameDir));
        f.Controls.Add(Heading(L.T("Japanische Version (optional)", "Japanese version (optional)")));
        f.Controls.Add(Val(s.JpDir));
        f.Controls.Add(Heading(L.T("Installiert", "Installed")));
        f.Controls.Add(Val(Paths.Root));
        var langsOk = string.Join(", ", Paths.Languages.Where(Paths.HasLanguage).Select(l => l.ToUpperInvariant()));
        f.Controls.Add(Hint(L.T("Gebaute Sprachen: ", "Built languages: ") + langsOk));
        f.Controls.Add(Btn(L.T("Spieldaten ändern / neu einrichten …", "Change game files / rebuild …"), () =>
        {
            Store();
            if (Busy()) return;
            using var d = new SetupForm(false, s.GameDir, s.JpDir);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            RestartRequested = true; Close(); // reload everything with the new data
        }));
        f.Controls.Add(Hint(L.T("Nötig, wenn du deine Spieldateien verschoben hast oder die japanische Version nachträglich hinzufügen willst.",
                                "Needed if you moved your game files or want to add the Japanese version later.")));
        f.Controls.Add(Hint(L.T("Spielstände und Einstellungen bleiben erhalten.", "Save games and settings are kept.")));
        return p;
    }

    TabPage LanguageTab()
    {
        var p = new TabPage(L.T("Sprache", "Language"));
        var f = Flow(p);
        f.Controls.Add(Heading(L.T("Textsprache im Spiel", "In-game text language")));
        foreach (var r in langs) f.Controls.Add(r);
        f.Controls.Add(Hint(string.IsNullOrEmpty(s.JpDir)
            ? L.T("Sprachausgabe: Original. Japanische Stimmen und Japanisch als Textsprache gibt es mit der japanischen Version (Reiter „Spieldaten“).",
                  "Voice-over: original. Japanese voices and Japanese text need the Japanese version (tab “Game files”).")
            : L.T("Die Sprachausgabe ist immer Japanisch.", "Voice-over is always Japanese.")));
        f.Controls.Add(Hint(L.T("Der Spielstand bleibt beim Sprachwechsel erhalten.", "Your save is kept when switching languages.")));
        f.Controls.Add(Heading(L.T("Sprache des Launchers", "Launcher language")));
        var ui = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        ui.Controls.Add(uiDe); ui.Controls.Add(uiEn);
        f.Controls.Add(ui);
        (L.En ? uiEn : uiDe).Checked = true;
        void Switch(string lang)
        {
            if (s.UiLanguage == lang) return;
            Store(); s.UiLanguage = lang; s.Save();
            RestartRequested = true; Close();
        }
        uiDe.CheckedChanged += (_, _) => { if (uiDe.Checked) Switch("de"); };
        uiEn.CheckedChanged += (_, _) => { if (uiEn.Checked) Switch("en"); };
        return p;
    }

    TabPage SavesTab()
    {
        var p = new TabPage(L.T("Spielstände", "Saves"));
        saveList.Columns.Add(L.T("Name", "Name"), 220);
        saveList.Columns.Add(L.T("Zuletzt gespielt", "Last played"), 150);
        saveList.Columns.Add(L.T("Fortschritt", "Progress"), 110);
        saveList.Columns.Add("", 70);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 92, Padding = new Padding(4), WrapContents = true };
        bar.Controls.Add(Btn(L.T("Zum Spielen auswählen", "Select for playing"), () => { var n = Selected(); if (n == null) return; s.ActiveSave = n; s.Save(); RefreshSaves(); SetStatus(L.T($"„{n}“ ist jetzt ausgewählt.", $"\"{n}\" is now selected.")); }));
        bar.Controls.Add(Btn(L.T("Neu", "New"), NewSave));
        bar.Controls.Add(Btn(L.T("Umbenennen", "Rename"), RenameSave));
        bar.Controls.Add(Btn(L.T("Löschen", "Delete"), DeleteSave));
        bar.Controls.Add(Btn(L.T("Aus Web-Version importieren…", "Import from web version…"), ImportSave));
        bar.Controls.Add(Btn(L.T("Exportieren…", "Export…"), ExportSave));
        bar.Controls.Add(Btn(L.T("Ordner öffnen", "Open folder"), () => System.Diagnostics.Process.Start("explorer.exe", Saves.Dir(Selected() ?? s.ActiveSave))));
        saveList.DoubleClick += (_, _) => { var n = Selected(); if (n != null) { s.ActiveSave = n; s.Save(); RefreshSaves(); } };
        p.Controls.Add(saveList);
        p.Controls.Add(bar);
        return p;
    }

    TabPage ModsTab()
    {
        var p = new TabPage("Mods");
        var f = Flow(p);

        f.Controls.Add(Heading(L.T("Spielgeschwindigkeit", "Game speed")));
        foreach (var v in ModsForm.Speeds) startSpeed.Items.Add(ModsForm.SpeedLabel(v));
        f.Controls.Add(startSpeed);
        f.Controls.Add(Hint(L.T("Startwert. Im Spiel mit F9 live umstellen (1× bis 4×). Videos und Musik laufen normal weiter.",
                                "Start value. Change it live in game with F9 (1× to 4×). Videos and music play at normal speed.")));

        f.Controls.Add(Heading(L.T("Kampf-Mods (werden beim Start ins Spiel eingebaut)", "Battle mods (built into the game when it starts)")));
        foreach (var m in ModBuilder.ExpMultipliers) expMul.Items.Add(m == 1 ? L.T("EXP / BP normal", "EXP / BP normal") : $"EXP / BP × {m}");
        f.Controls.Add(expMul);
        f.Controls.Add(Hint(L.T("KHUX: Erfahrung von Gegnern (auch Raid-Bosse).  Dark Road: BP von Gegnern (BP = Erfahrung zum Leveln).",
                                "KHUX: experience from enemies (raid bosses too).  Dark Road: BP from enemies (BP = experience for levelling).")));
        f.Controls.Add(oneHit);
        f.Controls.Add(god);
        f.Controls.Add(Hint(L.T("Gelten für KHUX und Dark Road, nur solange der Haken gesetzt ist. Beim ersten Start mit neuer Einstellung",
                                "Apply to KHUX and Dark Road, only while ticked. On the first start with a new combination")));
        f.Controls.Add(Hint(L.T("wird das Spielpaket einmal neu gebaut (ca. 10 s).", "the game package is rebuilt once (about 10 s).")));

        f.Controls.Add(Heading(L.T("Spielstand-Mods (Dark Road)", "Save mods (Dark Road)")));
        f.Controls.Add(saveModTarget);
        f.Controls.Add(unlockAll);
        f.Controls.Add(new Label
        {
            AutoSize = true, ForeColor = Color.Firebrick, Margin = new Padding(20, 0, 0, 6),
            Text = L.T("⚠ ENDGÜLTIGER MOD: schaltet alle Boss-Stufen, Story-Kapitel und Theater-Episoden frei.\n" +
                       "Das wird im Spielstand gespeichert und lässt sich NICHT rückgängig machen.\n" +
                       "Vorher den Spielstand exportieren oder einen neuen Spielstand dafür anlegen.",
                       "⚠ PERMANENT MOD: unlocks all boss stages, story chapters and theater episodes.\n" +
                       "This is written into the save and CANNOT be undone.\n" +
                       "Export your save first or create a separate save for it.")
        });
        unlockAll.CheckedChanged += (_, _) =>
        {
            if (!unlockAll.Checked || s.UnlockAllPending) return;
            var r = MessageBox.Show(this,
                L.T($"„Alles freischalten“ für den Spielstand {L.Q(s.ActiveSave)} vormerken?\n\nDas ist endgültig: Nach dem nächsten Speichern im Spiel lässt es sich nicht mehr rückgängig machen.",
                    $"Queue \"Unlock everything\" for the save {L.Q(s.ActiveSave)}?\n\nThis is permanent: once the game next saves, it cannot be undone."),
                L.T("Endgültiger Mod", "Permanent mod"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) unlockAll.Checked = false;
        };

        f.Controls.Add(Hint(L.T("Werte beim nächsten Start setzen (Haken = setzen):", "Set values on next start (tick = set):")));
        var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 4, Margin = new Padding(16, 2, 0, 4) };
        int i = 0;
        foreach (var fld in Trainer.Fields)
        {
            var on = new CheckBox { Text = fld.Label, AutoSize = true, Margin = new Padding(0, 6, 8, 0) };
            var val = new NumericUpDown { Minimum = 0, Maximum = 99_999_999, Width = 110, ThousandsSeparator = true, Margin = new Padding(0, 3, 24, 0) };
            val.ValueChanged += (_, _) => on.Checked = true;
            valueRows[fld.Name] = (on, val);
            grid.Controls.Add(on, (i % 2) * 2, i / 2);
            grid.Controls.Add(val, (i % 2) * 2 + 1, i / 2);
            i++;
        }
        f.Controls.Add(grid);
        f.Controls.Add(Hint(L.T("Spielstand-Mods werden angewendet, sobald Dark Road geladen ist, und sind dauerhaft, sobald das Spiel",
                                "Save mods are applied as soon as Dark Road is loaded and become permanent once the game")));
        f.Controls.Add(Hint(L.T("selbst speichert (z. B. nach einem Kampf). Bis dahin bleiben sie hier vorgemerkt.",
                                "saves by itself (e.g. after a battle). Until then they stay queued here.")));
        return p;
    }

    // ---------- saves ----------
    string Selected() => saveList.SelectedItems.Count > 0 ? (string)saveList.SelectedItems[0].Tag : null;

    void RefreshSaves()
    {
        var list = Saves.List();
        if (list.Count == 0) { Saves.Create(s.ActiveSave); list = Saves.List(); }
        if (!list.Any(i => i.Name == s.ActiveSave)) { s.ActiveSave = list[0].Name; s.Save(); }
        saveList.BeginUpdate();
        saveList.Items.Clear();
        foreach (var i in list)
        {
            var it = new ListViewItem(i.Name) { Tag = i.Name };
            it.SubItems.Add(i.Bytes == 0 ? "–" : i.LastWrite.ToString(L.En ? "yyyy-MM-dd HH:mm" : "dd.MM.yyyy HH:mm"));
            it.SubItems.Add(i.HasProgress ? L.T("vorhanden", "yes") : L.T("neu", "new"));
            it.SubItems.Add(i.Name == s.ActiveSave ? L.T("● aktiv", "● active") : "");
            if (i.Name == s.ActiveSave) it.Font = new Font(saveList.Font, FontStyle.Bold);
            saveList.Items.Add(it);
        }
        saveList.EndUpdate();
        saveModTarget.Text = L.T($"Gilt für den ausgewählten Spielstand: {L.Q(s.ActiveSave)}", $"Applies to the selected save: {L.Q(s.ActiveSave)}");
    }

    void NewSave()
    {
        var name = Prompt(L.T("Neuer Spielstand", "New save"), "Name:", Saves.UniqueName(L.T("Spielstand", "Save")));
        if (name == null) return;
        Try(() => { Saves.Create(name); s.ActiveSave = name; s.Save(); RefreshSaves(); SetStatus(L.T($"„{name}“ angelegt und ausgewählt. Beim nächsten Start beginnt ein neues Spiel.", $"\"{name}\" created and selected. The next start begins a new game.")); });
    }

    void RenameSave()
    {
        var n = Selected(); if (n == null) return;
        var name = Prompt(L.T("Umbenennen", "Rename"), L.T("Neuer Name:", "New name:"), n);
        if (name == null || name == n) return;
        Try(() => { if (Busy()) return; Saves.Rename(n, name); if (s.ActiveSave == n) { s.ActiveSave = name; s.Save(); } RefreshSaves(); });
    }

    void DeleteSave()
    {
        var n = Selected(); if (n == null) return;
        var r = MessageBox.Show(this, L.T($"Spielstand „{n}“ löschen?\n\nDer Ordner kommt in den Papierkorb und lässt sich von dort wiederherstellen.", $"Delete save \"{n}\"?\n\nThe folder goes to the recycle bin and can be restored from there."),
            L.T("Spielstand löschen", "Delete save"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;
        Try(() => { if (Busy()) return; Saves.Delete(n); RefreshSaves(); SetStatus(L.T($"„{n}“ wurde in den Papierkorb verschoben.", $"\"{n}\" was moved to the recycle bin.")); });
    }

    void ImportSave()
    {
        using var dlg = new OpenFileDialog { Title = L.T("Spielstand der Web-Version wählen", "Choose a web-version save"), Filter = L.T("Web-Version-Spielstand (*.json)|*.json", "Web-version save (*.json)|*.json") };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var name = Prompt("Import", L.T("Name für den importierten Spielstand:", "Name for the imported save:"), Saves.UniqueName("Web-Import"));
        if (name == null) return;
        Try(() => { Saves.Create(name); Saves.ImportWeb(dlg.FileName, name); s.ActiveSave = name; s.Save(); RefreshSaves(); SetStatus(L.T($"Importiert als „{name}“ und ausgewählt.", $"Imported as \"{name}\" and selected.")); });
    }

    void ExportSave()
    {
        var n = Selected() ?? s.ActiveSave;
        using var dlg = new SaveFileDialog { Title = L.T("Spielstand exportieren", "Export save"), Filter = L.T("Web-Version-Spielstand (*.json)|*.json", "Web-version save (*.json)|*.json"), FileName = "nativeunion-save.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Try(() => { Saves.ExportWeb(n, dlg.FileName); SetStatus(L.T($"„{n}“ exportiert.", $"\"{n}\" exported.")); });
    }

    bool Busy()
    {
        if (Paths.RunningGames().Length == 0) return false;
        MessageBox.Show(this, L.T("Das Spiel läuft noch. Bitte zuerst beenden.", "The game is still running. Please close it first."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return true;
    }

    // ---------- play ----------
    async void Play()
    {
        Store();
        if (Busy()) return;
        try
        {
            SetStatus(L.T("Bereite Spiel vor …", "Preparing game …"));
            UseWaitCursor = true; Enabled = false;
            string apk;
            try { apk = await Task.Run(() => ModBuilder.Prepare(s, t => BeginInvoke(() => SetStatus(t)))); }
            finally { UseWaitCursor = false; Enabled = true; }
            Paths.HardLink(Paths.ActiveApk, apk);
            Paths.RelinkInstalled(apk);
            Paths.HardLink(Path.Combine(Paths.ObbDir, Paths.PatchObbName), Paths.LangPatchObb(s.Language));
            Saves.Activate(s.ActiveSave);
        }
        catch (Exception ex) { SetStatus(ex.Message, true); return; }

        Hide();
        string info;
        using (var g = new GameWindow(s)) { g.ShowDialog(); info = g.ExitInfo; }
        s.Save();
        Show(); Activate();
        LoadIntoControls(); // save mods may have been applied and cleared
        RefreshSaves(); RefreshSummary();
        SetStatus(info ?? L.T("Spiel beendet.", "Game closed."), info != null);
    }

    // ---------- settings <-> controls ----------
    void LoadIntoControls()
    {
        (s.Fullscreen ? modeFull : modeWindow).Checked = true;
        int wi = Array.FindIndex(WinSizes, z => z.Width == s.WindowWidth && z.Height == s.WindowHeight);
        if (wi < 0)
        {
            var last = $"{s.WindowWidth} × {s.WindowHeight} " + L.T("(zuletzt)", "(last used)");
            if (winSize.Items.Count == WinSizes.Length) winSize.Items.Add(last); else winSize.Items[WinSizes.Length] = last;
            wi = WinSizes.Length;
        }
        winSize.SelectedIndex = wi;
        winSize.Enabled = modeWindow.Checked;
        for (int i = 0; i < langs.Length; i++) langs[i].Enabled = Paths.HasLanguage(Paths.Languages[i]);
        if (!Paths.HasLanguage(s.Language)) s.Language = "de";
        langs[Math.Max(0, Array.IndexOf(Paths.Languages, s.Language))].Checked = true;
        startSpeed.SelectedIndex = Math.Max(0, Array.IndexOf(ModsForm.Speeds, s.GameSpeed));
        expMul.SelectedIndex = Math.Max(0, Array.IndexOf(ModBuilder.ExpMultipliers, s.ExpMultiplier));
        oneHit.Checked = s.OneHitKill;
        god.Checked = s.GodMode;
        unlockAll.Checked = s.UnlockAllPending;
        foreach (var (name, (on, val)) in valueRows)
        {
            bool has = s.PendingValues.TryGetValue(name, out var v);
            if (has) val.Value = Math.Clamp(v, (long)val.Minimum, (long)val.Maximum);
            on.Checked = has;
        }
    }

    void Store()
    {
        s.Fullscreen = modeFull.Checked;
        if (winSize.SelectedIndex >= 0 && winSize.SelectedIndex < WinSizes.Length)
        {
            var z = WinSizes[winSize.SelectedIndex];
            if (z.Width != s.WindowWidth || z.Height != s.WindowHeight) { s.WindowWidth = z.Width; s.WindowHeight = z.Height; s.WindowX = s.WindowY = int.MinValue; }
        }
        for (int i = 0; i < langs.Length; i++) if (langs[i].Checked) s.Language = Paths.Languages[i];
        if (startSpeed.SelectedIndex >= 0) s.GameSpeed = ModsForm.Speeds[startSpeed.SelectedIndex];
        if (expMul.SelectedIndex >= 0) s.ExpMultiplier = ModBuilder.ExpMultipliers[expMul.SelectedIndex];
        s.OneHitKill = oneHit.Checked;
        s.GodMode = god.Checked;
        s.UnlockAllPending = unlockAll.Checked;
        s.PendingValues = valueRows.Where(r => r.Value.on.Checked).ToDictionary(r => r.Key, r => (long)r.Value.val.Value);
        s.Save();
    }

    void RefreshSummary()
    {
        var lang = s.Language switch { "en" => "English", "jp" => "日本語", _ => "Deutsch" };
        var battle = new[]
        {
            s.ExpMultiplier > 1 ? $"EXP/BP × {s.ExpMultiplier}" : null,
            s.OneHitKill ? "1-Hit-Kill" : null,
            s.GodMode ? L.T("God-Modus", "God mode") : null,
        }.Where(x => x != null).ToList();
        var saveMods = new List<string>();
        if (s.UnlockAllPending) saveMods.Add(L.T("Alles freischalten", "Unlock everything"));
        if (s.PendingValues.Count > 0) saveMods.Add(L.T($"{s.PendingValues.Count} Werte", $"{s.PendingValues.Count} values"));
        var rows = new (string, string)[]
        {
            (L.T("Spielstand", "Save"), s.ActiveSave),
            (L.T("Sprache", "Language"), lang + (string.IsNullOrEmpty(s.JpDir) ? "" : L.T("   ·   Sprachausgabe Japanisch", "   ·   Japanese voice-over"))),
            (L.T("Anzeige", "Display"), s.Fullscreen ? L.T("Vollbild (Bildschirmauflösung)", "Fullscreen (screen resolution)") : L.T($"Fenster {s.WindowWidth} × {s.WindowHeight}", $"Window {s.WindowWidth} × {s.WindowHeight}")),
            (L.T("Bildrate", "Frame rate"), "60 FPS"),
            (L.T("Geschwindigkeit", "Game speed"), ModsForm.SpeedLabel(s.GameSpeed) + L.T("   ·   im Spiel: F9", "   ·   in game: F9")),
            (L.T("Kampf-Mods", "Battle mods"), battle.Count > 0 ? string.Join("   ·   ", battle) : L.T("aus", "off")),
            (L.T("Spielstand-Mods", "Save mods"), saveMods.Count > 0 ? string.Join("   ·   ", saveMods) + L.T("  (vorgemerkt)", "  (queued)") : L.T("keine", "none")),
        };
        summary.SuspendLayout();
        summary.Controls.Clear(); summary.RowStyles.Clear();
        summary.RowCount = rows.Length + 1;
        for (int r = 0; r < rows.Length; r++)
        {
            summary.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            summary.Controls.Add(new Label { Text = rows[r].Item1, AutoSize = true, ForeColor = Theme.Dim, Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, 5, 0, 0) }, 0, r);
            summary.Controls.Add(new Label { Text = rows[r].Item2, AutoSize = true, ForeColor = Theme.Text, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 5, 0, 0) }, 1, r);
        }
        summary.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        summary.ResumeLayout();
    }

    // ---------- helpers ----------
    static FlowLayoutPanel Flow(TabPage p)
    {
        var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16, 10, 10, 10) };
        p.Controls.Add(f);
        return f;
    }
    static Label Heading(string t) => new() { Text = t, AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Margin = new Padding(0, 12, 0, 4) };
    static Label Hint(string t) => new() { Text = t, AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(2, 2, 0, 2) };
    static Button Btn(string t, Action a)
    {
        var b = new GameButton { Text = t, Height = 34, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Margin = new Padding(3, 4, 3, 4) };
        b.Width = TextRenderer.MeasureText(t, b.Font).Width + 34;
        b.Click += (_, _) => a(); return b;
    }

    void SetStatus(string t, bool error = false) { status.Text = t; status.ForeColor = error ? Theme.Warn : Theme.Dim; }
    void Try(Action a) { try { a(); } catch (Exception ex) { SetStatus(ex.Message, true); MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); } }

    string Prompt(string title, string label, string value)
    {
        using var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(380, 120), MinimizeBox = false, MaximizeBox = false, Font = Font };
        var l = new Label { Text = label, Left = 12, Top = 12, AutoSize = true };
        var t = new TextBox { Text = value, Left = 12, Top = 36, Width = 356 };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 212, Top = 76, Width = 75 };
        var cancel = new Button { Text = L.T("Abbrechen", "Cancel"), DialogResult = DialogResult.Cancel, Left = 293, Top = 76, Width = 75 };
        f.Controls.AddRange(new Control[] { l, t, ok, cancel });
        f.AcceptButton = ok; f.CancelButton = cancel;
        Theme.Apply(f);
        return f.ShowDialog(this) == DialogResult.OK ? t.Text.Trim() : null;
    }
}
