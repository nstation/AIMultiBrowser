using System.IO;
using System.Text;
using System.Text.Json;
using AIMultiBrowser.Models;

namespace AIMultiBrowser.Services;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly object Gate = new();

    public static AppSettings Load()
    {
        if (TryRead(AppPaths.SettingsFile, out var settings, out var exists))
            return Normalize(settings!);

        if (exists || File.Exists(AppPaths.SettingsBackupFile))
        {
            Logger.Warn("settings.json の読み込みに失敗。settings.json.bak から復元を試みます");
            if (TryRead(AppPaths.SettingsBackupFile, out settings, out _))
            {
                Logger.Info("settings.json.bak から復元しました");
                return Normalize(settings!);
            }
            Logger.Error("設定の復元に失敗。初期状態で起動します（プロファイルは保持）");
        }
        return new AppSettings();
    }

    private static bool TryRead(string path, out AppSettings? settings, out bool exists)
    {
        settings = null;
        exists = File.Exists(path);
        if (!exists) return false;
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            return settings is not null;
        }
        catch (Exception ex)
        {
            Logger.Error($"設定ファイルの読み込みエラー: {Path.GetFileName(path)}", ex);
            return false;
        }
    }

    private static AppSettings Normalize(AppSettings s)
    {
        s.Accounts ??= new();
        s.Windows ??= new();
        s.Startup ??= new();
        // ID 重複・空 ID の除去
        s.Accounts = s.Accounts
            .Where(a => !string.IsNullOrWhiteSpace(a.Id))
            .GroupBy(a => a.Id).Select(g => g.First())
            .OrderBy(a => a.Order).ToList();
        for (int i = 0; i < s.Accounts.Count; i++) s.Accounts[i].Order = i;
        // 未設定・不明なサービスは ChatGPT とみなす
        foreach (var a in s.Accounts) a.Service = a.ServiceInfo.Id;

        // 同じアカウントは1つのタブにしか開けない
        var ids = s.Accounts.Select(a => a.Id).ToHashSet();
        var used = new HashSet<string>();
        foreach (var w in s.Windows)
        {
            w.Bounds ??= new();
            w.Tabs = (w.Tabs ?? new()).Where(id => ids.Contains(id) && used.Add(id)).ToList();
        }
        s.Windows.RemoveAll(w => w.Tabs.Count == 0);
        return s;
    }

    /// <summary>一時ファイルに書いてから置き換える。直前の版は .bak に残す。</summary>
    public static void Save(AppSettings settings)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.ConfigDir);
                var json = JsonSerializer.Serialize(settings, JsonOptions);
                var tmp = AppPaths.SettingsFile + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    writer.Write(json);
                    writer.Flush();
                    fs.Flush(true);
                }

                if (File.Exists(AppPaths.SettingsFile))
                    File.Replace(tmp, AppPaths.SettingsFile, AppPaths.SettingsBackupFile, ignoreMetadataErrors: true);
                else
                    File.Move(tmp, AppPaths.SettingsFile);
            }
            catch (Exception ex)
            {
                Logger.Error("settings.json の保存に失敗", ex);
            }
        }
    }
}
