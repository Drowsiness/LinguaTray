using System.Text.Json.Serialization;

namespace LinguaTray;

public enum TranslationDirection
{
    Auto,
    EnglishToChinese,
    ChineseToEnglish
}

public enum AppThemeMode
{
    Light,
    Dark
}

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; } = true;
    public bool ShowSelectionButton { get; set; } = true;
    public string HotKey { get; set; } = "Control+Alt+T";
    public AppThemeMode Theme { get; set; } = AppThemeMode.Light;
    public Dictionary<string, bool> EnabledProviders { get; set; } = ProviderCatalog.All
        .ToDictionary(provider => provider.Id, _ => true, StringComparer.OrdinalIgnoreCase);

    public bool IsProviderEnabled(string id) => EnabledProviders.TryGetValue(id, out var enabled)
        ? enabled
        : ProviderCatalog.All.Any(provider => string.Equals(provider.Id, id, StringComparison.OrdinalIgnoreCase));
}

public sealed class ProviderSecrets
{
    public string YoudaoAppKey { get; set; } = "";
    public string YoudaoAppSecret { get; set; } = "";
    public string CaiyunToken { get; set; } = "";
    public string BaiduAppId { get; set; } = "";
    public string BaiduAppSecret { get; set; } = "";
    public string DeepLKey { get; set; } = "";
    public string MicrosoftKey { get; set; } = "";
    public string MicrosoftRegion { get; set; } = "";
    public string GoogleKey { get; set; } = "";
}

public sealed record ProviderInfo(string Id, string Name, string Description);

public static class ProviderCatalog
{
    public static readonly IReadOnlyList<ProviderInfo> All =
    [
        new("caiyun", "彩云小译", "API 令牌"),
        new("baidu", "百度翻译", "APP ID 和密钥"),
        new("youdao", "有道翻译", "应用 ID 和应用密钥"),
        new("deepl", "DeepL", "API 密钥"),
        new("microsoft", "Microsoft Translator", "API 密钥和区域（视资源类型而定）"),
        new("google", "Google 翻译", "Google Cloud Translation v2 API 密钥")
    ];
}
