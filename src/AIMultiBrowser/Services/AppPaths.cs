using System.IO;

namespace AIMultiBrowser.Services;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AIMultiBrowser");

    public static string ConfigDir => Path.Combine(Root, "config");
    public static string WebViewDir => Path.Combine(Root, "webview");
    public static string LogsDir => Path.Combine(Root, "logs");

    public static string SettingsFile => Path.Combine(ConfigDir, "settings.json");
    public static string SettingsBackupFile => Path.Combine(ConfigDir, "settings.json.bak");
    public static string AllowlistFile => Path.Combine(ConfigDir, "allowlist.json");

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(ConfigDir);
        Directory.CreateDirectory(WebViewDir);
        Directory.CreateDirectory(LogsDir);
    }
}
