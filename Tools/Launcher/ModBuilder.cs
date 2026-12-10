using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace KhLauncher;

/// <summary>Battle mods that change the game's own data tables (extra.mp4 inside the APK):
/// EXP/BP multiplier, one-hit kills and god mode (enemy attack 0). The modded APK is built once per setting and cached in game\mods.</summary>
static class ModBuilder
{
    public static readonly int[] ExpMultipliers = { 1, 2, 4 };
    static string BgadTool => Path.GetFullPath(Path.Combine(Paths.Root, "..", "Tools", "BgadTool", "bin", "out", "BgadTool.exe"));
    static string ModDir => Path.Combine(Paths.Game, "mods");
    static string MainObb => Path.Combine(Paths.Build, "base-de", $"main.76.{Paths.Package}.obb");

    public static bool Active(Settings s) => s.ExpMultiplier > 1 || s.OneHitKill || s.GodMode;

    /// <summary>Returns the APK to start: the plain language APK, or a cached/built modded copy.</summary>
    public static string Prepare(Settings s, Action<string> status)
    {
        var langApk = Paths.LangApk(s.Language);
        if (!Active(s)) return langApk;
        int mul = ExpMultipliers.Contains(s.ExpMultiplier) ? s.ExpMultiplier : 1;
        var key = $"{s.Language}-x{mul}{(s.OneHitKill ? "-1hit" : "")}{(s.GodMode ? "-god" : "")}";
        var target = Path.Combine(ModDir, $"KHUx-{key}.apk");
        if (File.Exists(target) && File.GetLastWriteTimeUtc(target) > File.GetLastWriteTimeUtc(langApk)) return target;

        status(L.T("Baue Mod-Paket (einmalig, ca. 10 Sekunden) …", "Building mod package (once, about 10 seconds) …"));
        Directory.CreateDirectory(ModDir);
        foreach (var old in Directory.GetFiles(ModDir, "*.apk")) // keep only one modded APK (~90 MB each)
            try { File.Delete(old); } catch { }

        var tmp = Path.Combine(Paths.Build, "_modtmp");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
        var content = Path.Combine(tmp, "content");
        Directory.CreateDirectory(content);
        try
        {
            foreach (var f in Directory.GetFiles(Path.Combine(Paths.Build, s.Language)))
                Paths.HardLink(Path.Combine(content, Path.GetFileName(f)), f);
            Paths.HardLink(Path.Combine(content, Path.GetFileName(MainObb)), MainObb);

            var tables = Path.Combine(tmp, "tables");
            Run("extract", content, tables, "^extra_mp4/(darkEnemy|enemy|raidEnemy)$");
            var ov = Path.Combine(tmp, "ov", "extra_mp4");
            Directory.CreateDirectory(ov);
            Patch(Path.Combine(tables, "extra_mp4", "darkEnemy"), Path.Combine(ov, "darkEnemy"), t =>
            { t = Mul(t, "dropBp", mul); if (s.OneHitKill) t = One(t, "hp"); return s.GodMode ? Zero(Zero(t, "attack"), "matk") : t; });
            Patch(Path.Combine(tables, "extra_mp4", "enemy"), Path.Combine(ov, "enemy"), t =>
            { t = Mul(t, "exp", mul); if (s.OneHitKill) t = One(t, "hp"); return s.GodMode ? Zero(t, "attack") : t; });
            Patch(Path.Combine(tables, "extra_mp4", "raidEnemy"), Path.Combine(ov, "raidEnemy"), t =>
            { t = Mul(Mul(t, "expAttack", mul), "expSuppress", mul); if (s.OneHitKill) t = One(t, "hp"); return s.GodMode ? Zero(t, "attack") : t; });

            var outDir = Path.Combine(tmp, "out");
            Run("bake", content, outDir, Path.Combine(tmp, "ov"));

            var part = target + ".tmp";
            File.Copy(langApk, part, true);
            using (var z = ZipFile.Open(part, ZipArchiveMode.Update))
                foreach (var n in new[] { "extra.mp4", "extra.png" })
                {
                    var src = Path.Combine(outDir, n);
                    if (!File.Exists(src)) throw new IOException(L.T("Mod-Paket unvollständig: ", "Mod package incomplete: ") + n);
                    z.GetEntry("assets/" + n)?.Delete();
                    var e = z.CreateEntry("assets/" + n, CompressionLevel.NoCompression);
                    using var o = e.Open(); using var i = File.OpenRead(src); i.CopyTo(o);
                }
            File.Move(part, target, true);
            return target;
        }
        finally { try { Directory.Delete(tmp, true); } catch { } }
    }

    static void Patch(string src, string dst, Func<string, string> f)
    {
        if (!File.Exists(src)) throw new IOException(L.T("Tabelle nicht gefunden: ", "Table not found: ") + Path.GetFileName(src));
        var t = f(File.ReadAllText(src));
        System.Text.Json.JsonDocument.Parse(t).Dispose(); // must still be valid JSON
        File.WriteAllText(dst, t);
    }

    // "key":123 or "key":[1,2,3]  (exact key: the leading quote keeps e.g. "dropHp" untouched for "hp")
    static string Mul(string t, string key, int m) => m == 1 ? t : Map(t, key, v => v * m);
    static string One(string t, string key) => Map(t, key, v => v > 0 ? 1 : v);
    static string Zero(string t, string key) => Map(t, key, v => 0);
    static string Map(string t, string key, Func<long, long> f)
    {
        var k = Regex.Escape(key);
        t = Regex.Replace(t, $"\"{k}\":(-?\\d+)(?=[,}}])", x => $"\"{key}\":{f(long.Parse(x.Groups[1].Value))}");
        return Regex.Replace(t, $"\"{k}\":\\[([-\\d,]*)\\]", x =>
            $"\"{key}\":[" + string.Join(",", x.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(v => f(long.Parse(v)))) + "]");
    }

    static void Run(params string[] args)
    {
        if (!File.Exists(BgadTool)) throw new FileNotFoundException(L.T("BgadTool fehlt: ", "BgadTool missing: ") + BgadTool, BgadTool);
        var psi = new ProcessStartInfo(BgadTool) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        var err = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new IOException($"BgadTool {args[0]} " + L.T("fehlgeschlagen", "failed") + $" ({p.ExitCode}): {err.Result.Trim().Split('\n').LastOrDefault()}");
    }
}
