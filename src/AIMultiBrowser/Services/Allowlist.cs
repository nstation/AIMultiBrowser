using System.IO;
using System.Text.Json;

namespace AIMultiBrowser.Services;

/// <summary>アプリ内でのトップレベルのページ移動を許可するドメイン（サブドメインを含む）。</summary>
public sealed class Allowlist
{
    private readonly string[] _domains;

    private Allowlist(IEnumerable<string> domains)
    {
        _domains = domains
            .Select(d => d.Trim().TrimStart('.').ToLowerInvariant())
            .Where(d => d.Length > 0)
            .Distinct()
            .ToArray();
    }

    public static Allowlist Load()
    {
        try
        {
            if (!File.Exists(AppPaths.AllowlistFile))
            {
                using var defaults = OpenDefaults();
                using var file = File.Open(AppPaths.AllowlistFile, FileMode.CreateNew);
                defaults.CopyTo(file);
            }

            using var config = File.OpenRead(AppPaths.AllowlistFile);
            return Read(config);
        }
        catch (Exception ex)
        {
            Logger.Error("allowlist.json の読み込みに失敗。既定値を使用します", ex);
        }

        using var fallback = OpenDefaults();
        return Read(fallback);
    }

    private static Stream OpenDefaults() =>
        typeof(Allowlist).Assembly.GetManifestResourceStream("AIMultiBrowser.allowlist.default.json")
        ?? throw new InvalidOperationException("組み込みの既定の許可リストが見つかりません。");

    private static Allowlist Read(Stream input)
    {
        using var doc = JsonDocument.Parse(input);
        var config = doc.RootElement;
        var domains = config.GetProperty("domains").EnumerateArray()
            .Select(e => e.GetString() ?? "").ToArray();
        return new Allowlist(domains);
    }

    public bool IsAllowed(Uri? uri)
    {
        if (uri is null) return false;
        if (uri.Scheme == "about") return true; // about:blank
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return false;
        var host = uri.IdnHost.ToLowerInvariant();
        foreach (var d in _domains)
        {
            if (host == d || host.EndsWith("." + d, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public bool IsAllowed(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && IsAllowed(u);
}
