using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using AIMultiBrowser.Models;
using AIMultiBrowser.Services;
using AIMultiBrowser.Views;

namespace AIMultiBrowser;

public partial class App : Application
{
    private const string MutexName = @"Local\AIMultiBrowser.SingleInstance";
    private const string ActivateEventName = @"Local\AIMultiBrowser.Activate";
    private const string RuntimeDownloadUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";

    public static App Instance => (App)Current;

    public AppSettings Settings { get; private set; } = new();
    public Allowlist Allowlist { get; private set; } = null!;

    /// <summary>アカウントの追加・削除・名前・色・順序が変わったとき</summary>
    public event Action? AccountsChanged;

    /// <summary>開いているメインウィンドウ。先頭ほど最近アクティブ。</summary>
    private readonly List<MainWindow> _windows = new();
    private SettingsWindow? _settingsWindow;
    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private DispatcherTimer? _saveTimer;
    private bool _shuttingDown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var sw = Stopwatch.StartNew();

        var wipe = e.Args.Any(a => a.Equals(DataCleaner.WipeDataArg, StringComparison.OrdinalIgnoreCase));

        // 全データ削除の後処理では、元のプロセスの終了を待ってから続ける
        if (!AcquireSingleInstance(wipe ? TimeSpan.FromSeconds(30) : TimeSpan.Zero))
        {
            if (wipe)
                MessageBox.Show("アプリが終了しなかったため、データを削除できませんでした。\nアプリを終了してからもう一度お試しください。",
                    "AI Multi Browser", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        if (wipe) RunWipe();

        AppPaths.EnsureDirectories();
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        Logger.Info($"起動 (v{version})");

        DispatcherUnhandledException += (_, args) =>
        {
            Logger.Error("未処理の例外", args.Exception);
            args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Logger.Error("未処理のタスク例外", args.Exception);
            args.SetObserved();
        };
        SessionEnding += (_, _) => SaveSession();

        BrowserEnvironment.DevToolsEnabled = e.Args.Any(a => a.Equals("--devtools", StringComparison.OrdinalIgnoreCase));

        Settings = SettingsStore.Load();
        Allowlist = Allowlist.Load();

        // WebView2 ランタイムの確認
        var runtime = BrowserEnvironment.GetRuntimeVersion();
        if (runtime is null)
        {
            Logger.Error("WebView2 ランタイムが見つかりません");
            var r = MessageBox.Show(
                "このアプリの動作には Microsoft Edge WebView2 ランタイムが必要です。\n\n" +
                "インストールページを既定のブラウザで開きますか？\nインストール後にアプリを起動し直してください。",
                "AI Multi Browser", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r == MessageBoxResult.Yes)
            {
                try { Process.Start(new ProcessStartInfo(RuntimeDownloadUrl) { UseShellExecute = true }); }
                catch (Exception ex) { Logger.Error("インストールページを開けませんでした", ex); }
            }
            Shutdown();
            return;
        }

        // ウィンドウ表示と並行して WebView2 環境を作成する
        BrowserEnvironment.GpuEnabled = Settings.GpuEnabled;
        _ = BrowserEnvironment.GetAsync();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveSession(); };

        RestoreWindows();
        Logger.Info($"ウィンドウ表示まで {sw.ElapsedMilliseconds} ms");

        // 起動時の負荷を避けるため、古いログの削除はバックグラウンドで行う
        Task.Run(Logger.CleanupOldLogs);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_mutex is not null)
        {
            Logger.Info("終了");
            try { _mutex.ReleaseMutex(); } catch { }
            _mutex.Dispose();
        }
        base.OnExit(e);
    }

    // ───────── 単一インスタンス ─────────

    /// <param name="wait">0 なら待たずに既存のアプリを前面に出す。0 より大きければ既存のアプリの終了を待つ。</param>
    private bool AcquireSingleInstance(TimeSpan wait)
    {
        var sw = Stopwatch.StartNew();
        Mutex mutex;
        while (true)
        {
            mutex = new Mutex(true, MutexName, out var created);
            if (created) break;
            mutex.Dispose();
            if (wait <= TimeSpan.Zero)
            {
                // 既に起動しているアプリのウィンドウを前面に出す
                try { EventWaitHandle.OpenExisting(ActivateEventName).Set(); } catch { }
                return false;
            }
            if (sw.Elapsed >= wait) return false;
            Thread.Sleep(300);
        }
        _mutex = mutex;
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        var thread = new Thread(() =>
        {
            while (true)
            {
                _activateEvent.WaitOne();
                Dispatcher.BeginInvoke(() =>
                {
                    var w = _windows.FirstOrDefault();
                    if (w is null) return;
                    if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                    w.Activate();
                });
            }
        }) { IsBackground = true, Name = "ActivateListener" };
        thread.Start();
        return true;
    }

    // ───────── 全データ削除 ─────────

    /// <summary>後処理用プロセス（--wipe-data）で呼ぶ。データを削除し、そのまま初期状態で起動を続ける。</summary>
    private static void RunWipe()
    {
        if (DataCleaner.DeleteAllData(TimeSpan.FromSeconds(15))) return;
        MessageBox.Show($"データの一部を削除できませんでした。\nアプリを終了して、次のフォルダーを手動で削除してください。\n\n{AppPaths.Root}",
            "AI Multi Browser", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    /// <summary>全アカウントのログイン状態・Cookie・キャッシュ・設定・ログを削除し、初期状態で起動し直す。</summary>
    public void WipeAllDataAndRestart()
    {
        if (!DataCleaner.StartSelf(DataCleaner.WipeDataArg))
        {
            MessageBox.Show("データ削除の処理を開始できませんでした。", "AI Multi Browser",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        Logger.Info("全データ削除のため終了");
        ShutdownWithoutSaving();
    }

    /// <summary>設定を保存せずに終了する（終了後に後処理用プロセスがデータを削除する）。</summary>
    private void ShutdownWithoutSaving()
    {
        _shuttingDown = true;
        _saveTimer?.Stop();
        Shutdown();
    }

    // ───────── 起動時の復元 ─────────

    private void RestoreWindows()
    {
        if (Settings.Accounts.Count == 0)
        {
            CreateAccount("メイン");
            SaveSettings();
        }
        var accounts = Settings.Accounts.ToDictionary(a => a.Id);

        if (Settings.Startup.Mode == StartupModes.SpecificAccount)
        {
            var account = Settings.Startup.AccountId is { } id && accounts.TryGetValue(id, out var a)
                ? a : Settings.Accounts.OrderBy(x => x.Order).First();
            var w = CreateWindow(Settings.Windows.FirstOrDefault());
            w.AddTab(account);
            w.Show();
            return;
        }

        var sessions = Settings.Windows.Where(s => s.Tabs.Count > 0).ToList();
        if (sessions.Count == 0)
        {
            var w = CreateWindow(null);
            w.AddTab(Settings.Accounts.OrderBy(x => x.Order).First());
            w.Show();
            return;
        }

        // sessions[0] が前回最後に使っていたウィンドウ。そのアクティブタブを最初に読み込む。
        // 他のタブはタブを選んだときに読み込む（遅延読み込み）。
        var restored = new List<MainWindow>();
        foreach (var session in sessions)
        {
            BrowserTab? active = null;
            MainWindow? w = null;
            foreach (var id in session.Tabs)
            {
                if (!accounts.TryGetValue(id, out var account)) continue;
                w ??= CreateWindow(session);
                var tab = w.AddTab(account, activate: false);
                if (id == session.ActiveTab) active = tab;
            }
            if (w is null) continue;
            w.ActivateTab(active ?? w.Tabs[0]);   // 読み込み開始は前回最後のウィンドウから
            restored.Add(w);
        }
        // 前回最後に使っていたウィンドウが最前面になるよう、逆順に表示する
        for (int i = restored.Count - 1; i >= 0; i--) restored[i].Show();
        restored.FirstOrDefault()?.Activate();
    }

    // ───────── ウィンドウ管理 ─────────

    private MainWindow CreateWindow(WindowSession? session)
    {
        var w = new MainWindow(session);
        _windows.Add(w);
        return w;
    }

    public void OnMainWindowActivated(MainWindow w)
    {
        if (_windows.Remove(w)) _windows.Insert(0, w);
        MarkSessionDirty();
    }

    public void OnMainWindowClosing(MainWindow w)
    {
        if (_windows.Count(x => x != w) == 0)
        {
            // 最後のウィンドウ：このウィンドウの状態を保存して終了する
            SaveSession();
            _shuttingDown = true;
        }
    }

    public void OnMainWindowClosed(MainWindow w)
    {
        _windows.Remove(w);
        if (_settingsWindow?.Owner == w) _settingsWindow.Close();
        if (_windows.Count == 0)
        {
            _shuttingDown = true;
            Shutdown();
        }
        else
        {
            SaveSession();
        }
    }

    public void MarkSessionDirty()
    {
        if (_shuttingDown || _saveTimer is null) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveSession()
    {
        if (_shuttingDown) return;
        var sessions = _windows.Where(w => w.Tabs.Count > 0).Select(w => w.GetSession()).ToList();
        if (sessions.Count > 0) Settings.Windows = sessions;
        SettingsStore.Save(Settings);
    }

    public void SaveSettings() => SaveSession();

    public BrowserTab? FindTab(string accountId) =>
        _windows.Select(w => w.FindTab(accountId)).FirstOrDefault(t => t is not null);

    /// <summary>アカウントを開く。既にどこかで開いていればそのタブへ切り替える（同じアカウントは1タブのみ）。</summary>
    public void OpenAccount(AccountInfo account, MainWindow target)
    {
        var existing = FindTab(account.Id);
        if (existing is not null)
        {
            var w = existing.Owner;
            w.ActivateTab(existing);
            if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
            w.Activate();
            return;
        }
        target.AddTab(account);
        target.Activate();
    }

    public void MoveTabToNewWindow(BrowserTab tab)
    {
        var source = tab.Owner;
        var account = tab.Account;
        var url = tab.CurrentUrl;
        var bounds = source.GetSession().Bounds;

        source.CloseTab(tab, closeWindowIfEmpty: false);
        var w = CreateWindow(new WindowSession
        {
            Bounds = new WindowBounds { X = bounds.X + 40, Y = bounds.Y + 40, Width = bounds.Width, Height = bounds.Height },
        });
        w.AddTab(account, url);
        w.Show();
        w.Activate();
        if (source.Tabs.Count == 0) source.Close();
        MarkSessionDirty();
    }

    public void ShowSettings(MainWindow owner)
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(owner);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    // ───────── アカウント管理 ─────────

    private AccountInfo CreateAccount(string name, AiService? service = null)
    {
        var account = new AccountInfo
        {
            Name = name,
            Order = Settings.Accounts.Count,
            Service = (service ?? AiService.ChatGpt).Id,
        };
        Settings.Accounts.Add(account);
        return account;
    }

    public void AddAccountInteractive(MainWindow target, Window? owner = null)
    {
        string SuggestName(AiService service)
        {
            var n = Settings.Accounts.Count(a => a.ServiceInfo == service) + 1;
            while (Settings.Accounts.Any(a => a.Name == $"{service.DisplayName} {n}")) n++;
            return $"{service.DisplayName} {n}";
        }
        var result = AddAccountDialog.Show(owner ?? target, SuggestName);
        if (result is null) return;
        var (name, service) = result.Value;

        var account = CreateAccount(name, service);
        Logger.Info($"アカウントを追加 (id={account.Id}, service={service.Id})");
        NotifyAccountsChanged();
        OpenAccount(account, target);
    }

    public void RenameAccount(AccountInfo account, string name)
    {
        account.Name = name.Trim();
        if (account.TabName == account.Name) account.TabName = null;
        NotifyAccountsChanged(account);
    }

    /// <summary>タブ名を設定する。null・空欄・アカウント名と同じならアカウント名の表示に戻す。</summary>
    public void SetTabName(AccountInfo account, string? tabName)
    {
        tabName = tabName?.Trim();
        account.TabName = string.IsNullOrEmpty(tabName) || tabName == account.Name ? null : tabName;
        NotifyAccountsChanged(account);
    }

    public void MoveAccount(AccountInfo account, int delta)
    {
        var list = Settings.Accounts.OrderBy(a => a.Order).ToList();
        var i = list.IndexOf(account);
        var j = i + delta;
        if (i < 0 || j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        for (int k = 0; k < list.Count; k++) list[k].Order = k;
        Settings.Accounts = list;
        NotifyAccountsChanged();
    }

    public async void DeleteAccount(AccountInfo account, Window owner)
    {
        var r = MessageBox.Show(owner,
            $"アカウント「{account.Name}」を削除しますか？\n\n" +
            "このアカウントのログイン状態・Cookie・キャッシュなどのデータも削除されます。\nこの操作は元に戻せません。",
            "アカウントの削除", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (r != MessageBoxResult.Yes) return;

        // 開いているタブを閉じる（ウィンドウが空になる場合は別のアカウントを開いて残す）
        var tab = FindTab(account.Id);
        MainWindow? emptied = null;
        if (tab is not null)
        {
            var w = tab.Owner;
            w.CloseTab(tab, closeWindowIfEmpty: false);
            if (w.Tabs.Count == 0) emptied = w;
        }

        Settings.Accounts.Remove(account);
        for (int k = 0; k < Settings.Accounts.Count; k++) Settings.Accounts[k].Order = k;
        if (Settings.Startup.AccountId == account.Id) Settings.Startup.AccountId = null;
        foreach (var s in Settings.Windows) s.Tabs.Remove(account.Id);

        if (emptied is not null)
        {
            var next = Settings.Accounts.OrderBy(a => a.Order).FirstOrDefault(a => FindTab(a.Id) is null)
                       ?? (Settings.Accounts.Count == 0 ? CreateAccount("メイン") : null);
            if (next is not null) emptied.AddTab(next);
            else emptied.Close();
        }

        Logger.Info($"アカウントを削除 (id={account.Id})");
        NotifyAccountsChanged();
        await DeleteProfileAsync(account.Id);
    }

    /// <summary>アカウントの WebView2 プロファイル（ログイン状態等）を削除する。</summary>
    private async Task DeleteProfileAsync(string accountId)
    {
        var host = _windows.FirstOrDefault();
        if (host is null) return;
        try
        {
            var env = await BrowserEnvironment.GetAsync();
            var hwnd = new WindowInteropHelper(host).EnsureHandle();
            var controller = await env.CreateCoreWebView2ControllerAsync(hwnd,
                BrowserEnvironment.CreateControllerOptions(env, accountId));
            controller.IsVisible = false;
            // 削除予約。プロファイルのフォルダーはブラウザプロセスの終了時（または次回起動時）に消える。
            controller.CoreWebView2.Profile.Delete();
            try { controller.Close(); } catch { }
            Logger.Info($"プロファイルを削除 (id={accountId})");
        }
        catch (Exception ex)
        {
            Logger.Error($"プロファイルの削除に失敗 (id={accountId})", ex);
        }
    }

    private void NotifyAccountsChanged(AccountInfo? changed = null)
    {
        foreach (var w in _windows)
        {
            if (changed is not null) w.RefreshAccount(changed);
        }
        SaveSettings();
        AccountsChanged?.Invoke();
    }
}
