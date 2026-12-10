namespace KhLauncher;

/// <summary>Launcher UI language (German / English). Game text language is a separate setting.</summary>
static class L
{
    public static bool En;
    public static string T(string de, string en) => En ? en : de;
    public static string Q(string s) => En ? $"\"{s}\"" : $"„{s}“";
}
