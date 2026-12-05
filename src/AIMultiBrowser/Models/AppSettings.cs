using System.Text.Json.Serialization;

namespace AIMultiBrowser.Models;

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public StartupSettings Startup { get; set; } = new();
    public bool GpuEnabled { get; set; } = true;
    public List<AccountInfo> Accounts { get; set; } = new();
    public List<WindowSession> Windows { get; set; } = new();
}

public sealed class StartupSettings
{
    /// <summary>"restoreLastSession" または "specificAccount"</summary>
    public string Mode { get; set; } = StartupModes.RestoreLastSession;
    public string? AccountId { get; set; }
}

public static class StartupModes
{
    public const string RestoreLastSession = "restoreLastSession";
    public const string SpecificAccount = "specificAccount";
}

public sealed class AccountInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString("D");
    public string Name { get; set; } = "";
    public string? TabName { get; set; }
    public int Order { get; set; }

    /// <summary>AI サービスの ID（"chatgpt" / "claude" / "gemini"）</summary>
    public string Service { get; set; } = AiService.ChatGpt.Id;

    /// <summary>マイク権限の記憶。null=未確認, true=許可, false=拒否</summary>
    public bool? MicrophoneAllowed { get; set; }

    [JsonIgnore]
    public string DisplayName => string.IsNullOrWhiteSpace(TabName) ? Name : TabName!;

    [JsonIgnore]
    public AiService ServiceInfo => AiService.FromId(Service);
}

public sealed class WindowSession
{
    public WindowBounds Bounds { get; set; } = new();
    public bool Maximized { get; set; }
    public List<string> Tabs { get; set; } = new();
    public string? ActiveTab { get; set; }
}

public sealed class WindowBounds
{
    public double X { get; set; } = 100;
    public double Y { get; set; } = 100;
    public double Width { get; set; } = 1200;
    public double Height { get; set; } = 800;
}
