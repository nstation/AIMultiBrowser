using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AIMultiBrowser.Models;
using AIMultiBrowser.Services;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace AIMultiBrowser.Views;

/// <summary>
/// 1タブ = 1アカウント。WebView2 はタブを最初に表示したときに作成し、タブを閉じるまで保持する。
/// </summary>
public sealed class BrowserTab : INotifyPropertyChanged, IDisposable
{
    private readonly Grid _host = new();
    private readonly Border _messagePanel;
    private readonly TextBlock _messageTitle;
    private readonly TextBlock _messageBody;
    private readonly Button _messageButton;
    private Action? _messageAction;

    private WebView2? _webView;
    private bool _initStarted;
    private bool _disposed;
    private string _pendingUrl;
    private string? _failedUrl;
    private bool _isActive;

    public BrowserTab(MainWindow owner, AccountInfo account, string? initialUrl = null)
    {
        Owner = owner;
        Account = account;
        _pendingUrl = string.IsNullOrEmpty(initialUrl) ? account.ServiceInfo.StartUrl : initialUrl!;

        _messageTitle = new TextBlock { FontSize = 18, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        _messageBody = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0, 0, 0, 16) };
        _messageButton = new Button { Padding = new Thickness(20, 6, 20, 6), HorizontalAlignment = HorizontalAlignment.Left };
        _messageButton.Click += (_, _) => _messageAction?.Invoke();
        _messagePanel = new Border
        {
            Background = Brushes.White,
            Visibility = Visibility.Collapsed,
            Child = new StackPanel
            {
                MaxWidth = 480,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { _messageTitle, _messageBody, _messageButton },
            },
        };
        _host.Children.Add(_messagePanel);
        _host.Visibility = Visibility.Collapsed;
    }

    public MainWindow Owner { get; set; }
    public AccountInfo Account { get; }

    /// <summary>ウィンドウの表示領域に置く要素</summary>
    public FrameworkElement View => _host;

    public CoreWebView2? Core => _webView?.CoreWebView2;

    public string DisplayName => Account.DisplayName;

    public static Brush BrushFrom(string? color)
    {
        try
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color ?? "#808080"));
            brush.Freeze();
            return brush;
        }
        catch { return Brushes.Gray; }
    }

    public string ServiceName => Account.ServiceInfo.DisplayName;

    /// <summary>サービスのイメージカラー（タブの丸印に使う）</summary>
    public Brush ServiceBrush => BrushFrom(Account.ServiceInfo.Color);

    public string ToolTipText =>
        string.IsNullOrWhiteSpace(Account.TabName) || Account.TabName == Account.Name
            ? $"{Account.Name}（{ServiceName}）"
            : $"タブ名: {Account.TabName}\nアカウント: {Account.Name}\nサービス: {ServiceName}";

    public bool IsActive
    {
        get => _isActive;
        set { if (_isActive != value) { _isActive = value; OnPropertyChanged(); } }
    }

    /// <summary>現在のページの URL（別ウィンドウへ移すときに引き継ぐ）</summary>
    public string CurrentUrl
    {
        get
        {
            try
            {
                var src = Core?.Source;
                if (!string.IsNullOrEmpty(src) && App.Instance.Allowlist.IsAllowed(src)) return src!;
            }
            catch { }
            return _pendingUrl;
        }
    }

    public void RefreshAccountInfo()
    {
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(ServiceBrush));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public void Show()
    {
        IsActive = true;
        _host.Visibility = Visibility.Visible;
        if (Core is { } core)
        {
            try { core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; } catch { }
        }
        if (!_initStarted) _ = InitializeAsync();
        else FocusWebView();
    }

    public void Hide()
    {
        IsActive = false;
        _host.Visibility = Visibility.Collapsed;
        // サスペンドはしない（バックグラウンドで生成中の回答を止めないため）
        if (Core is { } core)
        {
            try { core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { }
        }
    }

    public void FocusWebView()
    {
        if (_webView is { Visibility: Visibility.Visible } wv)
            wv.Dispatcher.BeginInvoke(() => wv.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    public void Reload()
    {
        if (_failedUrl is not null)
        {
            RetryNavigation();
            return;
        }
        if (Core is { } core) core.Reload();
        else if (!_initStarted || _webView is null) _ = RecreateAsync();
    }

    public void OpenDevTools() => Core?.OpenDevToolsWindow();

    private async Task InitializeAsync()
    {
        if (_disposed) return;
        _initStarted = true;
        HideMessage();

        var webView = new WebView2 { Visibility = Visibility.Visible };
        _webView = webView;
        _host.Children.Insert(0, webView);

        try
        {
            var env = await BrowserEnvironment.GetAsync();
            if (_disposed) return;
            await webView.EnsureCoreWebView2Async(env, BrowserEnvironment.CreateControllerOptions(env, Account.Id));
            if (_disposed) return;

            var core = webView.CoreWebView2;
            WebViewConfigurator.Configure(core, Account, () => Owner);
            core.NavigationStarting += (_, _) => _failedUrl = null;
            core.NavigationCompleted += OnNavigationCompleted;
            core.ProcessFailed += OnProcessFailed;
            core.SourceChanged += (_, _) =>
            {
                var src = core.Source;
                if (App.Instance.Allowlist.IsAllowed(src)) _pendingUrl = src;
            };
            if (!IsActive)
            {
                try { core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { }
            }

            core.Navigate(_pendingUrl);
            if (IsActive) FocusWebView();
        }
        catch (Exception ex)
        {
            if (_disposed) return;
            Logger.Error($"WebView2 の初期化に失敗 (account={Account.Id})", ex);
            RemoveWebView();
            ShowMessage("ブラウザを初期化できませんでした",
                "WebView2 の初期化中にエラーが発生しました。再試行してください。解決しない場合はアプリを再起動してください。",
                "再試行", () => { _initStarted = false; _ = InitializeAsync(); });
        }
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess)
        {
            HideMessage();
            return;
        }
        // 取り消し（ブロックしたページ移動）やダウンロードへの切り替えはエラー扱いしない
        if (e.WebErrorStatus is CoreWebView2WebErrorStatus.OperationCanceled
            or CoreWebView2WebErrorStatus.ConnectionAborted
            or CoreWebView2WebErrorStatus.Unknown)
            return;

        _failedUrl = Core?.Source is { Length: > 0 } src && App.Instance.Allowlist.IsAllowed(src) ? src : _pendingUrl;
        Logger.Warn($"ページの読み込みに失敗: {e.WebErrorStatus} (account={Account.Id})");

        var offline = e.WebErrorStatus is CoreWebView2WebErrorStatus.Disconnected
            or CoreWebView2WebErrorStatus.HostNameNotResolved
            or CoreWebView2WebErrorStatus.CannotConnect
            or CoreWebView2WebErrorStatus.Timeout;
        ShowMessage(
            offline ? "インターネットに接続できません" : $"{Account.ServiceInfo.DisplayName} に接続できません",
            offline
                ? "ネットワーク接続を確認してから再試行してください。"
                : $"ページを読み込めませんでした（{e.WebErrorStatus}）。しばらくしてから再試行してください。",
            "再試行", RetryNavigation);
    }

    private void RetryNavigation()
    {
        var url = _failedUrl ?? _pendingUrl;
        _failedUrl = null;
        HideMessage();
        Core?.Navigate(url);
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        Logger.Error($"WebView2 プロセスの異常終了: {e.ProcessFailedKind} reason={e.Reason} (account={Account.Id})");
        switch (e.ProcessFailedKind)
        {
            case CoreWebView2ProcessFailedKind.BrowserProcessExited:
                // ブラウザプロセスが終了した場合は WebView2 を作り直す必要がある
                Owner.Dispatcher.BeginInvoke(() =>
                {
                    RemoveWebView();
                    ShowMessage("ブラウザ処理が終了しました", "再読み込みすると、ログイン状態のまま復帰します。",
                        "再読み込み", () => _ = RecreateAsync());
                });
                break;
            case CoreWebView2ProcessFailedKind.RenderProcessExited:
            case CoreWebView2ProcessFailedKind.RenderProcessUnresponsive:
                Owner.Dispatcher.BeginInvoke(() =>
                    ShowMessage(
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive
                            ? "ページが応答していません" : "ページの表示処理が終了しました",
                        "再読み込みしてください。", "再読み込み",
                        () => { HideMessage(); Core?.Reload(); }));
                break;
        }
    }

    private async Task RecreateAsync()
    {
        RemoveWebView();
        _initStarted = false;
        if (IsActive) await InitializeAsync();
    }

    private void ShowMessage(string title, string body, string buttonText, Action action)
    {
        _messageTitle.Text = title;
        _messageBody.Text = body;
        _messageButton.Content = buttonText;
        _messageAction = action;
        // WebView2 は HWND のため WPF 要素を上に重ねられない。エラー表示中は WebView を隠す。
        if (_webView is not null) _webView.Visibility = Visibility.Collapsed;
        _messagePanel.Visibility = Visibility.Visible;
    }

    private void HideMessage()
    {
        _messagePanel.Visibility = Visibility.Collapsed;
        _messageAction = null;
        if (_webView is not null) _webView.Visibility = Visibility.Visible;
    }

    private void RemoveWebView()
    {
        if (_webView is null) return;
        var wv = _webView;
        _webView = null;
        _host.Children.Remove(wv);
        try { wv.Dispose(); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RemoveWebView();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
