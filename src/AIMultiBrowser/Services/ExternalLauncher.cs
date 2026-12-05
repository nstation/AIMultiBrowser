using System.Diagnostics;
using System.Windows;

namespace AIMultiBrowser.Services;

public static class ExternalLauncher
{
    /// <summary>http / https のみ既定ブラウザで開く</summary>
    public static void OpenInDefaultBrowser(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
        Logger.Info($"ブロックしたページ移動を既定ブラウザで開く: {uri.Host}");
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("既定ブラウザの起動に失敗", ex);
        }
    }

    /// <summary>mailto: など http/https 以外。確認してから OS に渡す。</summary>
    public static void OpenExternalProtocol(string uri, Window? owner)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)) return;
        if (parsed.Scheme is "javascript" or "file" or "data" or "vbscript" or "blob") return;

        var msg = $"外部アプリケーションで次のリンクを開きますか？\n\n種類: {parsed.Scheme}:";
        var result = owner is null
            ? MessageBox.Show(msg, "外部アプリで開く", MessageBoxButton.YesNo, MessageBoxImage.Question)
            : MessageBox.Show(owner, msg, "外部アプリで開く", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        Logger.Info($"外部プロトコルを起動: {parsed.Scheme}");
        try
        {
            Process.Start(new ProcessStartInfo(parsed.OriginalString) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Error("外部プロトコルの起動に失敗", ex);
        }
    }
}
