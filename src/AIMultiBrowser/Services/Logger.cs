using System.IO;
using System.Text;

namespace AIMultiBrowser.Services;

/// <summary>
/// 起動・終了、エラー、WebView2 初期化結果、ブロックしたページ移動のドメインのみを記録する。
/// 会話内容・ページ内容・URL のパスは記録しない。
/// </summary>
public static class Logger
{
    private static readonly object Gate = new();
    private const int RetentionDays = 14;

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? ex = null)
    {
        // 例外メッセージには URL が含まれることがあるため、型と HRESULT のみ記録する
        var detail = ex is null ? "" : $" [{ex.GetType().Name} 0x{ex.HResult:X8}]";
        Write("ERROR", message + detail);
    }

    private static void Write(string level, string message)
    {
        try
        {
            var now = DateTime.Now;
            var file = Path.Combine(AppPaths.LogsDir, $"{now:yyyy-MM-dd}.log");
            var line = $"{now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}";
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.LogsDir);
                File.AppendAllText(file, line, Encoding.UTF8);
            }
        }
        catch
        {
            // ログの失敗でアプリを止めない
        }
    }

    public static void CleanupOldLogs()
    {
        try
        {
            if (!Directory.Exists(AppPaths.LogsDir)) return;
            var limit = DateTime.Now.Date.AddDays(-RetentionDays);
            foreach (var file in Directory.EnumerateFiles(AppPaths.LogsDir, "*.log"))
            {
                if (File.GetLastWriteTime(file) < limit)
                    File.Delete(file);
            }
        }
        catch (Exception ex)
        {
            Error("古いログの削除に失敗", ex);
        }
    }
}
