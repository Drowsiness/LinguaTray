using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LinguaTray;

internal sealed class TranslationService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    internal async Task<string> TranslateAsync(string providerId, string text, bool chineseToEnglish,
        ProviderSecrets secrets, CancellationToken cancellationToken)
    {
        return providerId switch
        {
            "caiyun" => await TranslateCaiyunAsync(text, chineseToEnglish, secrets.CaiyunToken, cancellationToken),
            "baidu" => await TranslateBaiduAsync(text, chineseToEnglish, secrets, cancellationToken),
            "youdao" => await TranslateYoudaoAsync(text, chineseToEnglish, secrets, cancellationToken),
            "deepl" => await TranslateDeepLAsync(text, chineseToEnglish, secrets.DeepLKey, cancellationToken),
            "microsoft" => await TranslateMicrosoftAsync(text, chineseToEnglish, secrets, cancellationToken),
            "google" => await TranslateGoogleAsync(text, chineseToEnglish, secrets.GoogleKey, cancellationToken),
            _ => throw new InvalidOperationException("未知翻译来源。")
        };
    }

    internal static string MissingCredentialMessage(string providerId, ProviderSecrets secrets) => providerId switch
    {
        "caiyun" when string.IsNullOrWhiteSpace(secrets.CaiyunToken) => "请先在设置中填写彩云 API 令牌。",
        "baidu" when string.IsNullOrWhiteSpace(secrets.BaiduAppId) || string.IsNullOrWhiteSpace(secrets.BaiduAppSecret) => "请先在设置中填写百度翻译 APP ID 和密钥。",
        "youdao" when string.IsNullOrWhiteSpace(secrets.YoudaoAppKey) || string.IsNullOrWhiteSpace(secrets.YoudaoAppSecret) => "请先在设置中填写有道应用 ID 和应用密钥。",
        "deepl" when string.IsNullOrWhiteSpace(secrets.DeepLKey) => "请先在设置中填写 DeepL API 密钥。",
        "microsoft" when string.IsNullOrWhiteSpace(secrets.MicrosoftKey) => "请先在设置中填写 Microsoft Translator API 密钥。",
        "google" when string.IsNullOrWhiteSpace(secrets.GoogleKey) => "请先在设置中填写 Google Cloud Translation API 密钥。",
        _ => ""
    };

    private static async Task<string> TranslateCaiyunAsync(string text, bool chineseToEnglish, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.interpreter.caiyunai.com/v1/translator");
        request.Headers.TryAddWithoutValidation("X-Authorization", "token " + token);
        request.Content = JsonContent(new
        {
            source = text,
            trans_type = chineseToEnglish ? "zh2en" : "en2zh",
            detect = false,
            media = "text"
        });

        using var document = await SendJsonAsync(request, cancellationToken);
        var target = document.RootElement.GetProperty("target");
        if (target.ValueKind == JsonValueKind.Array)
            return string.Join(Environment.NewLine, target.EnumerateArray().Select(item => item.GetString()).Where(item => !string.IsNullOrEmpty(item)));
        return target.GetString() ?? "";
    }

    private static async Task<string> TranslateYoudaoAsync(string text, bool chineseToEnglish, ProviderSecrets secrets, CancellationToken cancellationToken)
    {
        var salt = Guid.NewGuid().ToString("N");
        var currentTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signInput = text.Length <= 20 ? text : text[..10] + text.Length + text[^10..];
        var sign = Sha256(secrets.YoudaoAppKey + signInput + salt + currentTime + secrets.YoudaoAppSecret);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://openapi.youdao.com/api");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["q"] = text,
            ["from"] = chineseToEnglish ? "zh-CHS" : "en",
            ["to"] = chineseToEnglish ? "en" : "zh-CHS",
            ["appKey"] = secrets.YoudaoAppKey,
            ["salt"] = salt,
            ["sign"] = sign,
            ["signType"] = "v3",
            ["curtime"] = currentTime
        });

        using var document = await SendJsonAsync(request, cancellationToken);
        EnsureProviderSuccess(document.RootElement, "errorCode");
        if (!document.RootElement.TryGetProperty("translation", out var translation))
            return "没有返回译文。";
        return translation.ValueKind == JsonValueKind.Array
            ? string.Join(Environment.NewLine, translation.EnumerateArray().Select(item => item.GetString()).Where(item => !string.IsNullOrEmpty(item)))
            : translation.GetString() ?? "";
    }

    private static async Task<string> TranslateBaiduAsync(string text, bool chineseToEnglish, ProviderSecrets secrets, CancellationToken cancellationToken)
    {
        var salt = Guid.NewGuid().ToString("N");
        var sign = Md5(secrets.BaiduAppId + text + salt + secrets.BaiduAppSecret);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://fanyi-api.baidu.com/api/trans/vip/translate");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["q"] = text,
            ["from"] = chineseToEnglish ? "zh" : "en",
            ["to"] = chineseToEnglish ? "en" : "zh",
            ["appid"] = secrets.BaiduAppId,
            ["salt"] = salt,
            ["sign"] = sign
        });

        using var document = await SendJsonAsync(request, cancellationToken);
        EnsureBaiduSuccess(document.RootElement);
        if (!document.RootElement.TryGetProperty("trans_result", out var translations))
            return "百度翻译没有返回译文。";
        return string.Join(Environment.NewLine,
            translations.EnumerateArray().Select(item => item.GetProperty("dst").GetString()).Where(item => !string.IsNullOrEmpty(item)));
    }

    private static async Task<string> TranslateDeepLAsync(string text, bool chineseToEnglish, string apiKey, CancellationToken cancellationToken)
    {
        var host = apiKey.EndsWith(":fx", StringComparison.OrdinalIgnoreCase) ? "api-free.deepl.com" : "api.deepl.com";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://{host}/v2/translate");
        request.Headers.TryAddWithoutValidation("Authorization", "DeepL-Auth-Key " + apiKey);
        request.Content = JsonContent(new
        {
            text = new[] { text },
            target_lang = chineseToEnglish ? "EN" : "ZH",
            source_lang = chineseToEnglish ? "ZH" : "EN"
        });

        using var document = await SendJsonAsync(request, cancellationToken);
        return document.RootElement.GetProperty("translations")[0].GetProperty("text").GetString() ?? "";
    }

    private static async Task<string> TranslateMicrosoftAsync(string text, bool chineseToEnglish, ProviderSecrets secrets, CancellationToken cancellationToken)
    {
        var target = chineseToEnglish ? "en" : "zh-Hans";
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&from={(chineseToEnglish ? "zh-Hans" : "en")}&to={target}");
        request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", secrets.MicrosoftKey);
        if (!string.IsNullOrWhiteSpace(secrets.MicrosoftRegion))
            request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Region", secrets.MicrosoftRegion);
        request.Content = JsonContent(new[] { new { Text = text } });

        using var document = await SendJsonAsync(request, cancellationToken);
        return document.RootElement[0].GetProperty("translations")[0].GetProperty("text").GetString() ?? "";
    }

    private static async Task<string> TranslateGoogleAsync(string text, bool chineseToEnglish, string apiKey, CancellationToken cancellationToken)
    {
        var target = chineseToEnglish ? "en" : "zh-CN";
        var source = chineseToEnglish ? "zh-CN" : "en";
        var url = "https://translation.googleapis.com/language/translate/v2?key=" + Uri.EscapeDataString(apiKey);
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent(new { q = text, source, target, format = "text" })
        };

        using var document = await SendJsonAsync(request, cancellationToken);
        EnsureGoogleSuccess(document.RootElement);
        var result = document.RootElement.GetProperty("data").GetProperty("translations")[0].GetProperty("translatedText").GetString() ?? "";
        return WebUtility.HtmlDecode(result);
    }

    private static StringContent JsonContent<T>(T value) => new(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json");

    private static async Task<JsonDocument> SendJsonAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var details = ExtractHttpErrorDetails(body);
            if (details.Length == 0 && response.StatusCode == HttpStatusCode.Forbidden
                && string.Equals(request.RequestUri?.Host, "api.interpreter.caiyunai.com", StringComparison.OrdinalIgnoreCase))
                details = "请检查彩云令牌状态、翻译 API 权限及 IP 白名单设置。";
            var message = details.Length == 0
                ? $"服务返回 HTTP {(int)response.StatusCode}。"
                : $"服务返回 HTTP {(int)response.StatusCode}：{details}";
            throw new HttpRequestException(message, null, response.StatusCode);
        }

        return JsonDocument.Parse(body);
    }

    private static string ExtractHttpErrorDetails(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return "";

        var details = body.Trim();
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                var messages = new[] { "error", "message", "msg", "detail", "description", "reason" }
                    .Select(name => document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                        ? value.GetString()
                        : null)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();
                if (messages.Length > 0)
                    details = string.Join("；", messages);
            }
        }
        catch (JsonException)
        {
        }

        details = string.Join(' ', details.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return details.Length <= 240 ? details : details[..240] + "…";
    }

    private static void EnsureProviderSuccess(JsonElement root, string errorCodeProperty)
    {
        if (root.TryGetProperty(errorCodeProperty, out var errorCode) && errorCode.GetString() is { } code && code != "0")
            throw new InvalidOperationException($"服务错误代码 {code}，请检查凭证、额度和 API 权限。" );
    }

    private static void EnsureBaiduSuccess(JsonElement root)
    {
        if (!root.TryGetProperty("error_code", out var errorCode)) return;

        var code = errorCode.ToString();
        var message = root.TryGetProperty("error_msg", out var errorMessage) && errorMessage.ValueKind == JsonValueKind.String
            ? errorMessage.GetString()
            : null;
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(message)
            ? $"百度翻译错误 {code}。请检查 APP ID、密钥和 API 权限。"
            : $"百度翻译错误 {code}：{message}");
    }

    private static void EnsureGoogleSuccess(JsonElement root)
    {
        if (root.TryGetProperty("error", out var error) && error.TryGetProperty("message", out var message))
            throw new InvalidOperationException("Google 翻译服务错误：" + (message.GetString() ?? "请求失败。"));
    }

    private static string Sha256(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string Md5(string value) => Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(value)));
}

internal static class LanguageDetector
{
    internal static bool IsChineseToEnglish(string text, TranslationDirection direction)
    {
        if (direction == TranslationDirection.ChineseToEnglish) return true;
        if (direction == TranslationDirection.EnglishToChinese) return false;

        var chinese = text.Count(character => character is >= '\u3400' and <= '\u9fff');
        var letters = text.Count(char.IsLetter);
        return chinese > 0 && chinese * 4 >= Math.Max(letters, 1);
    }
}
