using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

namespace KhLauncher;

/// <summary>Save profiles: each is a folder under saves\ holding the game's data folder (files + shared_prefs).
/// The active one is linked into the place where win.apk expects the data.</summary>
static class Saves
{
    public record Info(string Name, DateTime LastWrite, long Bytes, bool HasProgress);

    public static List<Info> List()
    {
        Directory.CreateDirectory(Paths.Saves);
        return Directory.GetDirectories(Paths.Saves).Select(d =>
        {
            var files = Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Select(f => new FileInfo(f)).ToList();
            var last = files.Count > 0 ? files.Max(f => f.LastWriteTime) : Directory.GetLastWriteTime(d);
            bool progress = File.Exists(Path.Combine(d, "files", "s1101.gif")) || File.Exists(Path.Combine(d, "files", "s1201.gif"));
            return new Info(Path.GetFileName(d), last, files.Sum(f => f.Length), progress);
        }).OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static string Dir(string name) => Path.Combine(Paths.Saves, name);

    public static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException(L.T("Bitte einen Namen eingeben.", "Please enter a name."));
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Trim() != name || name.EndsWith('.'))
            throw new ArgumentException(L.T("Der Name enthält Zeichen, die in Ordnernamen nicht erlaubt sind.", "The name contains characters that are not allowed in folder names."));
    }

    public static void Create(string name)
    {
        ValidateName(name);
        if (Directory.Exists(Dir(name))) throw new IOException(L.T($"„{name}“ gibt es schon.", $"\"{name}\" already exists."));
        Directory.CreateDirectory(Dir(name));
    }

    public static void Rename(string oldName, string newName)
    {
        ValidateName(newName);
        if (Directory.Exists(Dir(newName))) throw new IOException(L.T($"„{newName}“ gibt es schon.", $"\"{newName}\" already exists."));
        Detach();
        Directory.Move(Dir(oldName), Dir(newName));
    }

    /// <summary>Moves a profile to the recycle bin (recoverable).</summary>
    public static void Delete(string name)
    {
        Detach();
        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(Dir(name),
            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    }

    /// <summary>Removes the link from the game's data folder (the profile itself stays).</summary>
    public static void Detach()
    {
        if (Paths.IsJunction(Paths.AppData)) Directory.Delete(Paths.AppData);
    }

    /// <summary>Links the profile into the game's data folder. A real folder left there (from earlier tests) is kept as its own profile.</summary>
    public static void Activate(string name)
    {
        Directory.CreateDirectory(Dir(name));
        if (Directory.Exists(Paths.AppData) && !Paths.IsJunction(Paths.AppData))
        {
            var keep = UniqueName(L.T("Alter Spielstand", "Old save"));
            Directory.Move(Paths.AppData, Dir(keep));
        }
        Paths.Junction(Paths.AppData, Dir(name));
    }

    public static string UniqueName(string baseName)
    {
        var n = baseName; int i = 2;
        while (Directory.Exists(Dir(n))) n = $"{baseName} {i++}";
        return n;
    }

    // ---------- Cross Road (web version) save files ----------
    // The web player runs the game under the JP package and stores s1100/s1200; the native WW build uses s1101/s1201.
    static readonly (string web, string native)[] FileMap =
    {
        ("s1100.gif", "s1101.gif"), ("s1200.gif", "s1201.gif"),
        ("s1100_back.gif", "s1101_back.gif"), ("s1200_back.gif", "s1201_back.gif"),
    };

    public static void ImportWeb(string jsonFile, string profile)
    {
        var root = JsonNode.Parse(File.ReadAllText(jsonFile)) as JsonObject
                   ?? throw new InvalidDataException(L.T("Keine gültige Datei.", "Not a valid file."));
        if ((string)root["format"] != "nativeunion-save") throw new InvalidDataException(L.T("Das ist kein Spielstand-Export der Web-Version (nativeunion-save.json).", "This is not a web-version save export (nativeunion-save.json)."));
        var dir = Dir(profile);
        var files = Path.Combine(dir, "files");
        Directory.CreateDirectory(files);
        if (root["writes"] is JsonObject writes)
            foreach (var (web, native) in FileMap)
                if (writes[web] is JsonValue v && v.TryGetValue<string>(out var b64))
                    File.WriteAllBytes(Path.Combine(files, native), Convert.FromBase64String(b64));
        if (root["preferences"] is JsonObject prefs)
        {
            var xmlFile = Path.Combine(dir, "shared_prefs", "Cocos2dxPrefsFile.xml");
            var doc = LoadPrefs(xmlFile);
            foreach (var kv in prefs)
            {
                var val = (string)kv.Value ?? "";
                var el = doc.Root.Elements().FirstOrDefault(e => (string)e.Attribute("name") == kv.Key);
                if (el == null) doc.Root.Add(new XElement("string", new XAttribute("name", kv.Key), val));
                else if (el.Name == "string") el.Value = val;
                else el.SetAttributeValue("value", val);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(xmlFile));
            doc.Save(xmlFile);
        }
    }

    public static void ExportWeb(string profile, string jsonFile)
    {
        var dir = Dir(profile);
        var writes = new JsonObject();
        foreach (var (web, native) in FileMap)
        {
            var f = Path.Combine(dir, "files", native);
            if (File.Exists(f)) writes[web] = Convert.ToBase64String(File.ReadAllBytes(f));
        }
        var prefs = new JsonObject();
        var xmlFile = Path.Combine(dir, "shared_prefs", "Cocos2dxPrefsFile.xml");
        if (File.Exists(xmlFile))
            foreach (var e in LoadPrefs(xmlFile).Root.Elements())
                prefs[(string)e.Attribute("name")] = e.Name == "string" ? e.Value : (string)e.Attribute("value") ?? "";
        var root = new JsonObject { ["format"] = "nativeunion-save", ["version"] = 1, ["writes"] = writes, ["preferences"] = prefs };
        File.WriteAllText(jsonFile, root.ToJsonString());
    }

    static XDocument LoadPrefs(string xmlFile) =>
        File.Exists(xmlFile) ? XDocument.Load(xmlFile) : new XDocument(new XDeclaration("1.0", "utf-8", "yes"), new XElement("map"));
}
