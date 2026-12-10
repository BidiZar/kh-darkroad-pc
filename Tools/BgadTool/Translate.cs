// Translation pipeline for the German version.
//
//   BgadTool tr-export <WorkEnDir> <TransDir>
//       Creates/updates chunk files  <TransDir>/<category>/<chunk>.json  = [{id,en,de}]
//       Existing "de" values are kept; new/changed EN entries are added.
//   BgadTool tr-build <TransDir> <WorkEnDir> <OutContentDir>
//       Writes every non-empty "de" as an override file into the Content folder
//       (text files as UTF-8, tables as JSON) and validates placeholders/line lengths.
//   BgadTool tr-stats <TransDir>
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

class TrEntry
{
    public string id { get; set; }
    public string en { get; set; }
    public string de { get; set; } = "";
}

static class Tr
{
    static readonly JsonSerializerOptions JsonOut = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    static readonly JsonSerializerOptions JsonCompact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    static readonly HashSet<string> TableKeys = new()
    {
        "name", "description", "title", "flavor", "dramaName", "name2lines", "mapName", "hardmodeName", "modeName", "explanation",
    };

    static string Norm(string p) => p.Replace('\\', '/');

    static string ReadText(string f) => File.ReadAllText(f).Replace("\r\n", "\n");

    // ---------- export ----------
    public static int Export(string workEn, string transDir)
    {
        var cats = new Dictionary<string, List<(string group, TrEntry e)>>();
        void Add(string cat, string group, string id, string en)
        {
            if (string.IsNullOrWhiteSpace(en)) return;
            if (!cats.TryGetValue(cat, out var l)) cats[cat] = l = new();
            l.Add((group, new TrEntry { id = id, en = en }));
        }

        foreach (var f in Directory.EnumerateFiles(workEn, "*.txt", SearchOption.AllDirectories))
        {
            var rel = Norm(Path.GetRelativePath(workEn, f));
            var parts = rel.Split('/');
            if (parts.Length < 4 || parts[1] != "text") continue;
            var kind = parts[2];
            var name = Path.GetFileNameWithoutExtension(f);
            var en = ReadText(f);
            if (kind == "drama")
            {
                var scene = name.Length >= 7 ? name[..7] : name;
                var cat = name.StartsWith("2130") || name.StartsWith("2140") || name.StartsWith("2100") ? "dr_story" : "ux_story";
                Add(cat, scene, rel, en);
            }
            else if (kind is "ui" or "misc") Add("ui", parts[0] + "_" + kind, rel, en);
        }

        foreach (var f in Directory.EnumerateFiles(Path.Combine(workEn, "extra_mp4")))
        {
            var rel = Norm(Path.GetRelativePath(workEn, f));
            JsonNode root;
            try { root = JsonNode.Parse(File.ReadAllText(f)); } catch { continue; }
            var table = Path.GetFileName(f);
            foreach (var (path, val) in Walk(root, "$"))
                if (IsTranslatable(path, val)) Add("tables", table, rel + "|" + path, val);
        }

        int created = 0, total = 0;
        foreach (var (cat, list) in cats)
        {
            var dir = Path.Combine(transDir, cat);
            Directory.CreateDirectory(dir);
            // existing translations by id
            var existing = new Dictionary<string, TrEntry>();
            foreach (var cf in Directory.EnumerateFiles(dir, "*.json"))
                foreach (var e in JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(cf)) ?? new())
                    existing[e.id] = e;

            var ordered = list.OrderBy(x => x.group, StringComparer.Ordinal).ThenBy(x => x.e.id, StringComparer.Ordinal).ToList();
            // chunk: keep groups together, ~250 entries per file
            int seq = 0; var chunk = new List<TrEntry>(); string firstGroup = null, lastGroup = null;
            void Flush()
            {
                if (chunk.Count == 0) return;
                var fn = Path.Combine(dir, $"{cat}_{++seq:D3}_{firstGroup}{(lastGroup != firstGroup ? "-" + lastGroup : "")}.json");
                if (File.Exists(fn)) fn = fn.Replace(".json", $"_{seq}b.json");
                File.WriteAllText(fn, JsonSerializer.Serialize(chunk, JsonOut));
                created++; total += chunk.Count; chunk = new(); firstGroup = null;
            }
            // remove old chunk files (content is re-chunked, translations carried over)
            foreach (var cf in Directory.EnumerateFiles(dir, "*.json")) File.Delete(cf);
            string curGroup = null;
            bool splitInside = cat is "ui" or "tables";
            foreach (var (group, e) in ordered)
            {
                if ((group != curGroup || splitInside) && chunk.Count >= 200) Flush();
                curGroup = group;
                firstGroup ??= group; lastGroup = group;
                if (existing.TryGetValue(e.id, out var old) && old.en == e.en) e.de = old.de;
                else if (existing.TryGetValue(e.id, out old) && !string.IsNullOrEmpty(old.de)) e.de = old.de; // EN changed: keep, flagged by stats
                chunk.Add(e);
            }
            Flush();
        }
        Console.Error.WriteLine($"exported {total} entries into {created} chunk files");
        return 0;
    }

    static IEnumerable<(string path, string val)> Walk(JsonNode n, string path)
    {
        switch (n)
        {
            case JsonObject o:
                foreach (var kv in o)
                {
                    var p = path + "." + kv.Key;
                    if (kv.Value is JsonValue v && v.TryGetValue<string>(out var s)) { if (TableKeys.Contains(kv.Key)) yield return (p, s); }
                    else if (kv.Value is JsonArray sa && TableKeys.Contains(kv.Key) && sa.All(x => x is JsonValue xv && xv.TryGetValue<string>(out _)))
                    { for (int i = 0; i < sa.Count; i++) yield return ($"{p}[{i}]", sa[i].GetValue<string>()); }
                    else if (kv.Value != null) foreach (var x in Walk(kv.Value, p)) yield return x;
                }
                break;
            case JsonArray a:
                for (int i = 0; i < a.Count; i++) if (a[i] != null) foreach (var x in Walk(a[i], $"{path}[{i}]")) yield return x;
                break;
        }
    }

    static bool IsTranslatable(string path, string v)
    {
        if (string.IsNullOrWhiteSpace(v) || v == "strDummy" || v == "...") return false;
        if (!v.Any(char.IsLetter)) return false;
        if (Regex.IsMatch(v, "^[a-z0-9_]+$")) return false; // identifiers
        return true;
    }

    // ---------- validation ----------
    static readonly Regex Tok = new(@"%[-+ 0#]*\d*(?:\.\d+)?(?:ll|l|h)?[diouxXfFeEgGcs@%]|<[^<>]+>|\$\{[^}]*\}|\{[^{}]*\}", RegexOptions.Compiled);

    static string TokKey(string t)
    {
        if (t.StartsWith("{") && t.Contains('#')) return t[..t.IndexOf('#')];   // plural/gender forms: inner words translatable
        return t;
    }

    public static List<string> Check(TrEntry e)
    {
        var w = new List<string>();
        if (e.en == null) return w; // published translation files carry no original text
        var a = Tok.Matches(e.en).Select(m => TokKey(m.Value)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        var b = Tok.Matches(e.de).Select(m => TokKey(m.Value)).OrderBy(x => x, StringComparer.Ordinal).ToList();
        if (!a.SequenceEqual(b)) w.Add($"Platzhalter EN[{string.Join(" ", a)}] DE[{string.Join(" ", b)}]");
        if (e.id.Contains("/text/drama/"))
        {
            char[] br = { '\n', '\f' };
            int enMax = e.en.Split(br).Max(l => l.Length), deMax = e.de.Split(br).Max(l => l.Length);
            int limit = enMax >= 45 ? (int)(enMax * 1.3) + 3 : Math.Max(enMax + 4, 42);   // long unbroken lines are auto-wrapped (DR)
            if (deMax > limit) w.Add($"Zeile zu lang ({deMax} > {limit})");
            int enLines = e.en.Split(br).Length, deLines = e.de.Split(br).Length;
            if (deLines > Math.Max(enLines, 3)) w.Add($"zu viele Zeilen ({deLines} > {Math.Max(enLines, 3)})");
        }
        return w;
    }

    public static IEnumerable<(string file, TrEntry e)> LoadAll(string transDir)
    {
        foreach (var cf in Directory.EnumerateFiles(transDir, "*.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            foreach (var e in JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(cf)) ?? new())
                yield return (cf, e);
    }

    // Fills empty "de" values from a TSV (EN<TAB>DE), matching on the exact EN text.
    public static int Fill(string transDir, string tsv)
    {
        var map = new Dictionary<string, string>();
        foreach (var line in File.ReadAllLines(tsv, System.Text.Encoding.UTF8))
        {
            var t = line.TrimStart('﻿').Split('\t');
            if (t.Length == 2 && t[0].Length > 0) map[t[0]] = t[1];
        }
        int filled = 0;
        foreach (var cf in Directory.EnumerateFiles(transDir, "*.json", SearchOption.AllDirectories))
        {
            var list = JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(cf)) ?? new();
            int n = 0;
            foreach (var e in list) if (string.IsNullOrEmpty(e.de) && map.TryGetValue(e.en, out var de)) { e.de = de; n++; }
            if (n > 0) { File.WriteAllText(cf, JsonSerializer.Serialize(list, JsonOut)); filled += n; }
        }
        Console.Error.WriteLine($"filled {filled} entries from {map.Count} TSV lines");
        return 0;
    }

    // Writes a copy of transDir whose "de" values come from another language's export (matched by id).
    // Entries without a match get an empty "de", so tr-build keeps the EN text for them.
    public static int FromLang(string transDir, string otherExport, string outDir)
    {
        var other = new Dictionary<string, string>();
        foreach (var (_, e) in LoadAll(otherExport)) if (!string.IsNullOrEmpty(e.en)) other[e.id] = e.en;
        int hit = 0, tot = 0;
        foreach (var cf in Directory.EnumerateFiles(transDir, "*.json", SearchOption.AllDirectories))
        {
            var list = JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(cf)) ?? new();
            foreach (var e in list) { tot++; e.de = other.TryGetValue(e.id, out var v) ? v : ""; if (e.de.Length > 0) hit++; }
            var dst = Path.Combine(outDir, Path.GetRelativePath(transDir, cf));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.WriteAllText(dst, JsonSerializer.Serialize(list, JsonOut));
        }
        Console.Error.WriteLine($"matched {hit} of {tot} entries from {other.Count} in {otherExport}");
        return 0;
    }

    // ---------- build ----------
    public static bool AsciiUmlauts;
    static string Fix(string s) => !AsciiUmlauts ? s : s.Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ß", "ss").Replace("„", "\"").Replace("“", "\"").Replace("–", "-");

    public static int Build(string transDir, string workEn, string outContent)
    {
        var utf8 = new System.Text.UTF8Encoding(false);
        int texts = 0, warn = 0;
        var tables = new Dictionary<string, List<TrEntry>>();
        var report = new List<string>();
        foreach (var (file, e) in LoadAll(transDir))
        {
            if (string.IsNullOrEmpty(e.de)) continue;
            foreach (var w in Check(e)) { report.Add($"{Path.GetFileName(file)} | {e.id} | {w}"); warn++; }
            var pipe = e.id.IndexOf('|');
            if (pipe > 0)
            {
                var t = e.id[..pipe];
                if (!tables.TryGetValue(t, out var l)) tables[t] = l = new();
                l.Add(e);
                continue;
            }
            var dst = Path.Combine(outContent, e.id.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.WriteAllText(dst, Fix(e.de), utf8);
            texts++;
        }
        foreach (var (t, list) in tables)
        {
            var dst = Path.Combine(outContent, t.Replace('/', Path.DirectorySeparatorChar));
            // base: EN original, or <TransDir>/_base/<table> if present (e.g. to keep demo-mod balance changes)
            var alt = Path.Combine(transDir, "_base", t.Replace('/', Path.DirectorySeparatorChar));
            var baseFile = File.Exists(alt) ? alt : Path.Combine(workEn, t.Replace('/', Path.DirectorySeparatorChar));
            var root = JsonNode.Parse(File.ReadAllText(baseFile));
            int applied = 0;
            foreach (var e in list)
            {
                var path = e.id[(e.id.IndexOf('|') + 1)..];
                if (SetPath(root, path, Fix(e.de))) applied++; else report.Add($"{t} | {path} | Pfad nicht gefunden");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.WriteAllText(dst, root.ToJsonString(JsonCompact), utf8);
            Console.Error.WriteLine($"table {t}: {applied} values");
        }
        var rep = Path.Combine(transDir, "_build_report.txt");
        File.WriteAllLines(rep, report);
        Console.Error.WriteLine($"build: {texts} text files, {tables.Count} tables, {warn} warnings (see {rep})");
        return 0;
    }

    static bool SetPath(JsonNode root, string path, string value)
    {
        // path like $[12].description  or  $.a[3].b
        var m = Regex.Matches(path, @"\[(\d+)\]|\.([A-Za-z0-9_]+)");
        JsonNode cur = root; JsonNode parent = null; object lastKey = null;
        foreach (Match x in m)
        {
            parent = cur;
            if (x.Groups[1].Success) { lastKey = int.Parse(x.Groups[1].Value); cur = (cur as JsonArray)?[(int)lastKey]; }
            else { lastKey = x.Groups[2].Value; cur = (cur as JsonObject)?[(string)lastKey]; }
            if (cur == null) return false;
        }
        if (parent is JsonArray pa) pa[(int)lastKey] = value; else if (parent is JsonObject po) po[(string)lastKey] = value; else return false;
        return true;
    }

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\t", "\\t").Replace("\f", "\\f");
    static string Unesc(string s)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                var c = s[++i];
                sb.Append(c switch { 'n' => '\n', 't' => '\t', 'f' => '\f', '\\' => '\\', _ => c });
            }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }

    static string FindChunk(string transDir, string nameOrPath)
    {
        if (File.Exists(nameOrPath)) return nameOrPath;
        var hits = Directory.GetFiles(transDir, "*.json", SearchOption.AllDirectories)
            .Where(f => Path.GetFileName(f).StartsWith(nameOrPath, StringComparison.OrdinalIgnoreCase)).ToList();
        if (hits.Count != 1) throw new Exception($"chunk '{nameOrPath}' not unique/found ({hits.Count})");
        return hits[0];
    }

    // compact view: "k<TAB>en" (\n escaped); --todo shows only untranslated
    public static int Show(string transDir, string chunk, bool todo)
    {
        var f = FindChunk(transDir, chunk);
        var list = JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(f));
        Console.WriteLine($"# {Path.GetFileName(f)} ({list.Count} entries)");
        for (int i = 0; i < list.Count; i++)
        {
            if (todo && !string.IsNullOrEmpty(list[i].de)) continue;
            var tag = list[i].id.Contains('|') ? list[i].id[(list[i].id.IndexOf('|') + 1)..] : Path.GetFileNameWithoutExtension(list[i].id);
            Console.WriteLine($"{i}\t{tag}\t{Esc(list[i].en)}");
        }
        return 0;
    }

    // import "k<TAB>de" lines (\n escaped) into a chunk
    public static int Import(string transDir, string chunk, string tsv)
    {
        var f = FindChunk(transDir, chunk);
        var list = JsonSerializer.Deserialize<List<TrEntry>>(File.ReadAllText(f));
        int n = 0; var warns = new List<string>();
        foreach (var line in File.ReadAllLines(tsv))
        {
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var tab = line.IndexOf('\t');
            if (tab < 0 || !int.TryParse(line[..tab], out var k) || k < 0 || k >= list.Count) { warns.Add("bad line: " + line); continue; }
            list[k].de = Unesc(line[(tab + 1)..]);
            n++;
            foreach (var w in Check(list[k])) warns.Add($"{k}: {w} | {Esc(list[k].de)}");
        }
        File.WriteAllText(f, JsonSerializer.Serialize(list, JsonOut));
        Console.WriteLine($"{Path.GetFileName(f)}: {n} imported, {list.Count(e => string.IsNullOrEmpty(e.de))} left");
        foreach (var w in warns) Console.WriteLine("WARN " + w);
        return 0;
    }

    public static int Stats(string transDir)
    {
        foreach (var cat in Directory.GetDirectories(transDir).OrderBy(x => x))
        {
            var all = LoadAll(cat).Select(x => x.e).ToList();
            int done = all.Count(e => !string.IsNullOrEmpty(e.de));
            int words = all.Sum(e => e.en.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length);
            int wdone = all.Where(e => !string.IsNullOrEmpty(e.de)).Sum(e => e.en.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Length);
            Console.WriteLine($"{Path.GetFileName(cat),-10} {done,6}/{all.Count,-6} Einträge  {wdone,6}/{words,-6} Wörter  ({(words == 0 ? 0 : 100.0 * wdone / words):F1} %)");
        }
        return 0;
    }
}
