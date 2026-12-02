using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

internal enum AiProviderKind
{
    Gemini = 0,
    OpenAI = 1,
    Anthropic = 2,
    OpenRouter = 3,
    Xai = 4,
    Groq = 5,
    Ollama = 6,
    CustomOpenAI = 7
}

internal enum AiApiProtocol
{
    Gemini,
    OpenAICompatible,
    Anthropic
}

internal enum AiChatMode
{
    SelectExisting = 0,
    GenerateWithAi = 1
}

[Flags]
internal enum AiScreenSource
{
    None = 0,
    RegisteredGame = 1,
    Browser = 2,
    OtherApp = 4,
    All = RegisteredGame | Browser | OtherApp
}

[Serializable]
internal struct AiProviderEntry
{
    public AiProviderKind Provider;
    public string BaseUrl;
    public string Model;
}

internal sealed class AiProviderPreset
{
    public AiProviderKind Kind { get; }
    public string DisplayName { get; }
    public string PrivacyTarget { get; }
    public AiApiProtocol Protocol { get; }
    public string DefaultBaseUrl { get; }
    public string DefaultModel { get; }
    public bool RequiresApiKey { get; }
    public string[] RecommendedModels { get; }

    public AiProviderPreset(AiProviderKind kind, string displayName, string privacyTarget, AiApiProtocol protocol,
        string defaultBaseUrl, string defaultModel, bool requiresApiKey, string[] recommendedModels)
    {
        Kind = kind;
        DisplayName = displayName;
        PrivacyTarget = privacyTarget;
        Protocol = protocol;
        DefaultBaseUrl = defaultBaseUrl;
        DefaultModel = defaultModel;
        RequiresApiKey = requiresApiKey;
        RecommendedModels = recommendedModels;
    }
}

internal static class AiProviderConfig
{
    public static string GetScreenSourceLabel(AiScreenSource source) => source switch
    {
        AiScreenSource.RegisteredGame => "등록 게임",
        AiScreenSource.Browser => "웹 브라우저",
        _ => "그 외 앱"
    };

    public const int DefaultSampleIntervalSeconds = 5;
    private static readonly int[] SampleIntervalSteps = { 3, 5, 8, 10, 15, 20, 30 };

    private static readonly AiProviderPreset[] Presets =
    {
        new AiProviderPreset(
            AiProviderKind.Gemini,
            "Google Gemini",
            "Google Gemini",
            AiApiProtocol.Gemini,
            "https://generativelanguage.googleapis.com/v1beta",
            "gemini-3.5-flash-lite",
            requiresApiKey: true,
            new[]
            {
                "gemini-3.5-flash-lite",
                "gemini-2.5-flash-lite",
                "gemini-2.5-flash",
                "gemini-2.5-pro",
                "gemini-2.0-flash"
            }),
        new AiProviderPreset(
            AiProviderKind.OpenAI,
            "OpenAI",
            "OpenAI",
            AiApiProtocol.OpenAICompatible,
            "https://api.openai.com/v1",
            "gpt-4.1-mini",
            requiresApiKey: true,
            new[]
            {
                "gpt-4.1-mini",
                "gpt-4.1-nano",
                "gpt-4o-mini",
                "gpt-4o",
                "gpt-5-mini"
            }),
        new AiProviderPreset(
            AiProviderKind.Anthropic,
            "Anthropic (Claude)",
            "Anthropic",
            AiApiProtocol.Anthropic,
            "https://api.anthropic.com/v1",
            "claude-haiku-4-5",
            requiresApiKey: true,
            new[]
            {
                "claude-haiku-4-5",
                "claude-sonnet-4-5",
                "claude-3-5-haiku-latest",
                "claude-3-7-sonnet-latest"
            }),
        new AiProviderPreset(
            AiProviderKind.OpenRouter,
            "OpenRouter",
            "OpenRouter",
            AiApiProtocol.OpenAICompatible,
            "https://openrouter.ai/api/v1",
            "google/gemini-2.5-flash",
            requiresApiKey: true,
            new[]
            {
                "google/gemini-2.5-flash",
                "openai/gpt-4.1-mini",
                "anthropic/claude-haiku-4-5",
                "x-ai/grok-2-vision-1212"
            }),
        new AiProviderPreset(
            AiProviderKind.Xai,
            "xAI (Grok)",
            "xAI",
            AiApiProtocol.OpenAICompatible,
            "https://api.x.ai/v1",
            "grok-2-vision-1212",
            requiresApiKey: true,
            new[]
            {
                "grok-2-vision-1212",
                "grok-4-fast",
                "grok-4"
            }),
        new AiProviderPreset(
            AiProviderKind.Groq,
            "Groq",
            "Groq",
            AiApiProtocol.OpenAICompatible,
            "https://api.groq.com/openai/v1",
            "meta-llama/llama-4-scout-17b-16e-instruct",
            requiresApiKey: true,
            new[]
            {
                "meta-llama/llama-4-scout-17b-16e-instruct",
                "meta-llama/llama-4-maverick-17b-128e-instruct"
            }),
        new AiProviderPreset(
            AiProviderKind.Ollama,
            "Ollama (로컬)",
            "로컬 Ollama 서버",
            AiApiProtocol.OpenAICompatible,
            "http://localhost:11434/v1",
            "gemma3:4b",
            requiresApiKey: false,
            new[]
            {
                "gemma3:4b",
                "gemma3:12b",
                "qwen2.5vl:7b",
                "llama3.2-vision:11b",
                "llava:7b"
            }),
        new AiProviderPreset(
            AiProviderKind.CustomOpenAI,
            "직접 입력 (OpenAI 호환)",
            "설정한 AI 서버",
            AiApiProtocol.OpenAICompatible,
            string.Empty,
            string.Empty,
            requiresApiKey: false,
            Array.Empty<string>())
    };

    public static int ProviderCount => Presets.Length;

    public static AiProviderPreset GetPreset(AiProviderKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Presets.Length ? Presets[index] : Presets[0];
    }

    public static AiProviderKind ClampProvider(AiProviderKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Presets.Length ? kind : AiProviderKind.Gemini;
    }

    public static AiProviderKind StepProvider(AiProviderKind current, int direction)
    {
        int count = Presets.Length;
        int next = (((int)ClampProvider(current) + direction) % count + count) % count;
        return (AiProviderKind)next;
    }

    public static AiChatMode ClampChatMode(AiChatMode mode)
    {
        return mode == AiChatMode.GenerateWithAi ? AiChatMode.GenerateWithAi : AiChatMode.SelectExisting;
    }

    public static int NormalizeSampleInterval(int seconds)
    {
        if (seconds <= 0)
            return DefaultSampleIntervalSeconds;

        int closest = SampleIntervalSteps[0];
        int minDiff = Math.Abs(seconds - closest);
        for (int i = 1; i < SampleIntervalSteps.Length; i++)
        {
            int diff = Math.Abs(seconds - SampleIntervalSteps[i]);
            if (diff < minDiff)
            {
                minDiff = diff;
                closest = SampleIntervalSteps[i];
            }
        }
        return closest;
    }

    public static int StepSampleInterval(int currentSeconds, int direction)
    {
        int normalized = NormalizeSampleInterval(currentSeconds);
        int index = Array.IndexOf(SampleIntervalSteps, normalized);
        if (index < 0)
            index = Array.IndexOf(SampleIntervalSteps, DefaultSampleIntervalSeconds);
        int next = Math.Clamp(index + direction, 0, SampleIntervalSteps.Length - 1);
        return SampleIntervalSteps[next];
    }

    public static bool TryNormalizeApiKey(string input, out string normalized)
    {
        normalized = null;
        if (input == null)
            return true;

        string cleaned = StripFormatting(input).Trim();
        if (cleaned.Length == 0)
            return true;

        cleaned = StripSurroundingQuotes(cleaned);
        if (cleaned.Length == 0)
            return false;

        // API key formats differ by provider. Locally validate only for a safe HTTP header token.
        foreach (char character in cleaned)
        {
            if (character is < '!' or > '~')
                return false;
        }
        normalized = cleaned;
        return true;
    }

    public static bool TryNormalizeBaseUrl(string input, AiProviderKind kind,
        out string normalized, out bool isLocalHttp, out string error)
    {
        normalized = null;
        isLocalHttp = false;
        error = null;

        AiProviderPreset preset = GetPreset(kind);
        string raw = StripSurroundingQuotes(StripFormatting(input ?? string.Empty).Trim());
        if (raw.Length == 0)
        {
            if (string.IsNullOrEmpty(preset.DefaultBaseUrl))
            {
                error = "API Base URL을 입력하세요.";
                return false;
            }
            raw = preset.DefaultBaseUrl;
        }

        raw = raw.TrimEnd('/');
        if (preset.Protocol == AiApiProtocol.OpenAICompatible)
        {
            raw = TrimSuffixIgnoreCase(raw, "/chat/completions");
            raw = TrimSuffixIgnoreCase(raw, "/models");
        }
        else if (preset.Protocol == AiApiProtocol.Anthropic)
        {
            raw = TrimSuffixIgnoreCase(raw, "/messages");
            raw = TrimSuffixIgnoreCase(raw, "/models");
        }

        if (!Uri.TryCreate(raw, UriKind.Absolute, out Uri uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            error = "올바른 API Base URL 형식이 아니에요.";
            return false;
        }

        if (string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            isLocalHttp = false;
        }
        else if (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            if (!IsLocalOrPrivateHost(uri.Host))
            {
                error = "외부 AI 서버는 https:// 주소만 사용할 수 있어요.";
                return false;
            }
            isLocalHttp = true;
        }
        else
        {
            error = "http://(로컬) 또는 https:// 주소를 입력하세요.";
            return false;
        }

        normalized = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return true;
    }

    public static bool TryNormalizeModel(string input, AiProviderKind kind, out string normalized, out string error)
    {
        normalized = null;
        error = null;

        AiProviderPreset preset = GetPreset(kind);
        string value = StripSurroundingQuotes(StripFormatting(input ?? string.Empty).Trim());
        if (value.Length == 0)
        {
            if (string.IsNullOrEmpty(preset.DefaultModel))
            {
                error = "사용할 모델 ID를 입력하세요.";
                return false;
            }
            value = preset.DefaultModel;
        }

        if (preset.Protocol == AiApiProtocol.Gemini
            && value.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
        {
            value = value.Substring("models/".Length);
        }

        if (value.Length == 0 || value.Length > 200)
        {
            error = "올바른 모델 ID를 입력하세요.";
            return false;
        }

        foreach (char character in value)
        {
            if (character is < '!' or > '~')
            {
                error = "모델 ID에 공백이나 제어 문자를 넣을 수 없어요.";
                return false;
            }
        }

        normalized = value;
        return true;
    }

    public static bool IsLocalOrPrivateHost(string host)
    {
        if (string.IsNullOrEmpty(host))
            return false;
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
            return true;

        string trimmed = host.StartsWith("[", StringComparison.Ordinal) && host.EndsWith("]", StringComparison.Ordinal)
            ? host.Substring(1, host.Length - 2)
            : host;

        if (!IPAddress.TryParse(trimmed, out IPAddress address))
            return false;
        if (IPAddress.IsLoopback(address))
            return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            byte[] bytes = address.GetAddressBytes();
            if (bytes[0] == 10)
                return true;
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                return true;
            if (bytes[0] == 192 && bytes[1] == 168)
                return true;
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            byte[] bytes = address.GetAddressBytes();
            // Unique Local Address fc00::/7
            return (bytes[0] & 0xFE) == 0xFC;
        }

        return false;
    }

    private static string TrimSuffixIgnoreCase(string value, string suffix)
    {
        return value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? value.Substring(0, value.Length - suffix.Length).TrimEnd('/')
            : value;
    }

    private static string StripFormatting(string value)
    {
        var visible = new StringBuilder(value.Length);
        foreach (char character in value)
        {
            if (char.GetUnicodeCategory(character) != UnicodeCategory.Format)
                visible.Append(character);
        }
        return visible.ToString();
    }

    private static string StripSurroundingQuotes(string value)
    {
        if (value.Length >= 2 && value[0] == value[value.Length - 1] && value[0] is '"' or '\'' or '`')
            return value.Substring(1, value.Length - 2).Trim();
        return value;
    }
}
