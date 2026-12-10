// BgadTool - lists and extracts files from KHUX/Dark Road BGAD containers
// (format reverse-engineered from the Cross Road player's worker code).
//
// Usage:
//   BgadTool list    <ContentDir> [outFile]
//   BgadTool extract <ContentDir> <outDir> [regex] [--raw]   (default inflates zlib-wrapped payloads)
//
// Paths are reported the same way Cross Road expects override files:
//   main/<path>, patch/<path>, extra_mp4/<path>, misc_mp4/<path>
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

static class Crypto
{
    public static readonly byte[] NonceMaskRecord = { 98, 192, 217, 73, 155, 21, 131, 114 };
    public static readonly byte[] NonceMaskIndex = { 234, 116, 53, 10, 15, 52, 219, 196 };
    public static readonly byte[][] Keys =
    {
        Convert.FromHexString("5ca56c5827fa15cf1ece2a37180953b801debfd0a71dd6aa6dd1d4f414a5fbc4"), // apk
        Convert.FromHexString("3c8499bf7eee43bd1b4dde853725a110f0914c76c167be9d3c902cbee790b03e"), // download
    };

    static uint Rotl(uint v, int c) => (v << c) | (v >> (32 - c));

    // ChaCha with 8 rounds, 64-bit counter starting at 0, 8-byte nonce.
    public static byte[] ChaCha(ReadOnlySpan<byte> data, byte[] key, ReadOnlySpan<byte> nonce)
    {
        var o = new uint[16];
        o[0] = 1634760805; o[1] = 857760878; o[2] = 2036477234; o[3] = 1797285236;
        for (int i = 0; i < 8; i++) o[4 + i] = BitConverter.ToUInt32(key, i * 4);
        o[14] = BitConverter.ToUInt32(nonce.Slice(0, 4));
        o[15] = BitConverter.ToUInt32(nonce.Slice(4, 4));
        var s = new uint[16];
        var block = new byte[64];
        var outp = new byte[data.Length];
        ulong counter = 0;
        for (int pos = 0; pos < data.Length; pos += 64)
        {
            o[12] = (uint)counter; o[13] = (uint)(counter >> 32);
            Array.Copy(o, s, 16);
            for (int r = 0; r < 4; r++)
            {
                QR(s, 0, 4, 8, 12); QR(s, 1, 5, 9, 13); QR(s, 2, 6, 10, 14); QR(s, 3, 7, 11, 15);
                QR(s, 0, 5, 10, 15); QR(s, 1, 6, 11, 12); QR(s, 2, 7, 8, 13); QR(s, 3, 4, 9, 14);
            }
            for (int i = 0; i < 16; i++) BitConverter.TryWriteBytes(block.AsSpan(i * 4), s[i] + o[i]);
            int n = Math.Min(64, data.Length - pos);
            for (int i = 0; i < n; i++) outp[pos + i] = (byte)(data[pos + i] ^ block[i]);
            counter++;
        }
        return outp;
    }

    static void QR(uint[] s, int a, int b, int c, int d)
    {
        s[a] += s[b]; s[d] = Rotl(s[d] ^ s[a], 16);
        s[c] += s[d]; s[b] = Rotl(s[b] ^ s[c], 12);
        s[a] += s[b]; s[d] = Rotl(s[d] ^ s[a], 8);
        s[c] += s[d]; s[b] = Rotl(s[b] ^ s[c], 7);
    }

    const uint A = 1664525, C = 1013904223;

    public static byte[] Lcg(ReadOnlySpan<byte> data, uint seed, int mode)
    {
        var n = new byte[data.Length];
        uint r = seed;
        if (mode == 1)
        {
            for (int t = 0; t < data.Length; t++) { r = A * r + C; n[t] = (byte)(data[t] ^ (r & 255)); }
            return n;
        }
        if (mode == 2)
        {
            int i = 0;
            for (; i + 4 <= data.Length; i += 4)
            {
                r = A * r + C;
                n[i] = (byte)(data[i] ^ r); n[i + 1] = (byte)(data[i + 1] ^ (r >> 8));
                n[i + 2] = (byte)(data[i + 2] ^ (r >> 16)); n[i + 3] = (byte)(data[i + 3] ^ (r >> 24));
            }
            if (i < data.Length)
            {
                r = A * r + C;
                for (int t = 0; i < data.Length; i++, t++) n[i] = (byte)(data[i] ^ (r >> (t * 8)));
            }
            return n;
        }
        return data.ToArray();
    }

    public static byte[] Xor(ReadOnlySpan<byte> a, byte[] b)
    {
        var r = new byte[a.Length];
        for (int i = 0; i < a.Length; i++) r[i] = (byte)(a[i] ^ b[i]);
        return r;
    }
}

class Header
{
    public int Version, Flags, NameLength, Mode, Compression;
    public uint DataSize, DecompressedSize;
    public bool HasNonce => Mode == 3 && (Flags & 4) != 0;
    public int PayloadSize => (int)(HasNonce ? DataSize - 8 : DataSize);
    public long Total => 24 + NameLength + DataSize;

    public static Header Parse(ReadOnlySpan<byte> b)
    {
        if (b.Length < 24 || b[0] != 'B' || b[1] != 'G' || b[2] != 'A' || b[3] != 'D') return null;
        var h = new Header
        {
            Version = BitConverter.ToUInt16(b.Slice(4)),
            Flags = BitConverter.ToUInt16(b.Slice(6)),
            NameLength = BitConverter.ToUInt16(b.Slice(10)),
            Mode = BitConverter.ToUInt16(b.Slice(12)),
            Compression = BitConverter.ToUInt16(b.Slice(14)),
            DataSize = BitConverter.ToUInt32(b.Slice(16)),
            DecompressedSize = BitConverter.ToUInt32(b.Slice(20)),
        };
        return h.Version is 1 or 2 ? h : null;
    }
}

class Container
{
    public string Name; public FileStream Fs; public long Size;
    public byte[] Read(long off, int len)
    {
        var buf = new byte[len];
        lock (Fs) { Fs.Position = off; Fs.ReadExactly(buf); }
        return buf;
    }
}

class IndexSet
{
    public string IndexName, Folder;
    public Container Base, Rest;
    public string BaseFolder, RestFolder;
    public Dictionary<string, ulong> Names = new();
    public byte[] Key;
    // raw structures for rebuilding the index
    public string IndexPath;
    public byte[] FileBytes;          // whole index file
    public Header Outer;
    public byte[] OuterKey, OuterNonce;
    public byte[] Bgi;                // decrypted BGI (magic..trailer)
    public byte[] BgiKey;
    public List<ulong> Entries = new();
    public List<uint> NameEntry = new();
    public List<string> NameList = new();
}

static class Bgad
{
    static readonly byte[] BgiMagic = { 137, (byte)'B', (byte)'G', (byte)'I' };

    public static string FolderFor(string file)
    {
        var t = file.ToLowerInvariant();
        if (t.EndsWith(".obb")) return t.StartsWith("patch.") ? "patch" : "main";
        return t.Replace('.', '_');
    }

    // Decodes the payload of a record (no decompression).
    public static byte[] DecodePayload(byte[] payload, Header h, byte[] nonce, byte[] key) => h.Mode switch
    {
        0 => payload,
        1 or 2 => Crypto.Lcg(payload, (uint)h.NameLength, h.Mode),
        3 => key != null && nonce != null ? Crypto.ChaCha(payload, key, nonce) : null,
        _ => null,
    };

    public static IndexSet TryLoadIndex(string path, Dictionary<string, Container> files)
    {
        var data = File.ReadAllBytes(path);
        var h = Header.Parse(data);
        if (h == null || h.Compression != 0) return null;
        int n = 24 + h.NameLength;
        var payload = data.AsSpan(n, h.PayloadSize).ToArray();
        byte[] nonce = h.HasNonce ? Crypto.Xor(data.AsSpan(n + h.PayloadSize, 8), Crypto.NonceMaskRecord) : null;
        foreach (var key in h.Mode == 3 ? Crypto.Keys : new byte[][] { null })
        {
            var bgi = DecodePayload(payload, h, nonce, key);
            if (bgi == null || bgi.Length < 20 || !bgi.AsSpan(0, 4).SequenceEqual(BgiMagic)) continue;
            if (BitConverter.ToUInt32(bgi, 4) != 3) continue;
            bool enc = (BitConverter.ToUInt32(bgi, 8) & 1) == 1;
            foreach (var bkey in enc ? Crypto.Keys : new byte[][] { null })
            {
                var body = bgi.AsSpan(12, bgi.Length - 20);
                byte[] s = enc
                    ? Crypto.ChaCha(body, bkey, Crypto.Xor(bgi.AsSpan(bgi.Length - 8), Crypto.NonceMaskIndex))
                    : body.ToArray();
                uint c = BitConverter.ToUInt32(s, 0), l = BitConverter.ToUInt32(s, 4);
                if (c == 0 || l == 0) continue;
                long u = 8 + c * 8L, d = u + l * 4L, f = d + l * 4L;
                if (f > s.Length) continue;
                var entries = new ulong[c];
                for (int e = 0; e < c; e++) entries[e] = BitConverter.ToUInt64(s, 8 + e * 8);
                var set = new IndexSet
                {
                    IndexName = Path.GetFileName(path), Key = key ?? bkey, IndexPath = path, FileBytes = data,
                    Outer = h, OuterKey = key, OuterNonce = nonce, Bgi = bgi, BgiKey = bkey,
                };
                set.Entries.AddRange(entries);
                if (Environment.GetEnvironmentVariable("BGAD_DUMP") == "1")
                {
                    Console.Error.WriteLine($"DUMP {set.IndexName}: outer mode={h.Mode} flags={h.Flags} ver={h.Version} nameLen={h.NameLength} bgiFlags={BitConverter.ToUInt32(bgi, 8)} bgiLen={bgi.Length} body={s.Length} c={c} l={l} stringsEnd={s.Length} f={f}");
                    for (int e = 0; e < Math.Min(l, 8); e++)
                        Console.Error.WriteLine($"  name#{e}: entryIdx={BitConverter.ToUInt32(s, (int)(u + e * 4))} off={BitConverter.ToUInt32(s, (int)(d + e * 4))}");
                    for (int e = 0; e < Math.Min(c, 4); e++) Console.Error.WriteLine($"  entry#{e}: {entries[e]}");
                }
                for (int e = 0; e < l; e++)
                {
                    long t = f + BitConverter.ToUInt32(s, (int)(d + e * 4));
                    if (t >= s.Length) continue;
                    long end = t; while (end < s.Length && s[end] != 0) end++;
                    var name = Encoding.UTF8.GetString(s, (int)t, (int)(end - t));
                    uint ei = BitConverter.ToUInt32(s, (int)(u + e * 4));
                    set.NameList.Add(name); set.NameEntry.Add(ei);
                    if (ei < c) set.Names[name] = entries[ei];
                }
                if (set.Names.Count > 0) return set;
            }
        }
        return null;
    }

    public static (byte[] data, string err) ReadEntry(IndexSet set, ulong absOffset)
    {
        var cont = absOffset >= (ulong)set.Base.Size ? set.Rest : set.Base;
        long off = (long)(absOffset >= (ulong)set.Base.Size ? absOffset - (ulong)set.Base.Size : absOffset);
        if (cont == null) return (null, "no rest container");
        var h = Header.Parse(cont.Read(off, 24));
        if (h == null) return (null, "bad header");
        long p = off + 24 + h.NameLength;
        var payload = cont.Read(p, h.PayloadSize);
        var nonce = h.HasNonce ? Crypto.Xor(cont.Read(p + h.PayloadSize, 8), Crypto.NonceMaskRecord) : null;
        var keys = h.Mode == 3 ? new[] { set.Key }.Concat(Crypto.Keys).Where(k => k != null).Distinct() : new byte[][] { null };
        foreach (var key in keys)
        {
            var dec = DecodePayload(payload, h, nonce, key);
            if (dec == null) continue;
            if (h.Compression == 1)
            {
                if (dec.Length < 2 || dec[0] != 0x78) continue;
                try
                {
                    using var ms = new MemoryStream(dec);
                    using var z = new ZLibStream(ms, CompressionMode.Decompress);
                    using var outMs = new MemoryStream();
                    z.CopyTo(outMs);
                    return (outMs.ToArray(), null);
                }
                catch { continue; }
            }
            if (h.Mode != 3 || LooksPlausible(dec)) return (dec, null);
        }
        // Fall back to the index key when no plausibility check matched (e.g. TTF fonts).
        if (h.Mode == 3 && set.Key != null)
        {
            var dec = DecodePayload(payload, h, nonce, set.Key);
            if (dec != null) return (dec, null);
        }
        return (null, $"could not decode (mode {h.Mode}, compression {h.Compression})");
    }

    // Many payloads are additionally zlib-wrapped; the game inflates them transparently.
    public static byte[] InflateIfZlib(byte[] d)
    {
        if (d.Length < 6 || d[0] != 0x78 || (d[0] * 256 + d[1]) % 31 != 0) return d;
        try
        {
            using var ms = new MemoryStream(d);
            using var z = new ZLibStream(ms, CompressionMode.Decompress);
            using var o = new MemoryStream();
            z.CopyTo(o);
            return o.ToArray();
        }
        catch { return d; }
    }

    static bool LooksPlausible(byte[] e)
    {
        if (e.Length < 2) return true;
        if (e[0] == 0x78 && (e[1] is 1 or 94 or 156 or 218)) return true;
        if (e[0] == 137 && e[1] == 80) return true;
        if (e[0] == 82 && e[1] == 73) return true;
        if (e[0] == 137 && e[1] == 'B') return true; // BTF etc.
        int printable = 0; for (int i = 0; i < Math.Min(8, e.Length); i++) if (e[i] >= 32 && e[i] < 127) printable++;
        if (printable >= Math.Min(6, e.Length)) return true;
        // non-ASCII text (e.g. Japanese): valid UTF-8 without control characters
        if (e.Length >= 3 && e[0] >= 0xC2)
        {
            try
            {
                var s = new UTF8Encoding(false, true).GetString(e);
                return s.All(c => c >= ' ' || c is '\n' or '\r' or '\t');
            }
            catch { }
        }
        return false;
    }

    public static List<IndexSet> LoadAll(string contentDir)
    {
        var files = new Dictionary<string, Container>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in Directory.GetFiles(contentDir))
        {
            var fi = new FileInfo(f);
            files[fi.Name] = new Container { Name = fi.Name, Fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16), Size = fi.Length };
        }
        var sets = new List<IndexSet>();
        foreach (var name in files.Keys.ToList())
        {
            var set = TryLoadIndex(Path.Combine(contentDir, name), files);
            if (set == null) continue;
            var stem = Path.GetFileNameWithoutExtension(name);
            bool aliud = stem == "aliud";
            string Find(string suffix, string obbPrefix)
            {
                var n = $"{stem}.mp4{suffix}";
                if (files.ContainsKey(n)) return n;
                if (!aliud) return null;
                return files.Keys.FirstOrDefault(k => k.StartsWith(obbPrefix, StringComparison.OrdinalIgnoreCase) && k.EndsWith(".obb", StringComparison.OrdinalIgnoreCase));
            }
            var b = Find("", "main."); if (b == null) continue;
            var r = Find(".1", "patch.");
            set.Base = files[b]; set.BaseFolder = FolderFor(b);
            if (r != null) { set.Rest = files[r]; set.RestFolder = FolderFor(r); }
            sets.Add(set);
        }
        return sets;
    }

    public static string FolderOf(IndexSet s, ulong abs) => abs >= (ulong)s.Base.Size ? s.RestFolder : s.BaseFolder;

    // Raw record bytes (header + name + data) at an absolute index offset.
    public static byte[] RawRecord(IndexSet set, ulong abs)
    {
        var cont = abs >= (ulong)set.Base.Size ? set.Rest : set.Base;
        long off = (long)(abs >= (ulong)set.Base.Size ? abs - (ulong)set.Base.Size : abs);
        var h = Header.Parse(cont.Read(off, 24));
        return cont.Read(off, (int)h.Total);
    }

    static byte[] Zlib(byte[] d)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal)) z.Write(d);
        return ms.ToArray();
    }

    // Re-encodes a simple record (mode 0/1/2) with new payload, keeping its name.
    public static byte[] EncodeSimpleRecord(byte[] original, byte[] plainPayload, uint decompressedSize)
    {
        var h = Header.Parse(original);
        if (h.Mode == 3) throw new InvalidOperationException("mode 3 not supported here");
        var nameCipher = original.AsSpan(24, h.NameLength).ToArray();
        var plainName = h.Mode == 0 ? nameCipher : Crypto.Lcg(nameCipher, h.DataSize, h.Mode);
        uint newSize = (uint)plainPayload.Length;
        var newName = h.Mode == 0 ? plainName : Crypto.Lcg(plainName, newSize, h.Mode);
        var payload = h.Mode == 0 ? plainPayload : Crypto.Lcg(plainPayload, (uint)h.NameLength, h.Mode);
        var r = new byte[24 + newName.Length + payload.Length];
        original.AsSpan(0, 24).CopyTo(r);
        BitConverter.TryWriteBytes(r.AsSpan(16), newSize);
        BitConverter.TryWriteBytes(r.AsSpan(20), decompressedSize);
        newName.CopyTo(r, 24); payload.CopyTo(r, 24 + newName.Length);
        return r;
    }

    public static string DecodeName(byte[] rec)
    {
        var h = Header.Parse(rec);
        var nc = rec.AsSpan(24, h.NameLength).ToArray();
        return Encoding.ASCII.GetString(h.Mode is 1 or 2 ? Crypto.Lcg(nc, h.DataSize, h.Mode) : nc);
    }

    public static byte[] DecodeSimplePayload(byte[] rec)
    {
        var h = Header.Parse(rec);
        var p = rec.AsSpan(24 + h.NameLength, (int)h.DataSize).ToArray();
        return h.Mode is 1 or 2 ? Crypto.Lcg(p, (uint)h.NameLength, h.Mode) : p;
    }

    // Builds a new index file from the (modified) entry/name lists.
    public static byte[] BuildIndex(IndexSet set, long newBaseRestSize, string newMd5)
    {
        int c = set.Entries.Count, l = set.NameList.Count;
        var strings = new MemoryStream();
        var offs = new uint[l];
        for (int i = 0; i < l; i++) { offs[i] = (uint)strings.Length; var b = Encoding.UTF8.GetBytes(set.NameList[i]); strings.Write(b); strings.WriteByte(0); }
        var body = new byte[8 + c * 8 + l * 8 + strings.Length];
        BitConverter.TryWriteBytes(body.AsSpan(0), (uint)c);
        BitConverter.TryWriteBytes(body.AsSpan(4), (uint)l);
        for (int i = 0; i < c; i++) BitConverter.TryWriteBytes(body.AsSpan(8 + i * 8), set.Entries[i]);
        int u = 8 + c * 8, d = u + l * 4, f = d + l * 4;
        for (int i = 0; i < l; i++) { BitConverter.TryWriteBytes(body.AsSpan(u + i * 4), set.NameEntry[i]); BitConverter.TryWriteBytes(body.AsSpan(d + i * 4), offs[i]); }
        strings.ToArray().CopyTo(body, f);

        var bgi = set.Bgi;
        bool enc = (BitConverter.ToUInt32(bgi, 8) & 1) == 1;
        var trailer = bgi.AsSpan(bgi.Length - 8).ToArray();
        var encBody = enc ? Crypto.ChaCha(body, set.BgiKey, Crypto.Xor(trailer, Crypto.NonceMaskIndex)) : body;
        var newBgi = new byte[12 + encBody.Length + 8];
        bgi.AsSpan(0, 12).CopyTo(newBgi); encBody.CopyTo(newBgi, 12); trailer.CopyTo(newBgi, newBgi.Length - 8);

        var h = set.Outer;
        var file = set.FileBytes;
        var first = file.AsSpan(0, (int)h.Total).ToArray();
        byte[] outRec;
        if (h.Mode == 3)
        {
            if (!h.HasNonce || set.OuterKey == null) throw new InvalidOperationException("outer mode 3 without nonce/key");
            var stored = first.AsSpan(24 + h.NameLength + h.PayloadSize, 8).ToArray();
            var pl = Crypto.ChaCha(newBgi, set.OuterKey, set.OuterNonce);
            outRec = new byte[24 + h.NameLength + pl.Length + 8];
            first.AsSpan(0, 24 + h.NameLength).CopyTo(outRec);
            BitConverter.TryWriteBytes(outRec.AsSpan(16), (uint)(pl.Length + 8));
            BitConverter.TryWriteBytes(outRec.AsSpan(20), (uint)newBgi.Length);
            pl.CopyTo(outRec, 24 + h.NameLength);
            stored.CopyTo(outRec, 24 + h.NameLength + pl.Length);
        }
        else outRec = EncodeSimpleRecord(first, newBgi, (uint)newBgi.Length);

        var res = new MemoryStream();
        res.Write(outRec);
        // trailing metadata records (md5 / size)
        long p = h.Total;
        while (p + 24 <= file.Length)
        {
            var th = Header.Parse(file.AsSpan((int)p));
            if (th == null) { res.Write(file.AsSpan((int)p)); break; }
            var rec = file.AsSpan((int)p, (int)th.Total).ToArray();
            var name = DecodeName(rec);
            string val = name == "size" ? newBaseRestSize.ToString() : name == "md5" && newMd5 != null ? newMd5 : null;
            if (val != null && th.Mode != 3 && th.Compression == 2)
            {
                var txt = Encoding.ASCII.GetBytes(val);
                res.Write(EncodeSimpleRecord(rec, Zlib(txt), (uint)txt.Length));
            }
            else res.Write(rec);
            p += th.Total;
        }
        return res.ToArray();
    }

    public static string TrailerValue(IndexSet set, string key)
    {
        var file = set.FileBytes; long p = set.Outer.Total;
        while (p + 24 <= file.Length)
        {
            var th = Header.Parse(file.AsSpan((int)p)); if (th == null) break;
            var rec = file.AsSpan((int)p, (int)th.Total).ToArray();
            if (DecodeName(rec) == key)
            {
                var pl = DecodeSimplePayload(rec);
                return Encoding.ASCII.GetString(th.Compression == 2 ? InflateIfZlib(pl) : pl);
            }
            p += th.Total;
        }
        return null;
    }

    public static string Md5Of(params string[] files)
    {
        using var md5 = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.MD5);
        var buf = new byte[1 << 22];
        foreach (var f in files)
        {
            using var fs = File.OpenRead(f); int n;
            while ((n = fs.Read(buf)) > 0) md5.AppendData(buf, 0, n);
        }
        return Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant();
    }
}

static class Program
{
    static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "cmap")
        {
            // cmap <font> <text>: prints whether each character has a glyph (format 4/12 subtables)
            var b = File.ReadAllBytes(args[1]);
            int U16(int o) => (b[o] << 8) | b[o + 1];
            uint U32(int o) => (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);
            int baseOff = Encoding.ASCII.GetString(b, 0, 4) == "ttcf" ? (int)U32(12) : 0;
            int n = U16(baseOff + 4), cmap = -1;
            for (int i = 0; i < n; i++) { int r = baseOff + 12 + 16 * i; if (Encoding.ASCII.GetString(b, r, 4) == "cmap") cmap = (int)U32(r + 8); }
            int nt = U16(cmap + 2), best = -1;
            for (int t = 0; t < nt; t++) { int pid = U16(cmap + 4 + 8 * t), eid = U16(cmap + 6 + 8 * t); int off = cmap + (int)U32(cmap + 8 + 8 * t); int fmt = U16(off); if ((pid == 3 || pid == 0) && (fmt == 4 || fmt == 12)) { if (best < 0 || fmt == 12) best = off; } }
            int Glyph(int cp)
            {
                int o = best, fmt = U16(o);
                if (fmt == 12) { uint ng = U32(o + 12); for (int i = 0; i < ng; i++) { int g = o + 16 + 12 * i; uint s = U32(g), e = U32(g + 4), sg = U32(g + 8); if (cp >= s && cp <= e) return (int)(sg + cp - s); } return 0; }
                int segX2 = U16(o + 6); int ends = o + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                for (int i = 0; i < segX2 / 2; i++) { int end = U16(ends + 2 * i), st = U16(starts + 2 * i); if (cp >= st && cp <= end) { int d = (short)U16(deltas + 2 * i), ro = U16(ranges + 2 * i); if (ro == 0) return (cp + d) & 0xFFFF; int gi = U16(ranges + 2 * i + ro + 2 * (cp - st)); return gi == 0 ? 0 : (gi + d) & 0xFFFF; } }
                return 0;
            }
            var sb = new StringBuilder();
            foreach (var r in args[2].EnumerateRunes()) sb.Append(Glyph(r.Value) > 0 ? r.ToString() : "_");
            Console.OutputEncoding = Encoding.UTF8; Console.WriteLine(sb.ToString());
            return 0;
        }
        if (args.Length < 2) { Console.Error.WriteLine("usage: list <ContentDir> [out] | extract <ContentDir> <outDir> [regex] | merge ... | tr-export | tr-build | tr-stats"); return 1; }
        if (args[0] == "tr-export") return Tr.Export(args[1], args[2]);
        if (args[0] == "tr-build") { Tr.AsciiUmlauts = args.Contains("--ascii"); return Tr.Build(args[1], args[2], args[3]); }
        if (args[0] == "tr-stats") return Tr.Stats(args[1]);
        if (args[0] == "tr-fill") return Tr.Fill(args[1], args[2]);
        if (args[0] == "tr-lang") return Tr.FromLang(args[1], args[2], args[3]);
        if (args[0] == "tr-show") return Tr.Show(args[1], args[2], args.Contains("--todo"));
        if (args[0] == "tr-import") return Tr.Import(args[1], args[2], args[3]);
        if (args[0] == "replace") return Patch.Replace(args[1], args[2], args[3], args.Skip(4).ToArray());
        if (args[0] == "bake") return Bake.Run(args[1], args[2], args.Skip(3).ToArray());
        var sets = Bgad.LoadAll(args[1]);
        foreach (var s in sets)
            Console.Error.WriteLine($"index {s.IndexName}: {s.Names.Count} names -> {s.Base.Name}{(s.Rest != null ? " + " + s.Rest.Name : "")}");

        if (args[0] == "merge")
        {
            // merge <BaseContent> <DonorContent> <OutContent> <namesFile>
            // Takes the named aliud entries from the donor (e.g. JP) and adds/replaces them in the
            // base (e.g. EN): records are appended to a fresh copy of the base patch OBB, and a new
            // aliud.png index (incl. md5/size trailer) is written. Base files are never modified.
            var donorSets = Bgad.LoadAll(args[2]);
            var outDir = args[3];
            var names = File.ReadAllLines(args[4]).Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith("#")).Distinct().ToList();
            var b = sets.First(s => s.IndexName == "aliud.png");
            var dn = donorSets.First(s => s.IndexName == "aliud.png");
            if (b.Rest == null) { Console.Error.WriteLine("base has no patch container"); return 1; }

            string outPatch = Path.Combine(outDir, b.Rest.Name), outIndex = Path.Combine(outDir, "aliud.png");
            string basePatch = Path.Combine(args[1], b.Rest.Name), baseMain = Path.Combine(args[1], b.Base.Name);
            if (Path.GetFullPath(outPatch).Equals(Path.GetFullPath(basePatch), StringComparison.OrdinalIgnoreCase)) { Console.Error.WriteLine("out dir must differ from base"); return 1; }

            // verify md5 trailer hypothesis on the base
            string md5Old = Bgad.TrailerValue(b, "md5"), sizeOld = Bgad.TrailerValue(b, "size");
            Console.Error.WriteLine($"base trailer: md5={md5Old} size={sizeOld} (main+patch={b.Base.Size + b.Rest.Size})");
            bool md5IsConcat = md5Old != null && Bgad.Md5Of(baseMain, basePatch) == md5Old;
            Console.Error.WriteLine($"md5 == md5(main+patch): {md5IsConcat}");

            // break hardlinks before writing
            foreach (var p in new[] { outPatch, outIndex }) if (File.Exists(p)) File.Delete(p);
            File.Copy(basePatch, outPatch);
            long restSize = b.Rest.Size;
            var newEntryFor = new Dictionary<ulong, uint>();
            int added = 0, replaced = 0;
            using (var fs = new FileStream(outPatch, FileMode.Append, FileAccess.Write))
            {
                foreach (var name in names)
                {
                    if (!dn.Names.TryGetValue(name, out var dabs)) { Console.Error.WriteLine($"MISSING in donor: {name}"); continue; }
                    if (!newEntryFor.TryGetValue(dabs, out var ei))
                    {
                        var raw = Bgad.RawRecord(dn, dabs);
                        // sanity: record must decode with the base keys
                        var tmp = new IndexSet { Base = new Container { Size = long.MaxValue }, Key = b.Key };
                        ulong newAbs = (ulong)(b.Base.Size + restSize);
                        fs.Write(raw); restSize += raw.Length;
                        b.Entries.Add(newAbs); ei = (uint)(b.Entries.Count - 1); newEntryFor[dabs] = ei;
                    }
                    int idx = b.NameList.IndexOf(name);
                    if (idx >= 0) { b.NameEntry[idx] = ei; replaced++; } else { b.NameList.Add(name); b.NameEntry.Add(ei); added++; }
                }
            }
            string md5New = md5IsConcat ? Bgad.Md5Of(baseMain, outPatch) : null;
            var idxBytes = Bgad.BuildIndex(b, b.Base.Size + restSize, md5New);
            File.WriteAllBytes(outIndex, idxBytes);
            Console.Error.WriteLine($"merged: {added} added, {replaced} replaced; patch {b.Rest.Size} -> {restSize} bytes; new md5={md5New ?? "(unchanged)"}");

            // verify: reload output and read every merged name back
            var verifyFiles = Directory.GetFiles(outDir).ToList();
            var vsets = Bgad.LoadAll(outDir).First(s => s.IndexName == "aliud.png");
            int vok = 0;
            foreach (var name in names)
            {
                if (!vsets.Names.TryGetValue(name, out var va)) { Console.Error.WriteLine($"VERIFY missing {name}"); continue; }
                var (got, err) = Bgad.ReadEntry(vsets, va);
                var (exp, _) = Bgad.ReadEntry(dn, dn.Names[name]);
                if (got != null && exp != null && got.AsSpan().SequenceEqual(exp)) vok++; else Console.Error.WriteLine($"VERIFY mismatch {name}: {err}");
            }
            Console.Error.WriteLine($"verify: {vok}/{names.Count} OK, index names {vsets.Names.Count} (base {sets.First(s => s.IndexName == "aliud.png").Names.Count})");
            return 0;
        }
        if (args[0] == "who")
        {
            // who <Content> <regex>: shows index name -> entry index, abs offset, embedded record name, header
            var rx = new System.Text.RegularExpressions.Regex(args[2]);
            foreach (var s in sets)
                for (int i = 0; i < s.NameList.Count; i++)
                {
                    if (!rx.IsMatch(s.NameList[i])) continue;
                    uint ei = s.NameEntry[i]; ulong abs = ei < s.Entries.Count ? s.Entries[(int)ei] : 0;
                    var rec = Bgad.RawRecord(s, abs); var h = Header.Parse(rec);
                    string rn = h.Mode == 3 ? "(enc)" : Bgad.DecodeName(rec);
                    Console.WriteLine($"{s.IndexName} #{i} {s.NameList[i]} -> e{ei} @{abs} mode={h.Mode} fl={h.Flags} cmp={h.Compression} size={h.DataSize}/{h.DecompressedSize} nameLen={h.NameLength} recName={rn}");
                }
            return 0;
        }
        if (args[0] == "grep" && args.Length >= 3)
        {
            // grep <Content> <text>: decodes every entry and prints the names of entries containing the UTF-8 text
            var needle = Encoding.UTF8.GetBytes(args[2]);
            foreach (var s in sets)
            {
                var byEntry = new Dictionary<uint, List<string>>();
                for (int i = 0; i < s.NameList.Count; i++) { if (!byEntry.TryGetValue(s.NameEntry[i], out var l)) byEntry[s.NameEntry[i]] = l = new(); l.Add(s.NameList[i]); }
                for (int e = 0; e < s.Entries.Count; e++)
                {
                    byte[] d;
                    try { (d, _) = Bgad.ReadEntry(s, s.Entries[e]); if (d == null) continue; d = Bgad.InflateIfZlib(d); } catch { continue; }
                    if (d.AsSpan().IndexOf(needle) >= 0)
                        Console.WriteLine($"{s.IndexName} e{e} {string.Join(",", byEntry.GetValueOrDefault((uint)e) ?? new())}");
                }
            }
            return 0;
        }
        if (args[0] == "fonts")
        {
            // fonts <Content>: decodes every entry >= 1 MB and reports TrueType/OpenType signatures
            foreach (var s in sets)
            {
                var byEntry = new Dictionary<uint, List<string>>();
                for (int i = 0; i < s.NameList.Count; i++) { if (!byEntry.TryGetValue(s.NameEntry[i], out var l)) byEntry[s.NameEntry[i]] = l = new(); l.Add(s.NameList[i]); }
                for (int e = 0; e < s.Entries.Count; e++)
                {
                    var abs = s.Entries[e];
                    var cont = abs >= (ulong)s.Base.Size ? s.Rest : s.Base; if (cont == null) continue;
                    long off = (long)(abs >= (ulong)s.Base.Size ? abs - (ulong)s.Base.Size : abs);
                    var h = Header.Parse(cont.Read(off, 24)); if (h == null || h.DecompressedSize < (args.Length > 2 ? long.Parse(args[2]) : 500_000)) continue;
                    var (d, _) = Bgad.ReadEntry(s, abs); if (d == null) continue;
                    d = Bgad.InflateIfZlib(d);
                    if (d.Length < 4) continue;
                    uint m = BitConverter.ToUInt32(d, 0);
                    if (m is 0x00000100 or 0x4F54544F or 0x66637474)
                        Console.WriteLine($"{s.IndexName} e{e} {d.Length} bytes names={string.Join(",", byEntry.GetValueOrDefault((uint)e) ?? new())}");
                }
            }
            return 0;
        }
        if (args[0] == "trailer")
        {
            foreach (var s in sets)
                Console.WriteLine($"{s.IndexName}: md5={Bgad.TrailerValue(s, "md5")} size={Bgad.TrailerValue(s, "size")} base={s.Base.Size} rest={s.Rest?.Size} entries={s.Entries.Count} names={s.NameList.Count}" +
                    (args.Contains("--md5") ? $" md5(base+rest)={Bgad.Md5Of(new[] { Path.Combine(args[1], s.Base.Name), s.Rest != null ? Path.Combine(args[1], s.Rest.Name) : null }.Where(x => x != null).ToArray())}" : ""));
            return 0;
        }
        if (args[0] == "order")
        {
            // prints names in index table order, to check sorting rules
            foreach (var s in sets) { var n = s.Names.Keys.ToList(); Console.WriteLine($"## {s.IndexName}"); foreach (var x in n.Take(15)) Console.WriteLine(x); Console.WriteLine($"ordinal-sorted: {n.SequenceEqual(n.OrderBy(q => q, StringComparer.Ordinal))}"); }
            return 0;
        }
        if (args[0] == "list")
        {
            var lines = sets.SelectMany(s => s.Names.Select(kv => $"{Bgad.FolderOf(s, kv.Value)}/{kv.Key}")).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (args.Length > 2) File.WriteAllLines(args[2], lines); else lines.ForEach(Console.WriteLine);
            Console.Error.WriteLine($"{lines.Count} paths");
            return 0;
        }
        if (args[0] == "extract")
        {
            var outDir = args[2];
            var rx = args.Length > 3 ? new Regex(args[3], RegexOptions.IgnoreCase) : null;
            bool raw = args.Contains("--raw");
            int ok = 0, fail = 0;
            foreach (var s in sets)
                foreach (var kv in s.Names)
                {
                    var rel = $"{Bgad.FolderOf(s, kv.Value)}/{kv.Key}";
                    if (rx != null && !rx.IsMatch(rel)) continue;
                    var (data, err) = Bgad.ReadEntry(s, kv.Value);
                    if (data == null) { fail++; Console.Error.WriteLine($"FAIL {rel}: {err}"); continue; }
                    var dst = Path.Combine(outDir, rel.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.WriteAllBytes(dst, raw ? data : Bgad.InflateIfZlib(data));
                    ok++;
                }
            Console.Error.WriteLine($"extracted {ok}, failed {fail}");
            return fail > 0 ? 2 : 0;
        }
        return 1;
    }
}
