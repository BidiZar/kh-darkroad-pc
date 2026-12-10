using System.Globalization;

namespace KhLauncher;

/// <summary>Small in-game window (F9): game speed only. All deeper mods live in the launcher.</summary>
class ModsForm : Form
{
    public static readonly float[] Speeds = { 1f, 1.5f, 2f, 3f, 4f };
    public static string SpeedLabel(float v) =>
        v == 1f ? "1× (normal)" : v.ToString("0.#", L.En ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("de-DE")) + "×";

    readonly Trainer trainer;
    readonly Settings settings;
    readonly List<RadioButton> buttons = new();
    readonly Label note = new() { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(2, 8, 0, 0) };

    public ModsForm(Trainer t, Settings s)
    {
        trainer = t; settings = s;
        Text = L.T("Spielgeschwindigkeit", "Game speed");
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Segoe UI", 10f);
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        KeyPreview = true;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode is Keys.F9 or Keys.Escape) { Hide(); return; }
            int i = e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9 ? e.KeyCode - Keys.NumPad1 : e.KeyCode - Keys.D1;
            if (i >= 0 && i < Speeds.Length) buttons[i].Checked = true;
        };

        var f = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(12), WrapContents = false };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        for (int i = 0; i < Speeds.Length; i++)
        {
            var v = Speeds[i];
            var b = new RadioButton { Appearance = Appearance.Button, Text = SpeedLabel(v).Replace(" (normal)", ""), Width = 64, Height = 40, TextAlign = ContentAlignment.MiddleCenter, Font = new Font(Font, FontStyle.Bold), Checked = v == s.GameSpeed };
            b.CheckedChanged += (_, _) => { if (b.Checked) Apply(v); };
            buttons.Add(b); row.Controls.Add(b);
        }
        f.Controls.Add(row);
        f.Controls.Add(new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(2, 8, 0, 0),
            Text = L.T("Tasten 1–5 wählen die Stufe · F9 / Esc schließt", "Keys 1–5 pick a speed · F9 / Esc closes") });
        f.Controls.Add(note);
        Controls.Add(f);
    }

    void Apply(float v)
    {
        settings.GameSpeed = v; settings.Save();
        int n = trainer.SetSpeed(v);
        note.Text = n > 0 ? L.T($"Geschwindigkeit {SpeedLabel(v)} aktiv.", $"Speed {SpeedLabel(v)} active.")
                          : L.T("Wird gesetzt, sobald das Spiel bereit ist.", "Will apply once the game is ready.");
    }
}
