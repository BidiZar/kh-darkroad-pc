using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace KhLauncher;

/// <summary>One save value the mods panel can read and change (same list as the web version's save editor).</summary>
record SaveField(string Name, string De, string En, int Size, int Section = -1, int Offset = 0, int Pointer = -1)
{
    public string Label => L.T(De, En);
}

/// <summary>Reads and writes game values in the running win.apk runtime.
/// The game's ARM code runs identity-mapped inside winapk-runtime.exe, so an address in libcocos2dcpp.so is module base + ELF address.
/// Addresses come from the arm64 libcocos2dcpp.so of KHUx 5.0.1 WW (checked against the code).</summary>
class Trainer : IDisposable
{
    // libcocos2dcpp.so (arm64) addresses
    const long JniOnLoad = 0xB5FCE0;
    const long SaveData = 0x1337778;      // array of save section objects
    const long ApiState = 0x1331FD0;      // static API state object
    const long DirectorPtr = 0x13394D0;   // cocos2d::Director singleton
    const int DirSchedulersBegin = 0xB0;  // std::map<?, Scheduler*> begin node
    const int DirSchedulersEnd = 0xB8;    // map end node (embedded in the Director)
    const int DirScheduler = 0x120;       // main scheduler? (not used; the map holds every scheduler that gets updated)
    const int SchedTimeScale = 0x0C;      // Scheduler::_timeScale

    /// <summary>Dark Road values the launcher can set on the next start.</summary>
    public static readonly SaveField[] Fields =
    {
        new("bp", "BP", "BP", 4, 32, 0),
        new("key1", "Schlüssel 1", "Keys 1", 4, 32, 4),
        new("key2", "Schlüssel 2", "Keys 2", 4, 32, 8),
        new("drawTicket", "Ziehtickets", "Draw tickets", 4, 32, 12),
        new("amulet", "Amulette", "Amulets", 4, 32, 16),
        new("shopPoint", "Shoppunkte", "Shop points", 4, 32, 20),
        new("level", "Level", "Level", 4, 30, 0),
        new("hp", "HP", "HP", 4, 30, 4),
        new("attack", "Angriff", "Attack", 4, 30, 8),
        new("defense", "Abwehr", "Defense", 4, 30, 12),
        new("magic", "Magie", "Magic", 4, 30, 16),
        new("resistMagic", "Magieresistenz", "Magic defense", 4, 30, 20),
    };
    /// <summary>"Unlock everything": next boss stage 119 = all Dark Road stages, story chapters and theater episodes open.</summary>
    public static readonly SaveField NextOpenId = new("nextOpenId", "Nächste Boss-Stufe", "Next boss stage", 4, 44, 0);
    public const long UnlockAllStage = 119;

    readonly Process proc;
    readonly IntPtr h;
    long baseAddr;

    public Trainer(Process p)
    {
        proc = p;
        h = OpenProcess(PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, false, p.Id);
        if (h == IntPtr.Zero) throw new InvalidOperationException(L.T("Kein Zugriff auf den Spielprozess.", "No access to the game process."));
    }

    public bool Ready => baseAddr != 0;

    static readonly Regex OnLoad = new(@"libcocos2dcpp\.so: JNI_OnLoad \(at ([0-9A-Fa-f]+)\)");

    /// <summary>Feed every runtime log line here: the JNI_OnLoad line gives the module base.</summary>
    public void OnLogLine(string line)
    {
        if (baseAddr != 0 || line == null) return;
        var m = OnLoad.Match(line);
        if (m.Success) baseAddr = Convert.ToInt64(m.Groups[1].Value, 16) - JniOnLoad;
    }

    // ---- raw memory ----
    byte[] Read(long addr, int n)
    {
        var b = new byte[n];
        if (addr == 0 || !ReadProcessMemory(h, (IntPtr)addr, b, n, out var got) || got != n) throw new InvalidOperationException("Speicher nicht lesbar");
        return b;
    }
    void Write(long addr, byte[] b)
    {
        if (addr == 0 || !WriteProcessMemory(h, (IntPtr)addr, b, b.Length, out var put) || put != b.Length) throw new InvalidOperationException("Speicher nicht beschreibbar");
    }
    long R64(long a) => BitConverter.ToInt64(Read(a, 8));
    uint R32(long a) => BitConverter.ToUInt32(Read(a, 4));

    // ---- save sections ----
    /// <summary>Section object and its encrypted data block, or null while that part of the game is not loaded.</summary>
    (long obj, long data)? Section(int s)
    {
        if (!Ready) return null;
        long obj = R64(baseAddr + SaveData + s * 8L);
        if (obj == 0) return null;
        long data = R64(obj + 16);
        return data == 0 ? null : (obj, data);
    }

    /// <summary>The game XORs every save byte with a key stream (MSVC rand LCG seeded by position + per-section key);
    /// same code in its read (0x3937EC) and write (0x3933B4) functions.</summary>
    static void Crypt(byte[] b, uint key, int pos)
    {
        for (int i = 0; i < b.Length; i++)
            b[i] ^= (byte)((((uint)(pos + i) + key) * 0x343FDu + 0x269EC3u) >> 16);
    }

    long? PlainAddr(SaveField f)
    {
        if (f.Pointer < 0) return null;
        long p = R64(baseAddr + ApiState + f.Pointer);
        return p == 0 ? null : p + f.Offset;
    }

    public long? Get(SaveField f)
    {
        try
        {
            if (!Ready) return null;
            byte[] b;
            if (f.Pointer >= 0)
            {
                var a = PlainAddr(f); if (a == null) return null;
                b = Read(a.Value, f.Size);
            }
            else
            {
                var s = Section(f.Section); if (s == null) return null;
                b = Read(s.Value.data + f.Offset, f.Size);
                Crypt(b, R32(s.Value.obj + 8), f.Offset);
            }
            return f.Size switch { 1 => b[0], 4 => BitConverter.ToInt32(b), _ => BitConverter.ToInt64(b) };
        }
        catch { return null; }
    }

    public static long Clamp(SaveField f, long v) => f.Size switch
    {
        1 => Math.Clamp(v, 0, 255),
        4 => Math.Clamp(v, int.MinValue, int.MaxValue),
        _ => v,
    };

    public bool Set(SaveField f, long v)
    {
        try
        {
            if (!Ready) return false;
            v = Clamp(f, v);
            byte[] b = f.Size switch { 1 => new[] { (byte)v }, 4 => BitConverter.GetBytes((int)v), _ => BitConverter.GetBytes(v) };
            if (f.Pointer >= 0)
            {
                var a = PlainAddr(f); if (a == null) return false;
                Write(a.Value, b);
                return true;
            }
            var s = Section(f.Section); if (s == null) return false;
            var (obj, data) = s.Value;
            Crypt(b, R32(obj + 8), f.Offset);
            Write(data + f.Offset, b);
            // mark the touched 256-byte blocks dirty, like the game's write function, so the next save stores them
            uint first = (uint)f.Offset >> 8, end = ((uint)f.Offset + (uint)f.Size + 0xFF) >> 8;
            long dirty = R64(obj + 0x28);
            if (dirty != 0 && end > first) Write(dirty + first, Enumerable.Repeat((byte)1, (int)(end - first)).ToArray());
            return true;
        }
        catch { return false; }
    }

    // ---- title screen ----
    const long VersionFormat = 0xE4C61E;  // "Version %s" (title screen label, filled from misc info/version)

    /// <summary>Empties the title screen's "Version %s" format string, so no version text is shown.
    /// Only the display string changes; the version file (also compared with the save) stays as it is.</summary>
    public bool HideVersion()
    {
        try
        {
            if (!Ready) return false;
            long a = baseAddr + VersionFormat;
            var cur = Read(a, 10);
            if (cur[0] == 0) return true; // already hidden
            if (System.Text.Encoding.ASCII.GetString(cur) != "Version %s") return true; // unexpected: leave alone
            if (!VirtualProtectEx(h, (IntPtr)a, 1, 0x04, out var old)) return false; // PAGE_READWRITE
            try { Write(a, new byte[] { 0 }); }
            finally { VirtualProtectEx(h, (IntPtr)a, 1, old, out _); }
            return true;
        }
        catch { return false; }
    }

    // ---- game speed ----
    /// <summary>Sets cocos2d's Scheduler::_timeScale on every scheduler the Director updates. Returns how many were set.</summary>
    public int SetSpeed(float scale)
    {
        try
        {
            if (!Ready) return 0;
            long dir = R64(baseAddr + DirectorPtr);
            if (dir == 0) return 0;
            long end = dir + DirSchedulersEnd, node = R64(dir + DirSchedulersBegin);
            int n = 0;
            var bytes = BitConverter.GetBytes(scale);
            for (int guard = 0; node != 0 && node != end && guard < 64; guard++)
            {
                long sched = R64(node + 0x28);
                if (sched != 0) { Write(sched + SchedTimeScale, bytes); n++; }
                node = Next(node);
            }
            return n;
        }
        catch { return 0; }
    }

    /// <summary>In-order successor in libc++'s red-black tree (left 0, right 8, parent 0x10).</summary>
    long Next(long n)
    {
        long r = R64(n + 8);
        if (r != 0) { while (R64(r) != 0) r = R64(r); return r; }
        while (true)
        {
            long p = R64(n + 0x10);
            if (R64(p) == n) return p;
            n = p;
        }
    }

    public void Dispose() { if (h != IntPtr.Zero) CloseHandle(h); }

    const int PROCESS_VM_READ = 0x10, PROCESS_VM_WRITE = 0x20, PROCESS_VM_OPERATION = 0x8, PROCESS_QUERY_INFORMATION = 0x400;
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int n, out int got);
    [DllImport("kernel32.dll")] static extern bool VirtualProtectEx(IntPtr h, IntPtr addr, int size, uint prot, out uint old);
    [DllImport("kernel32.dll")] static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int n, out int put);
}
