using System.Reflection;
using System.Windows;
using System.Windows.Media;
using AIMultiBrowser.Models;
using AIMultiBrowser.Services;

namespace AIMultiBrowser.Views;

public partial class SettingsWindow : Window
{
    private readonly MainWindow _mainWindow;
    private bool _loading;

    private sealed record AccountRow(AccountInfo Account, string Name, string Detail, Brush Brush);

    public SettingsWindow(MainWindow owner)
    {
        InitializeComponent();
        Owner = owner;
        _mainWindow = owner;

        var assembly = Assembly.GetExecutingAssembly();
        var version = assembly.GetName().Version;
        var copyright = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;
        VersionText.Text = $"AI Multi Browser  バージョン {version?.ToString(3)}" +
                           (BrowserEnvironment.GetRuntimeVersion() is { } rt ? $"  /  WebView2 {rt}" : "");
        CopyrightText.Text = $"{copyright}  ―  MIT License";

        App.Instance.AccountsChanged += Reload;
        Closed += (_, _) => App.Instance.AccountsChanged -= Reload;
        Reload();
    }

    private App AppInst => App.Instance;

    private void Reload()
    {
        _loading = true;
        var selectedId = (AccountList.SelectedItem as AccountRow)?.Account.Id;
        var accounts = AppInst.Settings.Accounts.OrderBy(a => a.Order).ToList();
        var rows = accounts.Select(a => new AccountRow(a, a.Name,
            a.ServiceInfo.DisplayName + (string.IsNullOrWhiteSpace(a.TabName) ? "" : $"（タブ名: {a.TabName}）"),
            BrowserTab.BrushFrom(a.ServiceInfo.Color))).ToList();
        AccountList.ItemsSource = rows;
        AccountList.SelectedItem = rows.FirstOrDefault(r => r.Account.Id == selectedId);

        var startup = AppInst.Settings.Startup;
        StartupAccountCombo.ItemsSource = accounts;
        StartupAccountCombo.SelectedItem = accounts.FirstOrDefault(a => a.Id == startup.AccountId) ?? accounts.FirstOrDefault();
        RestoreRadio.IsChecked = startup.Mode != StartupModes.SpecificAccount;
        SpecificRadio.IsChecked = startup.Mode == StartupModes.SpecificAccount;
        GpuCheck.IsChecked = AppInst.Settings.GpuEnabled;
        _loading = false;
        UpdateButtons();
    }

    private AccountInfo? Selected => (AccountList.SelectedItem as AccountRow)?.Account;

    private void UpdateButtons()
    {
        var hasSel = Selected is not null;
        var index = AccountList.SelectedIndex;
        OpenButton.IsEnabled = RenameButton.IsEnabled = DeleteButton.IsEnabled = hasSel;
        UpButton.IsEnabled = hasSel && index > 0;
        DownButton.IsEnabled = hasSel && index < AccountList.Items.Count - 1;
        StartupAccountCombo.IsEnabled = SpecificRadio.IsChecked == true;
    }

    private void AccountList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => UpdateButtons();

    private void Add_Click(object sender, RoutedEventArgs e) => AppInst.AddAccountInteractive(_mainWindow, owner: this);

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } a) AppInst.OpenAccount(a, _mainWindow);
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } a) return;
        var name = InputDialog.Show(this, "アカウント名を変更", "アカウント名を入力してください。", a.Name);
        if (!string.IsNullOrWhiteSpace(name)) AppInst.RenameAccount(a, name);
    }

    private void Up_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } a) AppInst.MoveAccount(a, -1);
    }

    private void Down_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } a) AppInst.MoveAccount(a, +1);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is { } a) AppInst.DeleteAccount(a, this);
    }

    private void Startup_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || !IsLoaded) { UpdateButtons(); return; }
        var startup = AppInst.Settings.Startup;
        startup.Mode = SpecificRadio.IsChecked == true ? StartupModes.SpecificAccount : StartupModes.RestoreLastSession;
        startup.AccountId = (StartupAccountCombo.SelectedItem as AccountInfo)?.Id;
        AppInst.SaveSettings();
        UpdateButtons();
    }

    private void Gpu_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || !IsLoaded) return;
        AppInst.Settings.GpuEnabled = GpuCheck.IsChecked == true;
        AppInst.SaveSettings();
        MessageBox.Show(this, "GPU アクセラレーションの設定は、アプリを再起動すると反映されます。", "設定",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void WipeData_Click(object sender, RoutedEventArgs e)
    {
        var r = MessageBox.Show(this,
            "すべてのデータを削除しますか？\n\n" +
            "・全アカウントのログイン状態・Cookie・キャッシュ・サイトデータ\n" +
            "・登録したアカウントと設定\n" +
            "・ログ\n\n" +
            "アプリはいったん終了し、初期状態で起動し直します。\nこの操作は元に戻せません。",
            "すべてのデータを削除", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (r == MessageBoxResult.Yes) AppInst.WipeAllDataAndRestart();
    }

    private void License_Click(object sender, RoutedEventArgs e)
    {
        var text = ReadResource("AIMultiBrowser.LICENSE") +
                   "\n\n" + new string('=', 72) + "\n\n" +
                   ReadResource("AIMultiBrowser.THIRD-PARTY-NOTICES.md");
        TextViewerDialog.Show(this, "ライセンス情報 - AI Multi Browser", text);
    }

    private static string ReadResource(string name)
    {
        using var stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream(name);
        if (stream is null) return $"（{name} が見つかりません）";
        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
