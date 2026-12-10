using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;

namespace KhLauncher;

/// <summary>First-start setup: builds everything from the player's own game files.
/// In: the WW APK (5.0.1, arm64) + its main/patch OBB; optionally the JP version (APK + OBBs) for
/// Japanese voices and Japanese text. Out: win.apk, the English/German(/Japanese) game packages, data folder.</summary>
static class Installer
{
    const string WinApkUrl = "https://github.com/israel2176/win.apk/releases/download/v1.1.0/Win.apk-windows-x64.zip";
    const string WinApkSha256 = "1EE6D70E05128D6C20BA201F49B50FAAF0322A23045DB098C80504050989698B";
    const string WinApkZip = "Win.apk-windows-x64.zip";
    public const string JpPackage = "com.square_enix.android_googleplay.khuxjp";
    static readonly string[] AssetNames = { "aliud.png", "misc.mp4", "misc.png", "extra.mp4", "extra.png" };
    static readonly string[] FontNames = { "DFPSoGei-W5.TTF", "PNGoIWA-HW-Md.TTF", "PRGothIWA-Dm.TTF" };

    public record GameFiles(string Apk, string MainObb, string PatchObb);

    /// <summary>Finds APK and OBBs of one game version in a folder (and its subfolders, 3 levels).</summary>
    public static GameFiles Find(string dir, string package, out string problem)
    {
        problem = null;
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) { problem = L.T("Ordner nicht gefunden.", "Folder not found."); return null; }
        var files = Walk(dir, 3).ToList();
        string apk = files.Where(f => f.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)).FirstOrDefault(IsGameApk);
        string main = files.FirstOrDefault(f => Path.GetFileName(f).StartsWith("main.", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(f).EndsWith($".{package}.obb", StringComparison.OrdinalIgnoreCase));
        string patch = files.FirstOrDefault(f => Path.GetFileName(f).StartsWith("patch.", StringComparison.OrdinalIgnoreCase) && Path.GetFileName(f).EndsWith($".{package}.obb", StringComparison.OrdinalIgnoreCase));
        var miss = new List<string>();
        if (apk == null) miss.Add(L.T("APK (mit arm64-Spielcode)", "APK (with arm64 game code)"));
        if (main == null) miss.Add($"main.*.{package}.obb");
        if (patch == null) miss.Add($"patch.*.{package}.obb");
        if (miss.Count > 0) { problem = L.T("Fehlt: ", "Missing: ") + string.Join(", ", miss); return null; }
        return new GameFiles(apk, main, patch);
    }

    static IEnumerable<string> Walk(string dir, int depth)
    {
        IEnumerable<string> files = Array.Empty<string>(), subs = Array.Empty<string>();
        try { files = Directory.GetFiles(dir); subs = depth > 0 ? Directory.GetDirectories(dir) : subs; } catch { }
        foreach (var f in files) yield return f;
        foreach (var s in subs) foreach (var f in Walk(s, depth - 1)) yield return f;
    }

    static bool IsGameApk(string apk)
    {
        try
        {
            using var z = ZipFile.OpenRead(apk);
            return z.GetEntry("lib/arm64-v8a/libcocos2dcpp.so") != null && z.GetEntry("assets/misc.mp4") != null && z.GetEntry("assets/aliud.png") != null;
        }
        catch { return false; }
    }

    /// <summary>Runs the whole setup. <paramref name="step"/> gets short status lines, <paramref name="log"/> everything.</summary>
    public static void Run(GameFiles ww, GameFiles jp, Action<string> step, Action<string> log, CancellationToken ct)
    {
        Directory.CreateDirectory(Paths.Root);
        void Step(string s) { step(s); log("== " + s); }

        // 1. win.apk
        if (!File.Exists(Paths.Runtime))
        {
            Step(L.T("win.apk einrichten …", "Setting up win.apk …"));
            InstallWinApk(Path.GetDirectoryName(ww.Apk), log, step, ct);
        }
        ct.ThrowIfCancellationRequested();

        // 2. original game files
        Step(L.T("Spieldateien übernehmen …", "Taking over game files …"));
        var baseDir = Path.Combine(Paths.Build, "base");
        Directory.CreateDirectory(baseDir); Directory.CreateDirectory(Paths.Game);
        Paths.LinkOrCopy(Paths.OriginalApk, ww.Apk, step);
        ExtractAssets(ww.Apk, baseDir);
        ExtractArt(ww.Apk);
        Paths.LinkOrCopy(Path.Combine(baseDir, Paths.MainObbName), ww.MainObb, step);
        Paths.LinkOrCopy(Path.Combine(baseDir, Paths.PatchObbName), ww.PatchObb, step);
        ct.ThrowIfCancellationRequested();

        var tmp = Path.Combine(Paths.Build, "_setup");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        Directory.CreateDirectory(tmp);
        try
        {
            // 3. English base, with the Japanese voices when the JP version is given
            var en = Path.Combine(Paths.Build, "en");
            Reset(en);
            string jpSrc = null;
            if (jp != null)
            {
                Step(L.T("Japanische Sprachausgabe einbauen …", "Adding Japanese voice-over …"));
                jpSrc = Path.Combine(tmp, "jp-src");
                Directory.CreateDirectory(jpSrc);
                ExtractAssets(jp.Apk, jpSrc);
                Paths.LinkOrCopy(Path.Combine(jpSrc, Path.GetFileName(jp.MainObb)), jp.MainObb, step);
                Paths.LinkOrCopy(Path.Combine(jpSrc, Path.GetFileName(jp.PatchObb)), jp.PatchObb, step);
                var voice = Path.Combine(tmp, "voice");
                Directory.CreateDirectory(voice);
                BgadRunner.Run(log, "merge", baseDir, jpSrc, voice, Resource(tmp, "voices.txt"));
                foreach (var f in Directory.GetFiles(voice)) File.Move(f, Path.Combine(en, Path.GetFileName(f)));
            }
            foreach (var f in Directory.GetFiles(baseDir))
                if (Path.GetFileName(f) != Paths.MainObbName && !File.Exists(Path.Combine(en, Path.GetFileName(f))))
                    Paths.HardLink(Path.Combine(en, Path.GetFileName(f)), f);
            MakeApk(Paths.OriginalApk, en, Paths.LangApk("en"));
            ct.ThrowIfCancellationRequested();

            // table data (extra_mp4) of the English game: the base for translated tables
            var workEn = Path.Combine(tmp, "work-en");
            BgadRunner.Run(log, "extract", Content(tmp, "c-en", en), workEn, "^extra_mp4/");

            // 4. German
            Step(L.T("Deutsche Version bauen …", "Building German version …"));
            var deOv = Path.Combine(tmp, "de-ov");
            BgadRunner.Run(log, "tr-build", CopyTranslation(tmp), workEn, deOv);
            AsciiCutscenes(deOv);
            var fontOv = Path.Combine(tmp, "font-ov", "misc_mp4", "cocostudio", "publish");
            Directory.CreateDirectory(fontOv);
            var font = Resource(tmp, "font.ttf");
            foreach (var n in FontNames) File.Copy(font, Path.Combine(fontOv, n), true);
            BuildLanguage("de", en, tmp, log, deOv, Path.Combine(tmp, "font-ov"));
            ct.ThrowIfCancellationRequested();

            // 5. Japanese text
            if (jpSrc != null)
            {
                Step(L.T("Japanische Textversion bauen …", "Building Japanese text version …"));
                var workJp = Path.Combine(tmp, "work-jp");
                BgadRunner.Run(log, "extract", jpSrc, workJp, @"^((main|patch|misc_mp4)/text/|extra_mp4/)");
                var jpRaw = Path.Combine(tmp, "jp-raw"); var jpSet = Path.Combine(tmp, "jp-set"); var jpOv = Path.Combine(tmp, "jp-ov");
                BgadRunner.Run(log, "tr-export", workJp, jpRaw);
                BgadRunner.Run(log, "tr-lang", Path.Combine(tmp, "translation"), jpRaw, jpSet);
                BgadRunner.Run(log, "tr-build", jpSet, workEn, jpOv);
                BuildLanguage("jp", en, tmp, log, jpOv);
            }

            // 6. data folder for win.apk
            Step(L.T("Spielordner vorbereiten …", "Preparing game folder …"));
            Paths.HardLink(Path.Combine(Paths.ObbDir, Paths.MainObbName), Paths.MainObb);
            Paths.HardLink(Path.Combine(Paths.ObbDir, Paths.PatchObbName), Paths.LangPatchObb("de"));
            Paths.HardLink(Paths.ActiveApk, Paths.LangApk("de"));
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
        Step(L.T("Fertig.", "Done."));
    }

    /// <summary>Bakes the override folders into the English base and builds game\KHUx-{lang}.apk.</summary>
    static void BuildLanguage(string lang, string en, string tmp, Action<string> log, params string[] overrides)
    {
        var outDir = Path.Combine(Paths.Build, lang);
        Reset(outDir);
        BgadRunner.Run(log, new[] { "bake", Content(tmp, "c-" + lang, en), outDir }.Concat(overrides).ToArray());
        foreach (var f in Directory.GetFiles(en)) // containers the bake left unchanged
            if (!File.Exists(Path.Combine(outDir, Path.GetFileName(f)))) Paths.HardLink(Path.Combine(outDir, Path.GetFileName(f)), f);
        MakeApk(Paths.OriginalApk, outDir, Paths.LangApk(lang));
    }

    /// <summary>A complete content folder (language files + main OBB) made of hard links.</summary>
    static string Content(string tmp, string name, string langDir)
    {
        var c = Path.Combine(tmp, name);
        Reset(c);
        foreach (var f in Directory.GetFiles(langDir)) Paths.HardLink(Path.Combine(c, Path.GetFileName(f)), f);
        Paths.HardLink(Path.Combine(c, Paths.MainObbName), Paths.MainObb);
        return c;
    }

    /// <summary>The German texts are embedded in the launcher (resources "tr/…"): unpack them into the work folder.</summary>
    static string CopyTranslation(string tmp)
    {
        var dst = Path.Combine(tmp, "translation");
        if (Directory.Exists(dst)) return dst;
        var asm = typeof(Installer).Assembly;
        int n = 0;
        foreach (var name in asm.GetManifestResourceNames().Where(r => r.StartsWith("tr/")))
        {
            var d = Path.Combine(dst, name[3..].Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(d));
            using var s = asm.GetManifestResourceStream(name); using var o = File.Create(d); s.CopyTo(o);
            n++;
        }
        if (n == 0) throw new IOException(L.T("Die deutschen Texte fehlen im Launcher.", "The German texts are missing from the launcher."));
        return dst;
    }

    static string Resource(string tmp, string name)
    {
        var d = Path.Combine(tmp, "res-" + name);
        using var s = typeof(Installer).Assembly.GetManifestResourceStream(name) ?? throw new IOException("resource missing: " + name);
        using (var o = File.Create(d)) s.CopyTo(o);
        return d;
    }
    static void Reset(string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
    }

    /// <summary>Launcher artwork from the player's own APK (logo, stained glass, app icon) – nothing of it ships with the launcher.</summary>
    static void ExtractArt(string apk)
    {
        Directory.CreateDirectory(Theme.ArtDir);
        using var z = ZipFile.OpenRead(apk);
        foreach (var (src, dst) in new[] { ("assets/html/img/logo.png", "logo.png"), ("assets/html/img/bg.png", "bg.png"), ("res/drawable-xxhdpi-v4/icon_main.png", "icon.png") })
            try { z.GetEntry(src)?.ExtractToFile(Path.Combine(Theme.ArtDir, dst), true); } catch { }
        try { WriteIco(Path.Combine(Theme.ArtDir, "icon.png"), Theme.IconFile); UpdateShortcutIcons(); } catch { }
    }

    /// <summary>For installs made before the icon existed: build it once from the extracted art.</summary>
    public static void EnsureIcon()
    {
        try
        {
            if (File.Exists(Theme.IconFile)) return;
            var png = Path.Combine(Theme.ArtDir, "icon.png");
            if (!File.Exists(png))
            {
                var apk = File.Exists(Paths.OriginalApk) ? Paths.OriginalApk
                    : Directory.Exists(Paths.Game) ? Directory.EnumerateFiles(Paths.Game, "*.apk").FirstOrDefault() : null;
                if (apk != null) ExtractArt(apk);
                return;
            }
            if (File.Exists(png)) { WriteIco(png, Theme.IconFile); UpdateShortcutIcons(); }
        }
        catch { }
    }

    /// <summary>Multi-size .ico (PNG entries) from the APK's app icon.</summary>
    static void WriteIco(string png, string ico)
    {
        if (!File.Exists(png)) return;
        using var src = Image.FromStream(new MemoryStream(File.ReadAllBytes(png)));
        var sizes = new[] { 256, 64, 48, 32, 24, 16 };
        var blobs = new List<byte[]>();
        foreach (var s in sizes)
        {
            using var b = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(src, 0, 0, s, s);
            }
            using var ms = new MemoryStream();
            if (s == 256) b.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            else
            {
                // classic 32-bit DIB entry: what Windows Forms (and every shell view) reads reliably
                var w = new BinaryWriter(ms);
                w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = s - 1; y >= 0; y--)
                    for (int x = 0; x < s; x++) { var c = b.GetPixel(x, y); w.Write(c.B); w.Write(c.A == 0 ? (byte)0 : c.G); w.Write(c.A == 0 ? (byte)0 : c.R); w.Write(c.A); }
                int maskRow = ((s + 31) / 32) * 4;
                w.Write(new byte[maskRow * s]);
                w.Flush();
            }
            blobs.Add(ms.ToArray());
        }
        using var o = new BinaryWriter(File.Create(ico));
        o.Write((short)0); o.Write((short)1); o.Write((short)sizes.Length);
        int off = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++)
        {
            o.Write((byte)(sizes[i] % 256)); o.Write((byte)(sizes[i] % 256)); o.Write((byte)0); o.Write((byte)0);
            o.Write((short)1); o.Write((short)32); o.Write(blobs[i].Length); o.Write(off); off += blobs[i].Length;
        }
        foreach (var b in blobs) o.Write(b);
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);

    /// <summary>Points every shortcut to this launcher (desktop, start menu) at the game icon.</summary>
    public static void UpdateShortcutIcons()
    {
        if (!File.Exists(Theme.IconFile)) return;
        var exe = Path.GetFullPath(Environment.ProcessPath ?? Application.ExecutablePath);
        var dirs = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms };
        dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        foreach (var sf in dirs)
        {
            var dir = Environment.GetFolderPath(sf);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
            IEnumerable<string> links;
            try { links = Directory.EnumerateFiles(dir, "*.lnk", SearchOption.TopDirectoryOnly).Concat(Directory.EnumerateDirectories(dir).SelectMany(d => { try { return Directory.EnumerateFiles(d, "*.lnk"); } catch { return Enumerable.Empty<string>(); } })).ToList(); }
            catch { continue; }
            foreach (var l in links)
                try
                {
                    dynamic s = sh.CreateShortcut(l);
                    if (!string.Equals(Path.GetFullPath((string)s.TargetPath), exe, StringComparison.OrdinalIgnoreCase)) continue;
                    s.IconLocation = Theme.IconFile + ",0"; s.Save();
                }
                catch { }
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    static void ExtractAssets(string apk, string dir)
    {
        using var z = ZipFile.OpenRead(apk);
        foreach (var n in AssetNames)
        {
            var e = z.GetEntry("assets/" + n) ?? throw new IOException(L.T("Im APK fehlt ", "The APK lacks ") + "assets/" + n);
            var dst = Path.Combine(dir, n);
            if (File.Exists(dst)) File.Delete(dst);
            e.ExtractToFile(dst);
        }
    }

    /// <summary>Copy of the original APK whose game containers are replaced by the ones in <paramref name="assetDir"/>.</summary>
    public static void MakeApk(string sourceApk, string assetDir, string outApk)
    {
        var part = outApk + ".part";
        File.Copy(sourceApk, part, true);
        using (var z = ZipFile.Open(part, ZipArchiveMode.Update))
            foreach (var n in AssetNames)
            {
                var src = Path.Combine(assetDir, n);
                if (!File.Exists(src)) continue;
                z.GetEntry("assets/" + n)?.Delete();
                var e = z.CreateEntry("assets/" + n, CompressionLevel.NoCompression);
                using var o = e.Open(); using var i = File.OpenRead(src); i.CopyTo(o);
            }
        File.Move(part, outApk, true);
    }

    /// <summary>The KHUX cutscene renderer drops umlauts (an engine filter, not the font):
    /// write them as ae/oe/ue/ss there. Dark Road scenes (2100/2130/2140…) keep real umlauts.</summary>
    static void AsciiCutscenes(string content)
    {
        var utf8 = new System.Text.UTF8Encoding(false);
        foreach (var d in new[] { "main", "patch" })
        {
            var dir = Path.Combine(content, d, "text", "drama");
            if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.GetFiles(dir))
            {
                var name = Path.GetFileName(f);
                if (name.StartsWith("2100") || name.StartsWith("2130") || name.StartsWith("2140")) continue;
                var t = File.ReadAllText(f, utf8);
                var u = t.Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ß", "ss").Replace("ẞ", "SS");
                if (u != t) File.WriteAllText(f, u, utf8);
            }
        }
    }

    static void InstallWinApk(string gameDir, Action<string> log, Action<string> step, CancellationToken ct)
    {
        // a zip lying next to the launcher or the game files is used instead of downloading
        var zip = new[] { AppContext.BaseDirectory, Paths.Root, gameDir }.Select(d => Path.Combine(d, WinApkZip)).FirstOrDefault(File.Exists);
        bool downloaded = false;
        if (zip == null)
        {
            zip = Path.Combine(Paths.Root, WinApkZip + ".download");
            Download(WinApkUrl, zip, step, ct).GetAwaiter().GetResult();
            downloaded = true;
        }
        step(L.T("win.apk prüfen …", "Checking win.apk …"));
        string hash;
        using (var fs = File.OpenRead(zip)) hash = Convert.ToHexString(SHA256.HashData(fs));
        if (!hash.Equals(WinApkSha256, StringComparison.OrdinalIgnoreCase))
        {
            if (downloaded) File.Delete(zip);
            throw new IOException(L.T("win.apk: Prüfsumme stimmt nicht – Datei beschädigt oder falsche Version.", "win.apk: checksum mismatch – file damaged or wrong version.") + $" ({hash})");
        }
        log("win.apk sha256 ok");
        step(L.T("win.apk entpacken …", "Unpacking win.apk …"));
        var tmp = Paths.WinApkDir + ".part";
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        ZipFile.ExtractToDirectory(zip, tmp);
        if (Directory.Exists(Paths.WinApkDir)) Directory.Delete(Paths.WinApkDir, true);
        Directory.Move(tmp, Paths.WinApkDir);
        if (downloaded || Path.GetDirectoryName(Path.GetFullPath(zip)).TrimEnd('\\').Equals(Paths.Root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) File.Delete(zip);
        if (!File.Exists(Paths.Runtime)) throw new IOException(L.T("win.apk unvollständig: ", "win.apk incomplete: ") + Paths.Runtime);
    }

    static async Task Download(string url, string dst, Action<string> step, CancellationToken ct)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("KhDarkRoadLauncher/1.0");
        using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        r.EnsureSuccessStatusCode();
        long total = r.Content.Headers.ContentLength ?? 0, done = 0, lastMb = -1;
        await using var src = await r.Content.ReadAsStreamAsync(ct);
        await using var o = File.Create(dst);
        var buf = new byte[1 << 20];
        int n;
        while ((n = await src.ReadAsync(buf, ct)) > 0)
        {
            await o.WriteAsync(buf.AsMemory(0, n), ct);
            done += n;
            if (done >> 22 != lastMb) { lastMb = done >> 22; step(L.T("win.apk herunterladen … ", "Downloading win.apk … ") + (total > 0 ? $"{done * 100 / total} %" : $"{done >> 20} MB")); }
        }
    }
}

