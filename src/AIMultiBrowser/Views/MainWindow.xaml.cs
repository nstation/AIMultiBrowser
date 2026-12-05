using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AIMultiBrowser.Models;
using AIMultiBrowser.Services;

namespace AIMultiBrowser.Views;

public partial class MainWindow : Window
{
    private const string AppName = "AI Multi Browser";

    private Point _dragStart;
    private BrowserTab? _dragCandidate;

    public ObservableCollection<BrowserTab> Tabs { get; } = new();
    public BrowserTab? ActiveTab { get; private set; }

    public MainWindow(WindowSession? session = null)
    {
        InitializeComponent();
        TabStrip.ItemsSource = Tabs;
        Tabs.CollectionChanged += (_, _) => App.Instance.MarkSessionDirty();

        if (session is not null)
        {
            ApplyBounds(session.Bounds, session.Maximized);
        }
        else
        {
            // 初回：作業領域に収まるサイズで中央に表示
            var area = SystemParameters.WorkArea;
            Width = Math.Min(1200, area.Width * 0.9);
            Height = Math.Min(800, area.Height * 0.9);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        SourceInitialized += (_, _) => UpdateCaptionState();
        Activated += (_, _) => App.Instance.OnMainWindowActivated(this);
        Closing += (_, e) => App.Instance.OnMainWindowClosing(this);
        Closed += (_, _) =>
        {
            foreach (var t in Tabs) t.Dispose();
            Tabs.Clear();
            ContentHost.Children.Clear();
            App.Instance.OnMainWindowClosed(this);
        };
    }

    // ───────── タブ操作 ─────────

    public BrowserTab AddTab(AccountInfo account, string? initialUrl = null, bool activate = true, int index = -1)
    {
        var tab = new BrowserTab(this, account, initialUrl);
        if (index < 0 || index > Tabs.Count) Tabs.Add(tab);
        else Tabs.Insert(index, tab);
        ContentHost.Children.Add(tab.View);
        if (activate) ActivateTab(tab);
        return tab;
    }

    public void ActivateTab(BrowserTab tab)
    {
        if (!Tabs.Contains(tab)) return;
        if (ActiveTab == tab)
        {
            tab.Show();
            return;
        }
        var previous = ActiveTab;
        ActiveTab = tab;
        tab.Show();          // 先に表示してから前のタブを隠す（ちらつき防止）
        previous?.Hide();
        UpdateTitle();
        BringTabIntoView(tab);
        App.Instance.MarkSessionDirty();
    }

    public BrowserTab? FindTab(string accountId) => Tabs.FirstOrDefault(t => t.Account.Id == accountId);

    /// <summary>タブを閉じる（アカウントは削除しない）</summary>
    public void CloseTab(BrowserTab tab, bool closeWindowIfEmpty = true)
    {
        var index = Tabs.IndexOf(tab);
        if (index < 0) return;

        if (ActiveTab == tab)
        {
            ActiveTab = null;
            var next = Tabs.Count > 1 ? Tabs[index == Tabs.Count - 1 ? index - 1 : index + 1] : null;
            if (next is not null) ActivateTab(next);
        }
        Tabs.Remove(tab);
        ContentHost.Children.Remove(tab.View);
        tab.Dispose();   // 閉じたタブの WebView2 は速やかに破棄
        UpdateTitle();

        if (Tabs.Count == 0 && closeWindowIfEmpty) Close();
    }

    public void RefreshAccount(AccountInfo account)
    {
        var tab = FindTab(account.Id);
        if (tab is null) return;
        tab.RefreshAccountInfo();
        if (tab == ActiveTab) UpdateTitle();
    }

    private void UpdateTitle()
    {
        Title = ActiveTab is null ? AppName : $"{AppName} - {ActiveTab.DisplayName}";
    }

    private void BringTabIntoView(BrowserTab tab)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (TabStrip.ItemContainerGenerator.ContainerFromItem(tab) is FrameworkElement fe)
                fe.BringIntoView();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // ───────── セッション ─────────

    public WindowSession GetSession()
    {
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        if (bounds.IsEmpty) bounds = new Rect(Left, Top, Width, Height);
        return new WindowSession
        {
            Bounds = new WindowBounds { X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height },
            Maximized = WindowState == WindowState.Maximized,
            Tabs = Tabs.Select(t => t.Account.Id).ToList(),
            ActiveTab = ActiveTab?.Account.Id,
        };
    }

    public void ApplyBounds(WindowBounds b, bool maximized)
    {
        var width = Math.Max(MinWidth, b.Width);
        var height = Math.Max(MinHeight, b.Height);
        // 画面外（モニター構成の変更など）に出ないよう補正
        var vsLeft = SystemParameters.VirtualScreenLeft;
        var vsTop = SystemParameters.VirtualScreenTop;
        var vsRight = vsLeft + SystemParameters.VirtualScreenWidth;
        var vsBottom = vsTop + SystemParameters.VirtualScreenHeight;
        var x = b.X;
        var y = b.Y;
        if (x + 100 > vsRight || x + width - 100 < vsLeft) x = vsLeft + 100;
        if (y < vsTop || y + 40 > vsBottom) y = vsTop + 100;

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = x;
        Top = y;
        Width = Math.Min(width, SystemParameters.VirtualScreenWidth);
        Height = Math.Min(height, SystemParameters.VirtualScreenHeight);
        if (maximized) WindowState = WindowState.Maximized;
    }

    // ───────── キーボード ─────────

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;

        // 再読み込み（画面が固まったときの復旧手段）
        if ((key == Key.F5 && mods == ModifierKeys.None) || (key == Key.R && mods == ModifierKeys.Control))
        {
            ActiveTab?.Reload();
            e.Handled = true;
        }
        else if (key == Key.Tab && (mods & ModifierKeys.Control) != 0 && Tabs.Count > 1 && ActiveTab is not null)
        {
            var step = (mods & ModifierKeys.Shift) != 0 ? -1 : 1;
            var i = (Tabs.IndexOf(ActiveTab) + step + Tabs.Count) % Tabs.Count;
            ActivateTab(Tabs[i]);
            e.Handled = true;
        }
        else if (BrowserEnvironment.DevToolsEnabled &&
                 (key == Key.F12 || (key == Key.I && mods == (ModifierKeys.Control | ModifierKeys.Shift))))
        {
            ActiveTab?.OpenDevTools();
            e.Handled = true;
        }
    }

    // ───────── タブバー ─────────

    // ───────── タイトルバー（WindowChrome） ─────────

    /// <summary>タブが多いときも、タブバーの右端にウィンドウのドラッグ用に残す幅</summary>
    private const double DragAreaMinWidth = 48;

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void MaximizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
        else SystemCommands.MaximizeWindow(this);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    private void Window_StateChanged(object? sender, EventArgs e) => UpdateCaptionState();

    private void UpdateCaptionState()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = maximized ? "元に戻す" : "最大化";
        System.Windows.Automation.AutomationProperties.SetName(MaximizeButton, (string)MaximizeButton.ToolTip);
        // WindowChrome のウィンドウは最大化すると画面の外へリサイズ枠の分はみ出すので、その分を内側に寄せる
        RootPanel.Margin = maximized ? GetMaximizedOverhang() : new Thickness(0);
    }

    /// <summary>最大化時に画面外へはみ出す枠の幅（リサイズ枠＋パディング枠）を DIP で返す</summary>
    private Thickness GetMaximizedOverhang()
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var dpi = hwnd == IntPtr.Zero ? 96u : GetDpiForWindow(hwnd);
        if (dpi == 0) dpi = 96;
        const int SM_CXFRAME = 32, SM_CYFRAME = 33, SM_CXPADDEDBORDER = 92;
        var padded = GetSystemMetricsForDpi(SM_CXPADDEDBORDER, dpi);
        var scale = 96.0 / dpi;
        var x = (GetSystemMetricsForDpi(SM_CXFRAME, dpi) + padded) * scale;
        var y = (GetSystemMetricsForDpi(SM_CYFRAME, dpi) + padded) * scale;
        return new Thickness(x, y, x, y);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    private void TabArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // ＋ボタンをタブの直後に置きつつ、はみ出した分はスクロールさせる
        if (TabArea.Parent is Grid grid)
        {
            // 右側に、ウィンドウをドラッグするための空き（DragAreaMinWidth）を必ず残す
            var available = grid.ColumnDefinitions[0].ActualWidth - AddButton.ActualWidth - AddButton.Margin.Left - DragAreaMinWidth;
            TabScroller.MaxWidth = Math.Max(0, available);
        }
    }

    private void TabScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        TabScroller.ScrollToHorizontalOffset(TabScroller.HorizontalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    private static BrowserTab? TabFrom(object sender) => (sender as FrameworkElement)?.DataContext as BrowserTab;

    private static bool IsInsideButton(DependencyObject? d)
    {
        while (d is not null && d is not Border { Name: "TabBorder" })
        {
            if (d is Button) return true;
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return false;
    }

    private void Tab_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        var tab = TabFrom(sender);
        if (tab is null) return;
        ActivateTab(tab);
        _dragStart = e.GetPosition(TabStrip);
        _dragCandidate = tab;
    }

    private void Tab_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCandidate is null || e.LeftButton != MouseButtonState.Pressed)
        {
            _dragCandidate = null;
            return;
        }
        var pos = e.GetPosition(TabStrip);
        if (Math.Abs(pos.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;

        var tab = _dragCandidate;
        _dragCandidate = null;
        DragDrop.DoDragDrop((DependencyObject)sender, new DataObject(typeof(BrowserTab), tab), DragDropEffects.Move);
        App.Instance.MarkSessionDirty();
    }

    private void Tab_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        if (e.Data.GetData(typeof(BrowserTab)) is not BrowserTab dragged || !Tabs.Contains(dragged)) return;
        e.Effects = DragDropEffects.Move;
        var target = TabFrom(sender);
        if (target is null || target == dragged) return;
        var from = Tabs.IndexOf(dragged);
        var to = Tabs.IndexOf(target);
        if (from >= 0 && to >= 0) Tabs.Move(from, to);
        e.Handled = true;
    }

    private void Tab_Drop(object sender, DragEventArgs e) => e.Handled = true;

    private void Tab_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = null;
        if (e.ChangedButton == MouseButton.Middle && TabFrom(sender) is { } tab)
        {
            CloseTab(tab);
            e.Handled = true;
        }
    }

    private void TabClose_Click(object sender, RoutedEventArgs e)
    {
        if (TabFrom(sender) is { } tab) CloseTab(tab);
        e.Handled = true;
    }

    private void Tab_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (TabFrom(sender) is not { } tab) return;
        var menu = BuildTabMenu(tab);
        menu.PlacementTarget = (UIElement)sender;
        menu.IsOpen = true;
        e.Handled = true;
    }

    private ContextMenu BuildTabMenu(BrowserTab tab)
    {
        var app = App.Instance;
        var account = tab.Account;
        var menu = new ContextMenu();

        menu.Items.Add(MenuItem("タブ名を変更...", () =>
        {
            var name = InputDialog.Show(this, "タブ名を変更",
                "タブに表示する名前を入力してください。\n空欄にするとアカウント名を表示します。", account.DisplayName);
            if (name is not null) app.SetTabName(account, name);
        }));
        menu.Items.Add(MenuItem("タブ名を元に戻す", () => app.SetTabName(account, null),
            enabled: !string.IsNullOrWhiteSpace(account.TabName)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("アカウント名を変更...", () =>
        {
            var name = InputDialog.Show(this, "アカウント名を変更", "アカウント名を入力してください。", account.Name);
            if (!string.IsNullOrWhiteSpace(name)) app.RenameAccount(account, name);
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("新しいウィンドウで開く", () => app.MoveTabToNewWindow(tab), enabled: Tabs.Count > 1));
        menu.Items.Add(MenuItem("再読み込み", tab.Reload));
        menu.Items.Add(MenuItem("タブを閉じる", () => CloseTab(tab)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("アカウントを削除...", () => app.DeleteAccount(account, this)));
        return menu;
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var app = App.Instance;
        var menu = new ContextMenu { PlacementTarget = AddButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };

        foreach (var account in app.Settings.Accounts.OrderBy(a => a.Order))
        {
            var openIn = app.FindTab(account.Id);
            var item = MenuItem($"{account.Name}（{account.ServiceInfo.DisplayName}）", () => app.OpenAccount(account, this));
            item.Icon = new Ellipse
            {
                Width = 10, Height = 10,
                Fill = BrowserTab.BrushFrom(account.ServiceInfo.Color),
            };
            if (openIn is not null)
            {
                item.IsChecked = true;
                item.ToolTip = "開いているタブへ切り替えます";
            }
            menu.Items.Add(item);
        }
        if (menu.Items.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("新しいアカウントを追加...", () => app.AddAccountInteractive(this)));
        menu.IsOpen = true;
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => App.Instance.ShowSettings(this);

    private static MenuItem MenuItem(string header, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += (_, _) => action();
        return item;
    }
}
