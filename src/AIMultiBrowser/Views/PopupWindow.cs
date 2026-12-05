using System.Windows;
using AIMultiBrowser.Models;
using AIMultiBrowser.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AIMultiBrowser.Views;

/// <summary>
/// ログイン用ポップアップなど、許可リスト内の新規ウィンドウ要求を開く子ウィンドウ。
/// 親と同じアカウントのプロファイルを使う。
/// </summary>
public sealed class PopupWindow : Window
{
    private readonly WebView2 _webView = new();

    private PopupWindow(AccountInfo account, Window? owner)
    {
        Title = $"{account.DisplayName} - AI Multi Browser";
        Width = 520;
        Height = 700;
        Content = _webView;
        ShowInTaskbar = true;
        if (owner is not null && owner.IsVisible)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        Closed += (_, _) => _webView.Dispose();
    }

    public static async Task OpenAsync(CoreWebView2 opener, CoreWebView2NewWindowRequestedEventArgs e,
        AccountInfo account, Window? owner)
    {
        using var deferral = e.GetDeferral();
        e.Handled = true;
        PopupWindow? window = null;
        try
        {
            var env = opener.Environment;
            window = new PopupWindow(account, owner);
            var features = e.WindowFeatures;
            if (features.HasSize && features.Width > 0 && features.Height > 0)
            {
                window.Width = Math.Clamp(features.Width, 300, 1600);
                window.Height = Math.Clamp(features.Height, 300, 1200);
            }
            window.Show();

            await window._webView.EnsureCoreWebView2Async(env, BrowserEnvironment.CreateControllerOptions(env, account.Id));
            var core = window._webView.CoreWebView2;
            WebViewConfigurator.Configure(core, account, () => window);
            core.WindowCloseRequested += (_, _) => window.Dispatcher.BeginInvoke(() =>
            {
                if (window.IsVisible) window.Close();
            });
            core.DocumentTitleChanged += (_, _) =>
                window.Title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? window.Title : core.DocumentTitle;

            e.NewWindow = core;
        }
        catch (Exception ex)
        {
            Logger.Error("子ウィンドウの作成に失敗", ex);
            if (window?.IsVisible == true) window.Close();
        }
    }
}
