using Microsoft.Web.WebView2.Core;

namespace AIMultiBrowser.Services;

/// <summary>
/// 全ウィンドウ・全アカウントで共有する WebView2 環境。
/// ユーザーデータフォルダーは1つで、アカウントごとにプロファイル（名前＝アカウントID）を分ける。
/// </summary>
public static class BrowserEnvironment
{
    private static Task<CoreWebView2Environment>? _task;

    /// <summary>起動オプション --devtools 指定時のみ true</summary>
    public static bool DevToolsEnabled { get; set; }

    public static bool GpuEnabled { get; set; } = true;

    /// <summary>ランタイムのバージョン。未インストールなら null。</summary>
    public static string? GetRuntimeVersion()
    {
        try
        {
            return CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            return null;
        }
    }

    /// <summary>環境の作成を開始する（起動直後に呼び、ウィンドウ表示と並行させる）。</summary>
    public static Task<CoreWebView2Environment> GetAsync()
    {
        if (_task is null || _task.IsFaulted || _task.IsCanceled)
            _task = CreateAsync();
        return _task;
    }

    private static async Task<CoreWebView2Environment> CreateAsync()
    {
        var args = new List<string>();
        if (!GpuEnabled) args.Add("--disable-gpu");

        var options = new CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = string.Join(" ", args),
            Language = System.Globalization.CultureInfo.CurrentUICulture.Name,
        };
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, AppPaths.WebViewDir, options);
            Logger.Info($"WebView2 環境の初期化に成功 (Runtime {env.BrowserVersionString}, GPU={(GpuEnabled ? "on" : "off")})");
            return env;
        }
        catch (Exception ex)
        {
            Logger.Error("WebView2 環境の初期化に失敗", ex);
            throw;
        }
    }

    public static CoreWebView2ControllerOptions CreateControllerOptions(CoreWebView2Environment env, string accountId)
    {
        var options = env.CreateCoreWebView2ControllerOptions();
        options.ProfileName = accountId;
        options.IsInPrivateModeEnabled = false;
        return options;
    }
}
