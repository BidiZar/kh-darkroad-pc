using System.Diagnostics;
using System.Reflection;

namespace KhLauncher;

/// <summary>Runs BgadTool (bundled into the launcher as a library) in a child process of the launcher itself
/// ("KH DarkRoad.exe --bgad …"), so its open container files are released when the step ends.</summary>
static class BgadRunner
{
    public static int RunInProcess(string[] args)
    {
        var asm = Assembly.Load("BgadTool");
        var r = asm.EntryPoint!.Invoke(null, new object[] { args });
        Console.Out.Flush(); Console.Error.Flush();
        return r is int i ? i : 0;
    }

    /// <summary>Runs one BgadTool command; every stderr line goes to <paramref name="log"/>. Throws on failure.</summary>
    public static void Run(Action<string> log, params string[] args)
    {
        var psi = new ProcessStartInfo(Environment.ProcessPath!) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        psi.ArgumentList.Add("--bgad");
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = new Process { StartInfo = psi };
        string last = "";
        p.ErrorDataReceived += (_, e) => { if (e.Data == null) return; last = e.Data; log?.Invoke(e.Data); };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) log?.Invoke(e.Data); };
        p.Start(); p.BeginErrorReadLine(); p.BeginOutputReadLine();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new IOException($"BgadTool {args[0]} " + L.T("fehlgeschlagen", "failed") + $" ({p.ExitCode}): {last}");
    }
}
