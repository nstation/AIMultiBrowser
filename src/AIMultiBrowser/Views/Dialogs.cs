using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AIMultiBrowser.Models;

namespace AIMultiBrowser.Views;

/// <summary>1行入力ダイアログ</summary>
public static class InputDialog
{
    /// <returns>OK なら入力文字列（空文字を含む）、キャンセルなら null</returns>
    public static string? Show(Window? owner, string title, string prompt, string initial)
    {
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 8, 0, 16), Padding = new Thickness(4), MaxLength = 50 };
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "キャンセル", Width = 80, IsCancel = true };
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.Height,
            Width = 380,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap },
                    box,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
                },
            },
        };
        ok.Click += (_, _) => window.DialogResult = true;
        window.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return window.ShowDialog() == true ? box.Text.Trim() : null;
    }
}

/// <summary>アカウントの追加ダイアログ（サービスと名前を選ぶ）</summary>
public static class AddAccountDialog
{
    /// <param name="suggestName">サービスごとの名前の候補を返す</param>
    /// <returns>OK なら（名前, サービス）、キャンセルなら null</returns>
    public static (string Name, AiService Service)? Show(Window? owner, Func<AiService, string> suggestName)
    {
        var combo = new ComboBox
        {
            ItemsSource = AiService.All,
            SelectedItem = AiService.ChatGpt,
            Margin = new Thickness(0, 6, 0, 12),
            Padding = new Thickness(4, 3, 4, 3),
        };
        var box = new TextBox { Text = suggestName(AiService.ChatGpt), Margin = new Thickness(0, 6, 0, 8), Padding = new Thickness(4), MaxLength = 50 };
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 16) };
        var ok = new Button { Content = "OK", Width = 80, IsDefault = true, Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "キャンセル", Width = 80, IsCancel = true };

        // 名前を手で変えていなければ、サービスに合わせて候補を差し替える
        var lastSuggested = box.Text;
        void UpdateForService()
        {
            var service = (AiService)combo.SelectedItem;
            hint.Text = $"追加後に表示される {service.DisplayName} の画面でログインします。";
            if (box.Text == lastSuggested)
            {
                box.Text = lastSuggested = suggestName(service);
            }
        }
        combo.SelectionChanged += (_, _) => UpdateForService();
        UpdateForService();

        var window = new Window
        {
            Title = "アカウントを追加",
            SizeToContent = SizeToContent.Height,
            Width = 380,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Children =
                {
                    new TextBlock { Text = "サービス" },
                    combo,
                    new TextBlock { Text = "アカウント名" },
                    box,
                    hint,
                    new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
                },
            },
        };
        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(box.Text))
            {
                MessageBox.Show(window, "アカウント名を入力してください。", "アカウントを追加");
                return;
            }
            window.DialogResult = true;
        };
        window.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return window.ShowDialog() == true ? (box.Text.Trim(), (AiService)combo.SelectedItem) : null;
    }
}

/// <summary>読み取り専用の長文表示ダイアログ（ライセンス情報など）</summary>
public static class TextViewerDialog
{
    public static void Show(Window? owner, string title, string text)
    {
        var box = new TextBox
        {
            Text = text,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas, Yu Gothic UI"),
            Padding = new Thickness(4),
        };
        var close = new Button { Content = "閉じる", Width = 90, IsCancel = true, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var panel = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(close, Dock.Bottom);
        panel.Children.Add(close);
        panel.Children.Add(box);
        var window = new Window
        {
            Title = title,
            Width = 640,
            Height = 560,
            MinWidth = 400,
            MinHeight = 300,
            ShowInTaskbar = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner,
            Content = panel,
        };
        close.Click += (_, _) => window.Close();
        window.ShowDialog();
    }
}

