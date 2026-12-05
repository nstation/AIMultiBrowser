using System.Windows;
using AIMultiBrowser.Models;
using AIMultiBrowser.Views;
using Microsoft.Web.WebView2.Core;

namespace AIMultiBrowser.Services;

/// <summary>タブ・子ウィンドウ共通の WebView2 設定（セキュリティ・権限・ページ移動制限）。</summary>
public static class WebViewConfigurator
{
    private static readonly HashSet<string> AllowedContextMenuItems = new(StringComparer.OrdinalIgnoreCase)
    {
        "cut", "copy", "paste", "pasteAndMatchStyle", "selectAll", "undo", "redo",
        "copyLinkToClipboard", "copyImageToClipboard", "emoji",
    };

    /// <param name="ownerWindow">ダイアログの親ウィンドウ</param>
    public static void Configure(CoreWebView2 core, AccountInfo account, Func<Window?> ownerWindow)
    {
        var s = core.Settings;
        s.AreDevToolsEnabled = BrowserEnvironment.DevToolsEnabled;
        // 戻る・進む・印刷・開発者ツール等のブラウザ標準ショートカットを無効化。
        // F5 / Ctrl+R はアプリ側で処理する。編集系（Ctrl+C/V 等）は影響を受けない。
        s.AreBrowserAcceleratorKeysEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsBuiltInErrorPageEnabled = false;
        s.AreDefaultContextMenusEnabled = true;
        s.AreHostObjectsAllowed = false;
        s.IsWebMessageEnabled = false;

        try
        {
            core.Profile.DefaultDownloadFolderPath = KnownFolders.Downloads;
        }
        catch (Exception ex)
        {
            Logger.Error("ダウンロードフォルダーの設定に失敗", ex);
        }

        core.NavigationStarting += (_, e) => OnNavigationStarting(e);
        core.NewWindowRequested += async (_, e) => await OnNewWindowRequestedAsync(core, e, account, ownerWindow);
        core.LaunchingExternalUriScheme += (_, e) => OnLaunchingExternalUriScheme(e, ownerWindow);
        core.PermissionRequested += (_, e) => OnPermissionRequested(e, account, ownerWindow);
        core.ContextMenuRequested += (_, e) => FilterContextMenu(e);
    }

    private static void OnNavigationStarting(CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri)) return;

        // http/https 以外（about:, blob:, data:, mailto: 等）はここでは止めない。
        // 外部プロトコルは LaunchingExternalUriScheme で確認する。
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;

        if (App.Instance.Allowlist.IsAllowed(uri)) return;

        e.Cancel = true;
        Logger.Info($"ページ移動をブロック: {uri.Host}");
        // ユーザー操作によるリンクのみ既定ブラウザで開く（自動リダイレクトでブラウザが勝手に開かないように）
        if (e.IsUserInitiated)
            ExternalLauncher.OpenInDefaultBrowser(uri.AbsoluteUri);
    }

    private static async Task OnNewWindowRequestedAsync(CoreWebView2 core, CoreWebView2NewWindowRequestedEventArgs e,
        AccountInfo account, Func<Window?> ownerWindow)
    {
        var allowlist = App.Instance.Allowlist;
        var target = e.Uri;
        Uri.TryCreate(target, UriKind.Absolute, out var uri);
        // 認証ページが先に空のウィンドウを開き、あとで認証先へ移動する場合もある。
        var isBlank = string.IsNullOrEmpty(target) || target.Equals("about:blank", StringComparison.OrdinalIgnoreCase);
        var openBlank = isBlank
            && Uri.TryCreate(e.OriginalSourceFrameInfo.Source, UriKind.Absolute, out var source)
            && source.Scheme == Uri.UriSchemeHttps && allowlist.IsAllowed(source);
        if (openBlank || (uri is not null && uri.Scheme != "about" && allowlist.IsAllowed(uri)))
        {
            await PopupWindow.OpenAsync(core, e, account, ownerWindow());
            return;
        }

        e.Handled = true;
        if (uri is null) return;
        if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        {
            Logger.Info($"新規ウィンドウの要求をブロック: {uri.Host}");
            ExternalLauncher.OpenInDefaultBrowser(uri.AbsoluteUri);
        }
        else if (uri.Scheme != "about")
        {
            var owner = ownerWindow();
            _ = Application.Current.Dispatcher.BeginInvoke(() => ExternalLauncher.OpenExternalProtocol(target, owner));
        }
    }

    private static void OnLaunchingExternalUriScheme(CoreWebView2LaunchingExternalUriSchemeEventArgs e, Func<Window?> ownerWindow)
    {
        e.Cancel = true; // WebView2 標準のダイアログではなくアプリ側で確認する
        var uri = e.Uri;
        var owner = ownerWindow();
        Application.Current.Dispatcher.BeginInvoke(() => ExternalLauncher.OpenExternalProtocol(uri, owner));
    }

    private static void OnPermissionRequested(CoreWebView2PermissionRequestedEventArgs e, AccountInfo account, Func<Window?> ownerWindow)
    {
        switch (e.PermissionKind)
        {
            case CoreWebView2PermissionKind.Microphone:
                e.SavesInProfile = false;
                if (account.MicrophoneAllowed is bool known)
                {
                    e.State = known ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                    return;
                }
                var deferral = e.GetDeferral();
                Application.Current.Dispatcher.BeginInvoke(() =>
                {
                    try
                    {
                        var msg = $"アカウント「{account.Name}」でマイクの使用を許可しますか？\n（音声入力に使われます。この選択はアカウントごとに記憶されます）";
                        var owner = ownerWindow();
                        var result = owner is null
                            ? MessageBox.Show(msg, "マイクの使用", MessageBoxButton.YesNo, MessageBoxImage.Question)
                            : MessageBox.Show(owner, msg, "マイクの使用", MessageBoxButton.YesNo, MessageBoxImage.Question);
                        var allowed = result == MessageBoxResult.Yes;
                        account.MicrophoneAllowed = allowed;
                        App.Instance.SaveSettings();
                        e.State = allowed ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                    }
                    finally
                    {
                        deferral.Complete();
                    }
                });
                return;

            case CoreWebView2PermissionKind.ClipboardRead:
                e.State = CoreWebView2PermissionState.Allow;
                return;

            case CoreWebView2PermissionKind.Notifications:
            case CoreWebView2PermissionKind.Camera:
            case CoreWebView2PermissionKind.Geolocation:
                e.SavesInProfile = false;
                e.State = CoreWebView2PermissionState.Deny;
                return;

            default:
                e.State = CoreWebView2PermissionState.Default;
                return;
        }
    }

    private static void FilterContextMenu(CoreWebView2ContextMenuRequestedEventArgs e)
    {
        var items = e.MenuItems;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (item.Kind == CoreWebView2ContextMenuItemKind.Separator) continue;
            if (!AllowedContextMenuItems.Contains(item.Name))
                items.RemoveAt(i);
        }

        // 先頭・末尾・連続する区切り線を除去
        for (int i = items.Count - 1; i >= 0; i--)
        {
            if (items[i].Kind != CoreWebView2ContextMenuItemKind.Separator) continue;
            bool isEdge = i == 0 || i == items.Count - 1;
            bool prevIsSep = i > 0 && items[i - 1].Kind == CoreWebView2ContextMenuItemKind.Separator;
            if (isEdge || prevIsSep) items.RemoveAt(i);
        }

        if (items.Count == 0) e.Handled = true; // 空ならメニューを出さない
    }
}
