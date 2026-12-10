// replace <ContentDir> <indexName> <newFile> <entryName> [entryName...]
// Writes a new, natively encoded record for <newFile> into the base container of <indexName>
// (e.g. misc.png -> misc.mp4) and points every given entry name at it. The container and index
// inside <ContentDir> are rewritten as fresh files (hardlinks to other versions are broken first).
static class Patch
{
    public static int Replace(string contentDir, string indexName, string newFile, string[] names)
    {
        var sets = Bgad.LoadAll(contentDir);
        var set = sets.FirstOrDefault(s => s.IndexName.Equals(indexName, StringComparison.OrdinalIgnoreCase));
        if (set == null) { Console.Error.WriteLine($"index {indexName} not found"); return 1; }
        if (!set.Names.TryGetValue(names[0], out var abs0)) { Console.Error.WriteLine($"{names[0]} not in {indexName}"); return 1; }
        if (abs0 >= (ulong)set.Base.Size) { Console.Error.WriteLine("entry lives in the rest container; not supported"); return 1; }

        var orig = Bgad.RawRecord(set, abs0);
        var h = Header.Parse(orig);
        Console.Error.WriteLine($"original record: mode={h.Mode} flags={h.Flags} compression={h.Compression} nameLen={h.NameLength} data={h.DataSize} decompressed={h.DecompressedSize} name={(h.Mode == 3 ? "(mode3)" : Bgad.DecodeName(orig))}");

        var plain = File.ReadAllBytes(newFile);
        byte[] body = plain;
        if (h.Compression == 1)
        {
            using var ms = new MemoryStream();
            using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal)) z.Write(plain);
            body = ms.ToArray();
        }

        byte[] rec;
        if (h.Mode == 3)
        {
            if (!h.HasNonce) { Console.Error.WriteLine("mode 3 without nonce not supported"); return 1; }
            var storedNonce = orig.AsSpan(24 + h.NameLength + h.PayloadSize, 8).ToArray();
            var nonce = Crypto.Xor(storedNonce, Crypto.NonceMaskRecord);
            // find the key that decodes the original to a TrueType font
            var origPayload = orig.AsSpan(24 + h.NameLength, h.PayloadSize).ToArray();
            byte[] key = null;
            foreach (var k in new[] { set.Key }.Concat(Crypto.Keys).Where(k => k != null).Distinct())
            {
                var dec = Crypto.ChaCha(origPayload, k, nonce);
                if (h.Compression == 1) dec = Bgad.InflateIfZlib(dec);
                if (dec.Length > 4 && dec[0] == 0 && dec[1] == 1 && dec[2] == 0 && dec[3] == 0) { key = k; break; }
            }
            if (key == null) { Console.Error.WriteLine("could not identify the record key"); return 1; }
            Console.Error.WriteLine($"key: {Convert.ToHexString(key).Substring(0, 8)}...");
            var payload = Crypto.ChaCha(body, key, nonce);
            rec = new byte[24 + h.NameLength + payload.Length + 8];
            orig.AsSpan(0, 24 + h.NameLength).CopyTo(rec);
            BitConverter.TryWriteBytes(rec.AsSpan(16), (uint)(payload.Length + 8));
            BitConverter.TryWriteBytes(rec.AsSpan(20), (uint)plain.Length);
            payload.CopyTo(rec, 24 + h.NameLength);
            storedNonce.CopyTo(rec, 24 + h.NameLength + payload.Length);
        }
        else rec = Bgad.EncodeSimpleRecord(orig, body, (uint)plain.Length);

        string basePath = Path.Combine(contentDir, set.Base.Name);
        string idxPath = Path.Combine(contentDir, set.IndexName);
        string md5Old = Bgad.TrailerValue(set, "md5"), sizeOld = Bgad.TrailerValue(set, "size");
        bool md5IsBase = md5Old != null && Bgad.Md5Of(basePath) == md5Old;
        Console.Error.WriteLine($"trailer md5={md5Old} size={sizeOld} (base={set.Base.Size}); md5 == md5(base): {md5IsBase}");

        // break hardlinks: write fresh copies via temp files
        string tmpBase = basePath + ".new", tmpIdx = idxPath + ".new";
        File.Copy(basePath, tmpBase, true);
        long newAbs;
        using (var fs = new FileStream(tmpBase, FileMode.Append, FileAccess.Write)) { newAbs = fs.Length; fs.Write(rec); }
        set.Entries.Add((ulong)newAbs);
        uint ei = (uint)(set.Entries.Count - 1);
        foreach (var n in names)
        {
            int i = set.NameList.IndexOf(n);
            if (i < 0) { Console.Error.WriteLine($"MISSING {n}"); continue; }
            set.NameEntry[i] = ei;
            Console.Error.WriteLine($"  {n} -> new record at {newAbs}");
        }
        long newBaseSize = new FileInfo(tmpBase).Length;
        string md5New = md5IsBase ? Bgad.Md5Of(tmpBase) : null;
        var idx = Bgad.BuildIndex(set, newBaseSize + (set.Rest?.Size ?? 0), md5New);
        File.WriteAllBytes(tmpIdx, idx);
        foreach (var s in sets) { s.Base?.Fs?.Dispose(); s.Rest?.Fs?.Dispose(); }
        File.Delete(basePath); File.Move(tmpBase, basePath);
        File.Delete(idxPath); File.Move(tmpIdx, idxPath);

        // verify
        var vs = Bgad.LoadAll(contentDir).First(s => s.IndexName.Equals(indexName, StringComparison.OrdinalIgnoreCase));
        foreach (var n in names)
        {
            var (data, err) = Bgad.ReadEntry(vs, vs.Names[n]);
            bool ok = data != null && data.AsSpan().SequenceEqual(plain);
            Console.Error.WriteLine($"verify {n}: {(ok ? "OK" : "FAIL " + err)}");
            if (!ok) return 2;
        }
        return 0;
    }
}
