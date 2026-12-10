using System.Runtime.InteropServices;
using System.Text;

// ArmDis <lib.so> <vaddr hex> [count]   - disassemble AArch64 code at an ELF virtual address
// ArmDis <lib.so> xref <vaddr hex>      - find BL/B/ADRP+ADD references to an address
static class Program
{
    const string Llvm = "libLLVM-23.dll";
    [DllImport(Llvm)] static extern void LLVMInitializeAArch64TargetInfo();
    [DllImport(Llvm)] static extern void LLVMInitializeAArch64TargetMC();
    [DllImport(Llvm)] static extern void LLVMInitializeAArch64Disassembler();
    [DllImport(Llvm)] static extern IntPtr LLVMCreateDisasm([MarshalAs(UnmanagedType.LPStr)] string triple, IntPtr info, int tag, IntPtr getOp, IntPtr symLookup);
    [DllImport(Llvm)] static extern int LLVMSetDisasmOptions(IntPtr dc, ulong opts);
    [DllImport(Llvm)] static extern UIntPtr LLVMDisasmInstruction(IntPtr dc, byte[] bytes, ulong size, ulong pc, byte[] outStr, UIntPtr outSize);

    record Seg(ulong VAddr, ulong Off, ulong FileSz, ulong MemSz, uint Flags);

    static int Main(string[] a)
    {
        NativeLibrary.SetDllImportResolver(typeof(Program).Assembly, (name, asm, path) =>
            NativeLibrary.Load(Path.Combine(Environment.GetEnvironmentVariable("LLVM_BIN") ?? @"F:\LocalGames\Kingdom Hearts DarkRoad\Tools\winapk\app\Win.apk\clang\bin", name)));
        var elf = File.ReadAllBytes(a[0]);
        var segs = Segments(elf);
        LLVMInitializeAArch64TargetInfo(); LLVMInitializeAArch64TargetMC(); LLVMInitializeAArch64Disassembler();
        var dc = LLVMCreateDisasm("aarch64-linux-android", IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero);
        LLVMSetDisasmOptions(dc, 2 /* print immediates as hex */);

        if (a[1] == "sym")
        {
            // dump .dynsym entries whose name contains a[2]
            ulong shoff = BitConverter.ToUInt64(elf, 0x28); int shentsize = BitConverter.ToUInt16(elf, 0x3A), shnum = BitConverter.ToUInt16(elf, 0x3C);
            for (int i = 0; i < shnum; i++)
            {
                int sh = (int)shoff + i * shentsize;
                if (BitConverter.ToUInt32(elf, sh + 4) != 11) continue; // SHT_DYNSYM
                ulong off = BitConverter.ToUInt64(elf, sh + 0x18), size = BitConverter.ToUInt64(elf, sh + 0x20);
                int link = (int)BitConverter.ToUInt32(elf, sh + 0x28);
                ulong stroff = BitConverter.ToUInt64(elf, (int)shoff + link * shentsize + 0x18);
                for (ulong e = off; e < off + size; e += 24)
                {
                    uint nm = BitConverter.ToUInt32(elf, (int)e); ulong val = BitConverter.ToUInt64(elf, (int)e + 8);
                    int p = (int)(stroff + nm), q = p; while (elf[q] != 0) q++;
                    var name = Encoding.ASCII.GetString(elf, p, q - p);
                    if (val != 0 && name.Contains(a[2])) Console.WriteLine($"{val:X8} {name}");
                }
            }
            return 0;
        }
        if (a[1] == "all")
        {
            using var w = new StreamWriter(a[2]);
            foreach (var s in segs.Where(s => (s.Flags & 1) != 0))
                for (ulong v = s.VAddr; v + 4 <= s.VAddr + s.FileSz; v += 4) w.WriteLine(Line(elf, segs, dc, v));
            return 0;
        }
        if (a[1] == "xref") { Xref(elf, segs, Convert.ToUInt64(a[2], 16)); return 0; }
        if (a[1] == "func") { DumpFunc(elf, segs, dc, Convert.ToUInt64(a[2], 16), a.Length > 3 ? int.Parse(a[3]) : 2000); return 0; }
        ulong va = Convert.ToUInt64(a[1], 16);
        int n = a.Length > 2 ? int.Parse(a[2]) : 40;
        for (int i = 0; i < n; i++, va += 4) Console.WriteLine(Line(elf, segs, dc, va));
        return 0;
    }

    /// <summary>Disassembles from va until the first RET that is not followed by more code of the same function (heuristic: stops at ret when no branch targets lie beyond it).</summary>
    static void DumpFunc(byte[] elf, List<Seg> segs, IntPtr dc, ulong va, int max)
    {
        ulong far = va;
        for (int i = 0; i < max; i++, va += 4)
        {
            var l = Line(elf, segs, dc, va);
            Console.WriteLine(l);
            uint w = Word(elf, segs, va);
            // track forward branch targets (b, b.cond, cbz/cbnz, tbz/tbnz)
            ulong t = 0;
            if ((w & 0xFC000000) == 0x14000000) t = va + (ulong)(SignExt(w & 0x3FFFFFF, 26) * 4);
            else if ((w & 0xFF000010) == 0x54000000 || (w & 0x7E000000) == 0x34000000) t = va + (ulong)(SignExt((w >> 5) & 0x7FFFF, 19) * 4);
            else if ((w & 0x7E000000) == 0x36000000) t = va + (ulong)(SignExt((w >> 5) & 0x3FFF, 14) * 4);
            if (t > far && t < va + 0x4000) far = t;
            if (w == 0xD65F03C0 && va >= far) break;              // ret
            if ((w & 0xFC000000) == 0x14000000 && va >= far && t < va) break; // tail b backwards
        }
    }

    static long SignExt(uint v, int bits) { int s = 64 - bits; return ((long)v << s) >> s; }

    static string Line(byte[] elf, List<Seg> segs, IntPtr dc, ulong va)
    {
        var off = ToOff(segs, va);
        if (off == null) return $"{va:X8}: <unmapped>";
        var bytes = new byte[4]; Array.Copy(elf, (long)off.Value, bytes, 0, 4);
        var sb = new byte[256];
        var len = LLVMDisasmInstruction(dc, bytes, 4, va, sb, (UIntPtr)256);
        var text = len == UIntPtr.Zero ? ".word" : Encoding.ASCII.GetString(sb, 0, Array.IndexOf(sb, (byte)0)).Trim();
        uint w = BitConverter.ToUInt32(bytes);
        string note = "";
        if ((w & 0xFC000000) == 0x94000000 || (w & 0xFC000000) == 0x14000000)
            note = $"   ; -> {va + (ulong)(SignExt(w & 0x3FFFFFF, 26) * 4):X}";
        else if ((w & 0x9F000000) == 0x90000000)
        {
            long imm = ((long)SignExt(((w >> 5) & 0x7FFFF) << 2 | ((w >> 29) & 3), 21)) << 12;
            note = $"   ; page {(long)(va & ~0xFFFUL) + imm:X}";
        }
        return $"{va:X8}: {w:X8}  {text}{note}";
    }

    static uint Word(byte[] elf, List<Seg> segs, ulong va) { var o = ToOff(segs, va); return o == null ? 0 : BitConverter.ToUInt32(elf, (int)o.Value); }

    static void Xref(byte[] elf, List<Seg> segs, ulong target)
    {
        foreach (var s in segs.Where(s => (s.Flags & 1) != 0))
            for (ulong va = s.VAddr; va + 4 <= s.VAddr + s.FileSz; va += 4)
            {
                uint w = BitConverter.ToUInt32(elf, (int)(s.Off + (va - s.VAddr)));
                if ((w & 0x7C000000) == 0x14000000 && va + (ulong)(SignExt(w & 0x3FFFFFF, 26) * 4) == target)
                    Console.WriteLine($"{va:X8} {((w >> 31) != 0 ? "bl" : "b")}");
                else if ((w & 0x9F000000) == 0x90000000)
                {
                    long imm = ((long)SignExt(((w >> 5) & 0x7FFFF) << 2 | ((w >> 29) & 3), 21)) << 12;
                    ulong page = (ulong)((long)(va & ~0xFFFUL) + imm);
                    if (page != (target & ~0xFFFUL)) continue;
                    uint w2 = BitConverter.ToUInt32(elf, (int)(s.Off + (va + 4 - s.VAddr)));
                    uint lo = (w2 >> 10) & 0xFFF;
                    if ((w2 & 0xFF800000) == 0x91000000 && page + lo == target) Console.WriteLine($"{va:X8} adrp+add");
                    else if ((w2 & 0x3B000000) == 0x39000000) // ldr/str unsigned imm
                    {
                        int sz = (int)(w2 >> 30); if (page + (ulong)(lo << sz) == target) Console.WriteLine($"{va:X8} adrp+ldr/str");
                    }
                }
            }
    }

    static ulong? ToOff(List<Seg> segs, ulong va)
    {
        foreach (var s in segs) if (va >= s.VAddr && va < s.VAddr + s.FileSz) return s.Off + (va - s.VAddr);
        return null;
    }

    static List<Seg> Segments(byte[] e)
    {
        ulong phoff = BitConverter.ToUInt64(e, 0x20); int phentsize = BitConverter.ToUInt16(e, 0x36), phnum = BitConverter.ToUInt16(e, 0x38);
        var l = new List<Seg>();
        for (int i = 0; i < phnum; i++)
        {
            int p = (int)phoff + i * phentsize;
            if (BitConverter.ToUInt32(e, p) != 1) continue; // PT_LOAD
            l.Add(new Seg(BitConverter.ToUInt64(e, p + 0x10), BitConverter.ToUInt64(e, p + 8), BitConverter.ToUInt64(e, p + 0x20), BitConverter.ToUInt64(e, p + 0x28), BitConverter.ToUInt32(e, p + 4)));
        }
        return l;
    }
}
