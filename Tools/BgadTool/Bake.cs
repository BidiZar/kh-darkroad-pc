// bake <BaseContent> <OutDir> <OverrideDir> [OverrideDir...]
// Writes every loose override file (Cross Road layout: main/<name>, patch/<name>, misc_mp4/<name>,
// extra_mp4/<name>) as a natively encoded record into the containers, so the unmodified game
// (e.g. on win.apk) sees them without Cross Road's loader. Later override dirs win over earlier ones.
// Records are appended to a fresh copy of the "rest" container (patch OBB) or, for sets without one,
// of the base container (misc.mp4, extra.mp4); the index is rebuilt with updated size/md5 trailers.
// Only changed containers and indexes are written to <OutDir>; nothing in <BaseContent> is modified.
static class Bake
{
    static byte[] Zlib(byte[] d)
    {
        using var ms = new MemoryStream();
        using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal)) z.Write(d);
        return ms.ToArray();
    }

    static bool IsZlib(byte[] d) => d.Length >= 6 && d[0] == 0x78 && (d[0] * 256 + d[1]) % 31 == 0 && !ReferenceEquals(Bgad.InflateIfZlib(d), d);

    // Encodes <plain> the same way as the original record at <abs> (mode, key, nonce, compression, inner zlib).
    public static byte[] Encode(IndexSet set, ulong abs, byte[] plain, out string err)
    {
        err = null;
        var orig = Bgad.RawRecord(set, abs);
        var h = Header.Parse(orig);
        var (origDec, e) = Bgad.ReadEntry(set, abs);
        if (origDec == null) { err = "original not decodable: " + e; return null; }
        bool inner = IsZlib(origDec);
        var content = inner ? Zlib(plain) : plain;
        var body = h.Compression == 1 ? Zlib(content) : content;
        // decompressedSize: mimic the original's meaning
        uint decomp = h.DecompressedSize == (uint)origDec.Length ? (uint)content.Length
                    : inner && h.DecompressedSize == (uint)Bgad.InflateIfZlib(origDec).Length ? (uint)plain.Length
                    : (uint)content.Length;

        if (h.Mode != 3) return Bgad.EncodeSimpleRecord(orig, body, decomp);

        if (!h.HasNonce) { err = "mode 3 without nonce"; return null; }
        var stored = orig.AsSpan(24 + h.NameLength + h.PayloadSize, 8).ToArray();
        var nonce = Crypto.Xor(stored, Crypto.NonceMaskRecord);
        var origPayload = orig.AsSpan(24 + h.NameLength, h.PayloadSize).ToArray();
        byte[] key = null;
        foreach (var k in new[] { set.Key }.Concat(Crypto.Keys).Where(k => k != null).Distinct())
        {
            var dec = Crypto.ChaCha(origPayload, k, nonce);
            if (h.Compression == 1) { if (dec.Length < 2 || dec[0] != 0x78) continue; dec = Bgad.InflateIfZlib(dec); }
            if (dec.AsSpan().SequenceEqual(origDec)) { key = k; break; }
        }
        if (key == null) { err = "record key not identified"; return null; }
        var payload = Crypto.ChaCha(body, key, nonce);
        var rec = new byte[24 + h.NameLength + payload.Length + 8];
        orig.AsSpan(0, 24 + h.NameLength).CopyTo(rec);
        BitConverter.TryWriteBytes(rec.AsSpan(16), (uint)(payload.Length + 8));
        BitConverter.TryWriteBytes(rec.AsSpan(20), decomp);
        payload.CopyTo(rec, 24 + h.NameLength);
        stored.CopyTo(rec, 24 + h.NameLength + payload.Length);
        return rec;
    }

    public static int Run(string baseContent, string outDir, string[] overrideDirs)
    {
        Directory.CreateDirectory(outDir);
        if (Path.GetFullPath(outDir).TrimEnd('\\').Equals(Path.GetFullPath(baseContent).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        { Console.Error.WriteLine("out dir must differ from base"); return 1; }
        var sets = Bgad.LoadAll(baseContent);
        int totalErr = 0;
        foreach (var set in sets)
        {
            // collect overrides for this set: name -> file (later dirs win)
            var ov = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var od in overrideDirs)
                foreach (var folder in new[] { set.BaseFolder, set.RestFolder }.Where(f => f != null))
                {
                    var root = Path.Combine(od, folder);
                    if (!Directory.Exists(root)) continue;
                    foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                        ov[Path.GetRelativePath(root, f).Replace('\\', '/')] = f;
                }
            if (ov.Count == 0) { Console.Error.WriteLine($"{set.IndexName}: no overrides"); continue; }

            bool toRest = set.Rest != null;
            var target = toRest ? set.Rest : set.Base;
            string srcTarget = Path.Combine(baseContent, target.Name), outTarget = Path.Combine(outDir, target.Name);
            string srcBase = Path.Combine(baseContent, set.Base.Name);
            string md5Old = Bgad.TrailerValue(set, "md5");
            bool md5Concat = toRest && md5Old != null && Bgad.Md5Of(srcBase, srcTarget) == md5Old;
            bool md5Single = !toRest && md5Old != null && Bgad.Md5Of(srcTarget) == md5Old;
            Console.Error.WriteLine($"{set.IndexName}: {ov.Count} overrides -> {target.Name} (md5 concat={md5Concat} single={md5Single})");

            if (File.Exists(outTarget)) File.Delete(outTarget);
            File.Copy(srcTarget, outTarget);
            long len = new FileInfo(outTarget).Length;
            long baseOffset = toRest ? set.Base.Size : 0;
            int ok = 0, missing = 0, fail = 0;
            var written = new List<(string name, string file)>();
            // Fonts: some engine paths reach the font record without the index, so the original record is
            // overwritten in place (same record size, font data zero-padded) instead of appended.
            var inPlaceDone = new HashSet<ulong>();
            foreach (var (name, file) in ov.Where(k => System.Text.RegularExpressions.Regex.IsMatch(k.Key, @"(?i)\.(ttf|otf)$")).ToList())
            {
                if (!set.Names.TryGetValue(name, out var abs0)) continue;
                var orig = Bgad.RawRecord(set, abs0); var oh = Header.Parse(orig);
                var plain = File.ReadAllBytes(file);
                bool inBaseOfTarget = toRest ? abs0 >= (ulong)set.Base.Size : true;
                if (oh.Compression != 0 || plain.Length > oh.DecompressedSize || !inBaseOfTarget) continue;
                if (inPlaceDone.Add(abs0))
                {
                    var padded = new byte[oh.DecompressedSize]; plain.CopyTo(padded, 0);
                    var rec = Encode(set, abs0, padded, out var err);
                    if (rec == null || rec.Length != orig.Length) { Console.Error.WriteLine($"  in-place font {name}: {err ?? "size mismatch"}"); continue; }
                    long pos = (long)(abs0 - (ulong)baseOffset);
                    using (var w = new FileStream(outTarget, FileMode.Open, FileAccess.Write)) { w.Position = pos; w.Write(rec); }
                    Console.Error.WriteLine($"  font in place: {name} ({plain.Length} of {oh.DecompressedSize} bytes)");
                }
                ov.Remove(name); written.Add((name, file)); ok++;
            }
            using (var fs = new FileStream(outTarget, FileMode.Append, FileAccess.Write, FileShare.None, 1 << 20))
            {
                foreach (var (name, file) in ov.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    int idx = set.NameList.IndexOf(name);
                    if (idx < 0 || !set.Names.TryGetValue(name, out var abs)) { missing++; if (missing <= 5) Console.Error.WriteLine($"  not in index: {name}"); continue; }
                    var rec = Encode(set, abs, File.ReadAllBytes(file), out var err);
                    if (rec == null) { fail++; if (fail <= 10) Console.Error.WriteLine($"  FAIL {name}: {err}"); continue; }
                    ulong newAbs = (ulong)(baseOffset + len);
                    fs.Write(rec); len += rec.Length;
                    set.Entries.Add(newAbs);
                    set.NameEntry[idx] = (uint)(set.Entries.Count - 1);
                    written.Add((name, file)); ok++;
                }
            }
            string md5New = md5Concat ? Bgad.Md5Of(srcBase, outTarget) : md5Single ? Bgad.Md5Of(outTarget) : null;
            long sizeVal = toRest ? set.Base.Size + len : len + (set.Rest?.Size ?? 0);
            File.WriteAllBytes(Path.Combine(outDir, set.IndexName), Bgad.BuildIndex(set, sizeVal, md5New));
            Console.Error.WriteLine($"  written {ok}, not in index {missing}, failed {fail}; {target.Name} {target.Size} -> {len} bytes");
            totalErr += fail;

            // verify a sample by reading back through a fresh load of out + base
            var verifyDir = Path.Combine(outDir, ".verify");
            if (Directory.Exists(verifyDir)) Directory.Delete(verifyDir, true);
            Directory.CreateDirectory(verifyDir);
            foreach (var f in new[] { set.IndexName, set.Base.Name, set.Rest?.Name }.Where(x => x != null))
            {
                var src = File.Exists(Path.Combine(outDir, f)) ? Path.Combine(outDir, f) : Path.Combine(baseContent, f);
                CreateHardLink(Path.Combine(verifyDir, f), src);
            }
            var vsets = Bgad.LoadAll(verifyDir);
            var vs = vsets.First(s => s.IndexName == set.IndexName);
            int vok = 0, vbad = 0;
            foreach (var (name, file) in written.Where((_, i) => i % Math.Max(1, written.Count / 200) == 0))
            {
                var (d, _) = Bgad.ReadEntry(vs, vs.Names[name]);
                var got = d == null ? null : Bgad.InflateIfZlib(d);
                var want = File.ReadAllBytes(file);
                if (got != null && got.Length >= want.Length && got.AsSpan(0, want.Length).SequenceEqual(want) && got.AsSpan(want.Length).IndexOfAnyExcept((byte)0) < 0) vok++; else { vbad++; if (vbad <= 5) Console.Error.WriteLine($"  VERIFY FAIL {name}"); }
            }
            foreach (var s2 in vsets) { s2.Base?.Fs?.Dispose(); s2.Rest?.Fs?.Dispose(); }
            Directory.Delete(verifyDir, true);
            Console.Error.WriteLine($"  verify sample: {vok} ok, {vbad} bad");
            totalErr += vbad;
        }
        foreach (var s in sets) { s.Base?.Fs?.Dispose(); s.Rest?.Fs?.Dispose(); }
        return totalErr == 0 ? 0 : 2;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    static extern bool CreateHardLinkW(string newName, string existing, IntPtr sa);
    static void CreateHardLink(string link, string target) { if (!CreateHardLinkW(link, target, IntPtr.Zero)) File.Copy(target, link); }
}
