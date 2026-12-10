using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace KhLauncher;

/// <summary>Folder layout of the native build (the "Native" folder).</summary>
static class Paths
{
    public const string Package = "com.square_enix.android_googleplay.khuxww";
    public const string ApkName = "KHUx";                 // fixed name: win.apk keys the data folder on it
    public static readonly string[] Languages = { "de", "en", "jp" };

    public static string Root { get; set; } = FindRoot();
    public static string Game => Path.Combine(Root, "game");
    public static string Build => Path.Combine(Root, "build");
    public static string Data => Path.Combine(Root, "data");
    public static string Saves => Path.Combine(Root, "saves");
    public static string Logs => Path.Combine(Root, "logs");
    public static string SettingsFile => Path.Combine(Root, "launcher.json");
    public static string ActiveApk => Path.Combine(Game, ApkName + ".apk");
    public static string LangApk(string lang) => Path.Combine(Game, $"KHUx-{lang}.apk");
    public static string ObbDir => Path.Combine(Data, "android", "sdcard", "Android", "obb", Package);
    public static string PatchObbName => $"patch.87.{Package}.obb";
    public static string LangPatchObb(string lang) => Path.Combine(Build, lang, PatchObbName);
    public static string AppData => Path.Combine(Data, "android", "data", "data", ApkName);
    public static string MainObbName => $"main.76.{Package}.obb";
    public static string WinApkDir => Path.Combine(Root, "winapk");
    static string LegacyRuntime => Path.GetFullPath(Path.Combine(Root, "..", "Tools", "winapk", "app", "Win.apk", "bin", "winapk-runtime.exe"));
    public static string Runtime
    {
        get
        {
            var own = Path.Combine(WinApkDir, "Win.apk", "bin", "winapk-runtime.exe");
            return File.Exists(own) || !File.Exists(LegacyRuntime) ? own : LegacyRuntime;
        }
    }
    /// <summary>Unmodified game files (APK assets + OBBs) the language builds are made from.</summary>
    public static string BaseDir => Directory.Exists(Path.Combine(Build, "base-de")) ? Path.Combine(Build, "base-de") : Path.Combine(Build, "base");
    public static string MainObb => Path.Combine(BaseDir, MainObbName);
    public static string OriginalApk => Path.Combine(Game, "original.apk");
    /// <summary>Marker of an installed copy (written by the installer next to the launcher).</summary>
    public static string InstallMarker => Path.Combine(AppContext.BaseDirectory, "install.json");
    public static bool IsInstalledCopy => File.Exists(InstallMarker);

    public static bool HasLanguage(string lang) => File.Exists(LangApk(lang)) && File.Exists(LangPatchObb(lang));
    /// <summary>True once the first-start setup has built at least the English and German game.</summary>
    public static bool IsInstalled => File.Exists(Runtime) && HasLanguage("en") && HasLanguage("de") && File.Exists(MainObb);

    static string FindRoot()
    {
        var exeDir = Path.GetFullPath(AppContext.BaseDirectory).TrimEnd('\\');
        // installed copy, or a fresh setup exe: everything lives next to the launcher
        if (File.Exists(Path.Combine(exeDir, "install.json")) || File.Exists(Path.Combine(exeDir, "launcher.json"))) return exeDir;
        // development layout: <Native>\launcher\KH DarkRoad.exe
        var parent = Path.GetDirectoryName(exeDir);
        if (parent != null && Path.GetFileName(exeDir).Equals("launcher", StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(parent, "game", "KHUx-de.apk"))) return parent;
        return exeDir;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLink(string newFile, string existingFile, IntPtr sec);

    /// <summary>Points <paramref name="link"/> at <paramref name="target"/> as a hard link (no copy).</summary>
    public static void HardLink(string link, string target)
    {
        if (!File.Exists(target)) throw new FileNotFoundException("Datei fehlt", target);
        Directory.CreateDirectory(Path.GetDirectoryName(link));
        if (File.Exists(link))
        {
            if (SameFile(link, target)) return;
            File.Delete(link);
        }
        if (!CreateHardLink(link, target, IntPtr.Zero))
            throw new IOException($"Verknüpfung fehlgeschlagen ({Marshal.GetLastWin32Error()}): {link}");
    }

    /// <summary>Hard link when both files are on the same drive, otherwise a copy.</summary>
    public static void LinkOrCopy(string link, string target, Action<string> status = null)
    {
        try { HardLink(link, target); }
        catch (IOException) when (File.Exists(target))
        {
            status?.Invoke(L.T("Kopiere ", "Copying ") + Path.GetFileName(target) + " …");
            if (File.Exists(link)) File.Delete(link);
            File.Copy(target, link + ".part", true);
            File.Move(link + ".part", link);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct ByHandleInfo { public uint Attr; public long C, A, W; public uint Vol, SizeHi, SizeLo, Links, IdxHi, IdxLo; }
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out ByHandleInfo info);

    static bool SameFile(string a, string b)
    {
        try
        {
            using var fa = File.OpenHandle(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var fb = File.OpenHandle(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            GetFileInformationByHandle(fa, out var ia); GetFileInformationByHandle(fb, out var ib);
            return ia.Vol == ib.Vol && ia.IdxHi == ib.IdxHi && ia.IdxLo == ib.IdxLo;
        }
        catch { return false; }
    }

    /// <summary>win.apk keeps its own installed copy (base.apk, a hard link to the APK it was first started with)
    /// and only reinstalls when that is missing. Point it at the chosen language's APK and update its stamp,
    /// so the translated game code (identical in every language) is kept.</summary>
    public static void RelinkInstalled(string apk)
    {
        var appRoot = Path.Combine(Data, "android", "data", "app");
        if (!Directory.Exists(appRoot)) return;
        var fi = new FileInfo(apk);
        long ms = new DateTimeOffset(fi.LastWriteTimeUtc).ToUnixTimeMilliseconds();
        foreach (var dir in Directory.EnumerateDirectories(appRoot, Package + "-*", SearchOption.AllDirectories))
        {
            var baseApk = Path.Combine(dir, "base.apk");
            if (!File.Exists(baseApk)) continue;
            HardLink(baseApk, apk);
            File.WriteAllText(Path.Combine(dir, ".installed"), $"1 {fi.Length}:{ms}");
        }
    }

    public static bool IsJunction(string dir) =>
        Directory.Exists(dir) && new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>Makes <paramref name="link"/> a directory junction to <paramref name="target"/>.</summary>
    public static void Junction(string link, string target)
    {
        Directory.CreateDirectory(target);
        if (IsJunction(link))
        {
            if (string.Equals(new DirectoryInfo(link).LinkTarget?.TrimEnd('\\'), target.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
            Directory.Delete(link); // removes only the junction, not the target's contents
        }
        else if (Directory.Exists(link)) throw new IOException($"{link} ist ein echter Ordner, keine Verknüpfung.");
        Directory.CreateDirectory(Path.GetDirectoryName(link));
        JunctionViaCmd(link, target); // junctions need no admin rights, unlike symbolic links
    }

    public static void JunctionViaCmd(string link, string target)
    {
        var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false };
        using var p = Process.Start(psi); p.WaitForExit();
        if (!IsJunction(link)) throw new IOException("Ordnerverknüpfung konnte nicht erstellt werden: " + link);
    }

    public static Process[] RunningGames() =>
        Process.GetProcessesByName("winapk-runtime").Where(p =>
        {
            try { return string.Equals(p.MainModule?.FileName, Runtime, StringComparison.OrdinalIgnoreCase); } catch { return false; }
        }).ToArray();
}

class Settings
{
    public string Language { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
    public string Quality { get; set; } = "1080";        // 720 / 900 / 1080 / 1440
    public bool Fullscreen { get; set; } = false;
    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 720;
    public int WindowX { get; set; } = int.MinValue;
    public int WindowY { get; set; } = int.MinValue;
    public string ActiveSave { get; set; } = "Spielstand 1";
    public float GameSpeed { get; set; } = 1f;                    // start speed (mods)
    public string UiLanguage { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? "de" : "en";
    public int ExpMultiplier { get; set; } = 1;                   // battle mods baked into the APK
    public bool OneHitKill { get; set; } = false;
    public bool GodMode { get; set; } = false;
    // save mods: applied once to the active save when Dark Road is loaded, kept until the game has saved
    public bool UnlockAllPending { get; set; } = false;
    public Dictionary<string, long> PendingValues { get; set; } = new();
    // the player's own game files (set by the installer, changeable in the launcher)
    public string GameDir { get; set; } = "";
    public string JpDir { get; set; } = "";
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };

    public static Settings Load()
    {
        try { if (File.Exists(Paths.SettingsFile)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.SettingsFile)) ?? new(); }
        catch { }
        return new();
    }
    public void Save() => File.WriteAllText(Paths.SettingsFile, JsonSerializer.Serialize(this, Opt));

    public static readonly (string id, string label, string phone)[] Qualities =
    {
        ("720",  "Niedrig – 1280 × 720",                  "720x1280"),
        ("900",  "Mittel – 1600 × 900",                   "900x1600"),
        ("1080", "Hoch – 1920 × 1080 (empfohlen)",        "1080x1920"),
        ("1440", "Sehr hoch – 2560 × 1440 (experimentell)", "1440x2560"),
    };
    public string PhoneSize => Qualities.FirstOrDefault(q => q.id == Quality).phone ?? "1080x1920";
}
