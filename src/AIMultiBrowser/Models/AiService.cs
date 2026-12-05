namespace AIMultiBrowser.Models;

/// <summary>アカウントごとに選べる AI サービス。</summary>
/// <param name="Color">サービスのイメージカラー。タブの丸印に使う。</param>
public sealed record AiService(string Id, string DisplayName, string StartUrl, string Color)
{
    public static readonly AiService ChatGpt = new("chatgpt", "ChatGPT", "https://chatgpt.com/", "#10A37F");
    public static readonly AiService Claude = new("claude", "Claude", "https://claude.ai/", "#D97757");
    public static readonly AiService Gemini = new("gemini", "Gemini", "https://gemini.google.com/app", "#4285F4");

    public static readonly IReadOnlyList<AiService> All = new[] { ChatGpt, Claude, Gemini };

    /// <summary>ID から取得する。未設定・不明な ID は ChatGPT とみなす（設定ファイルを手で編集した場合など）。</summary>
    public static AiService FromId(string? id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)) ?? ChatGpt;

    public override string ToString() => DisplayName;
}
