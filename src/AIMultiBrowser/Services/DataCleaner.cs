using System.Diagnostics;
using System.IO;

namespace AIMultiBrowser.Services;

/// <summary>
/// 全データ削除。
/// WebView2 のデータ（Cookie・ログイン状態・キャッシュ等）は使用中だと削除できないため、
/// アプリを終了してから、起動し直した別プロセス（--wipe-data）で削除する。
/// </summary>
public static class DataCleaner
{
    public const string WipeDataArg = "--wipe-data";

    /// <summary>このアプリを指定の引数で起動する（終了後の後処理用）。</summary>
    public static bool StartSelf(string arg)
    {
        try
        {
            if (Environment.ProcessPath is not { } exe) return false;
            Process.Start(new ProcessStartInfo(exe, arg) { UseShellExecute = false });
            return true;
        }
        catch (Exception ex)
        {
            Logger.Error("後処理用プロセスの起動に失敗", ex);
            return false;
        }
    }

    /// <summary>
    /// %LOCALAPPDATA%\AIMultiBrowser を丸ごと削除する。
    /// アプリ終了直後は WebView2 のブラウザプロセスがまだファイルを掴んでいることがあるため、少し待って再試行する。
    /// </summary>
    public static bool DeleteAllData(TimeSpan timeout)
    {
        var root = AppPaths.Root;
        var sw = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (!Directory.Exists(root)) return true;
                var info = new DirectoryInfo(root);
                if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    // リンクの場合はリンク先を消さず、リンク自体だけを削除する
                    info.Delete();
                    return true;
                }
                ClearReadOnly(info);
                info.Delete(recursive: true);
                return true;
            }
            catch (Exception) when (sw.Elapsed < timeout)
            {
                Thread.Sleep(500);
            }
            catch
            {
                return false;
            }
        }
    }

    private static void ClearReadOnly(DirectoryInfo dir)
    {
        foreach (var f in dir.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0, IgnoreInaccessible = true }))
        {
            try
            {
                if (f.Attributes.HasFlag(FileAttributes.ReadOnly)) f.Attributes &= ~FileAttributes.ReadOnly;
            }
            catch { }
        }
    }
}
