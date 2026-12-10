using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace KhLauncher;

/// <summary>Dark Road look: deep navy, teal pill buttons with dark outline (like the game's menu bar),
/// gold headings, orange "PLAY" button (like the game's LEVEL UP button).
/// Logo and stained-glass background come from the player's own APK (extracted by the setup into &lt;Root&gt;\art).</summary>
static class Theme
{
    public static readonly Color Bg = Color.FromArgb(10, 19, 44);
    public static readonly Color Panel = Color.FromArgb(17, 31, 66);
    public static readonly Color Field = Color.FromArgb(22, 40, 82);
    public static readonly Color Line = Color.FromArgb(52, 84, 150);
    public static readonly Color Text = Color.FromArgb(240, 244, 255);
    public static readonly Color Dim = Color.FromArgb(150, 168, 210);
    public static readonly Color Gold = Color.FromArgb(236, 198, 104);
    public static readonly Color Warn = Color.FromArgb(255, 112, 112);
    public static readonly Color TealTop = Color.FromArgb(78, 222, 226), TealBottom = Color.FromArgb(18, 140, 168);
    public static readonly Color OrangeTop = Color.FromArgb(255, 178, 60), OrangeBottom = Color.FromArgb(222, 84, 28);
    public static readonly Color Outline = Color.FromArgb(8, 22, 44);

    public static string ArtDir => Path.Combine(Paths.Root, "art");
    public static Image Art(string name)
    {
        try { var p = Path.Combine(ArtDir, name); return File.Exists(p) ? Image.FromStream(new MemoryStream(File.ReadAllBytes(p))) : null; }
        catch { return null; }
    }

    public static string IconFile => Path.Combine(ArtDir, "icon.ico");
    /// <summary>The game's own icon (made from the player's APK at setup), else the launcher's.</summary>
    public static Icon AppIcon()
    {
        try { if (File.Exists(IconFile)) return new Icon(new MemoryStream(File.ReadAllBytes(IconFile))); } catch { }
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { return null; }
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    public static void DarkTitle(Form f)
    {
        f.HandleCreated += (_, _) => { int on = 1; try { DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch { } };
    }

    /// <summary>Colours a whole control tree. Labels that were "hints" (GrayText) become dim, bold ones gold.</summary>
    public static void Apply(Control root)
    {
        if (root is Form form) { form.BackColor = Bg; form.ForeColor = Text; DarkTitle(form); }
        foreach (Control c in root.Controls) Style(c);
    }

    static void Style(Control c)
    {
        switch (c)
        {
            case GameButton: break;
            case Button b:
                b.FlatStyle = FlatStyle.Flat; b.BackColor = Field; b.ForeColor = Text;
                b.FlatAppearance.BorderColor = Line; b.FlatAppearance.MouseOverBackColor = Color.FromArgb(32, 58, 112);
                b.Cursor = Cursors.Hand; break;
            case Label l:
                if (l.ForeColor == SystemColors.GrayText) l.ForeColor = Dim;
                else if (l.ForeColor == Color.Firebrick) l.ForeColor = Warn;
                else if (l.ForeColor == Color.SeaGreen) l.ForeColor = Color.FromArgb(110, 230, 160);
                else if (l.Font.Bold && l.Font.Size >= 10f) l.ForeColor = Gold;
                else l.ForeColor = Text;
                l.BackColor = Color.Transparent; break;
            case CheckBox or RadioButton:
                c.ForeColor = c.ForeColor == SystemColors.ControlText ? Text : c.ForeColor; c.BackColor = Color.Transparent; break;
            case TextBox or ComboBox or NumericUpDown:
                c.BackColor = Field; c.ForeColor = Text;
                if (c is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
                if (c is TextBox tb) tb.BorderStyle = BorderStyle.FixedSingle;
                if (c is NumericUpDown nu) nu.BorderStyle = BorderStyle.FixedSingle;
                break;
            case ListView lv: DarkList(lv); break;
            case TabPage tp: tp.UseVisualStyleBackColor = false; tp.BackColor = Bg; tp.ForeColor = Text; break;
            default: if (c.BackColor == SystemColors.Control || c.BackColor == Color.Transparent || c is Panel || c is TabControl) c.BackColor = Bg; c.ForeColor = Text; break;
        }
        foreach (Control k in c.Controls) Style(k);
    }

    static void DarkList(ListView lv)
    {
        lv.BackColor = Panel; lv.ForeColor = Text; lv.BorderStyle = BorderStyle.None;
        lv.OwnerDraw = true;
        // last column fills the rest, so the native (white) header background never shows
        void Fill() { if (lv.Columns.Count > 0) lv.Columns[lv.Columns.Count - 1].Width = -2; }
        lv.Resize += (_, _) => Fill(); lv.HandleCreated += (_, _) => Fill();
        lv.DrawColumnHeader += (_, e) =>
        {
            using var bg = new SolidBrush(Field); e.Graphics.FillRectangle(bg, e.Bounds);
            using var pen = new Pen(Line); e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, new Font(lv.Font, FontStyle.Bold), Rectangle.Inflate(e.Bounds, -6, 0), Gold, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        lv.DrawItem += (_, e) => { };
        lv.DrawSubItem += (_, e) =>
        {
            bool sel = e.Item.Selected;
            using var bg = new SolidBrush(sel ? Color.FromArgb(30, 110, 140) : (e.ItemIndex % 2 == 0 ? Panel : Color.FromArgb(20, 36, 74)));
            e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.Item.Font ?? lv.Font, Rectangle.Inflate(e.Bounds, -6, 0), e.ColumnIndex == 3 ? Gold : Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
    }

    public static GraphicsPath Pill(RectangleF r, float radius)
    {
        var p = new GraphicsPath(); float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
}

/// <summary>Rounded gradient button with a dark outline and a light inner rim, like the game's menu buttons.</summary>
class GameButton : Button
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Orange { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)] public bool Selected { get; set; }
    bool hover, down;

    public GameButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent; ForeColor = Color.White; Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bg = new SolidBrush(Parent?.BackColor ?? Theme.Bg)) g.FillRectangle(bg, ClientRectangle);
        var r = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
        float rad = Math.Min(14f, r.Height / 2);
        Color top = Orange || Selected ? Theme.OrangeTop : Theme.TealTop, bot = Orange || Selected ? Theme.OrangeBottom : Theme.TealBottom;
        if (!Enabled) { top = Color.FromArgb(80, 96, 120); bot = Color.FromArgb(50, 62, 84); }
        else if (down) (top, bot) = (bot, top);
        else if (hover) { top = ControlPaint.Light(top, 0.25f); bot = ControlPaint.Light(bot, 0.15f); }
        using (var path = Theme.Pill(r, rad))
        using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
        {
            g.FillPath(br, path);
            using var outline = new Pen(Theme.Outline, 2.5f); g.DrawPath(outline, path);
        }
        var inner = RectangleF.Inflate(r, -3f, -3f);
        using (var ip = Theme.Pill(inner, rad - 3)) using (var rim = new Pen(Color.FromArgb(110, 255, 255, 255), 1f)) g.DrawPath(rim, ip);
        var tr = Rectangle.Round(r);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(tr.X + 1, tr.Y + 2, tr.Width, tr.Height), Theme.Outline, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, Text, Font, tr, Enabled ? Color.White : Color.Gainsboro, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

/// <summary>Header with the stained-glass circle and the game logo (both from the player's APK); text fallback without them.</summary>
class HeaderPanel : Panel
{
    readonly Image logo = Theme.Art("logo.png"), glass = Theme.Art("bg.png");

    public HeaderPanel()
    {
        DoubleBuffered = true; Height = 200;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using (var br = new LinearGradientBrush(ClientRectangle, Color.FromArgb(28, 52, 108), Theme.Bg, LinearGradientMode.Vertical)) g.FillRectangle(br, ClientRectangle);
        if (glass != null)
        {
            int d = Width * 7 / 10; var rc = new Rectangle((Width - d) / 2, Height / 2 - d / 2, d, d);
            using var ia = new System.Drawing.Imaging.ImageAttributes();
            ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.55f });
            g.DrawImage(glass, rc, 0, 0, glass.Width, glass.Height, GraphicsUnit.Pixel, ia);
        }
        if (logo != null)
        {
            // the first ~18 % of the logo is the publisher line: keep only the game logo
            int cut = logo.Height * 18 / 100;
            var src = new Rectangle(0, cut, logo.Width, logo.Height - cut);
            float h = Height - 16, w = h * src.Width / src.Height;
            g.DrawImage(logo, new RectangleF((Width - w) / 2, 8, w, h), src, GraphicsUnit.Pixel);
        }
        else
        {
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var f1 = new Font("Georgia", 26f, FontStyle.Bold); using var f2 = new Font("Georgia", 15f, FontStyle.Italic);
            using var gold = new SolidBrush(Theme.Gold); using var white = new SolidBrush(Theme.Text);
            g.DrawString("KINGDOM HEARTS", f1, white, new RectangleF(0, 30, Width, 60), fmt);
            g.DrawString("Union χ  ·  Dark Road", f2, gold, new RectangleF(0, 90, Width, 40), fmt);
        }
        using var pen = new Pen(Theme.Gold, 2f);
        g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
    }
}
