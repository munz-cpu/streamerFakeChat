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

internal enum AiCostProfile
{
    Balanced = 0,
    Economy = 1,
    Responsive = 2
}

internal readonly struct AiCostProfileSpec
{
    public AiCostProfile Profile { get; }
    public string DisplayName { get; }
    public int SelectMaxDimension { get; }
    public int GenerateMaxDimension { get; }
    public int JpegQuality { get; }
    public bool LowMediaResolution { get; }
    public bool MinimizeThinking { get; }
    public float SkipMeanDiffThreshold { get; }
    public float SkipBlockRatioThreshold { get; }
    public float JumpMeanDiffThreshold { get; }
    public float JumpBlockRatioThreshold { get; }
    public int MaxBackoffSeconds { get; }
    public int BufferLowWatermark { get; }
    public float AiGeneratedMixRatio { get; }
    public int HourlyRequestCap { get; }
    public float QuietIntervalMultiplier { get; }

    public AiCostProfileSpec(AiCostProfile profile, string displayName, int selectMaxDimension,
        int generateMaxDimension, int jpegQuality, bool lowMediaResolution, bool minimizeThinking,
        float skipMeanDiffThreshold, float skipBlockRatioThreshold, float jumpMeanDiffThreshold,
        float jumpBlockRatioThreshold, int maxBackoffSeconds, int bufferLowWatermark, float aiGeneratedMixRatio,
        int hourlyRequestCap, float quietIntervalMultiplier)
    {
        Profile = profile;
        DisplayName = displayName;
        SelectMaxDimension = selectMaxDimension;
        GenerateMaxDimension = generateMaxDimension;
        JpegQuality = jpegQuality;
        LowMediaResolution = lowMediaResolution;
        MinimizeThinking = minimizeThinking;
        SkipMeanDiffThreshold = skipMeanDiffThreshold;
        SkipBlockRatioThreshold = skipBlockRatioThreshold;
        JumpMeanDiffThreshold = jumpMeanDiffThreshold;
        JumpBlockRatioThreshold = jumpBlockRatioThreshold;
        MaxBackoffSeconds = maxBackoffSeconds;
        BufferLowWatermark = bufferLowWatermark;
        AiGeneratedMixRatio = aiGeneratedMixRatio;
        HourlyRequestCap = hourlyRequestCap;
        QuietIntervalMultiplier = quietIntervalMultiplier;
    }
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

    public const int DefaultSampleIntervalSeconds = 8;
    public const double EstimatedKrwPerUsd = 1400d;
    private static readonly int[] SampleIntervalSteps = { 3, 5, 8, 10, 15, 20, 30, 45, 60 };

    private static readonly AiCostProfileSpec[] CostProfiles =
    {
        new AiCostProfileSpec(
            AiCostProfile.Balanced,
            "균형",
            selectMaxDimension: 384,
            generateMaxDimension: 512,
            jpegQuality: 60,
            lowMediaResolution: true,
            minimizeThinking: true,
            skipMeanDiffThreshold: 0.016f,
            skipBlockRatioThreshold: 0.045f,
            jumpMeanDiffThreshold: 0.11f,
            jumpBlockRatioThreshold: 0.30f,
            maxBackoffSeconds: 40,
            bufferLowWatermark: 3,
            aiGeneratedMixRatio: 1f,
            hourlyRequestCap: 240,
            quietIntervalMultiplier: 1.5f),
        new AiCostProfileSpec(
            AiCostProfile.Economy,
            "초절약",
            selectMaxDimension: 384,
            generateMaxDimension: 384,
            jpegQuality: 55,
            lowMediaResolution: true,
            minimizeThinking: true,
            skipMeanDiffThreshold: 0.024f,
            skipBlockRatioThreshold: 0.06f,
            jumpMeanDiffThreshold: 0.14f,
            jumpBlockRatioThreshold: 0.35f,
            maxBackoffSeconds: 60,
            bufferLowWatermark: 3,
            aiGeneratedMixRatio: 0.6f,
            hourlyRequestCap: 120,
            quietIntervalMultiplier: 2f),
        new AiCostProfileSpec(
            AiCostProfile.Responsive,
            "반응",
            selectMaxDimension: 512,
            generateMaxDimension: 768,
            jpegQuality: 70,
            lowMediaResolution: false,
            minimizeThinking: true,
            skipMeanDiffThreshold: 0.008f,
            skipBlockRatioThreshold: 0.025f,
            jumpMeanDiffThreshold: 0.08f,
            jumpBlockRatioThreshold: 0.22f,
            maxBackoffSeconds: 20,
            bufferLowWatermark: 2,
            aiGeneratedMixRatio: 1f,
            hourlyRequestCap: 0,
            quietIntervalMultiplier: 1f)
    };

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

    public static AiCostProfile ClampCostProfile(AiCostProfile profile)
    {
        int index = (int)profile;
        return index >= 0 && index < CostProfiles.Length ? profile : AiCostProfile.Balanced;
    }

    public static AiCostProfileSpec GetCostProfileSpec(AiCostProfile profile)
    {
        int index = (int)ClampCostProfile(profile);
        return CostProfiles[index];
    }

    public static string GetCostProfileLabel(AiCostProfile profile)
    {
        return GetCostProfileSpec(profile).DisplayName;
    }

    public static bool TryEstimateCostUsd(AiProviderKind provider, string model, AiTokenUsage usage, out double usd)
    {
        usd = 0d;
        if (!usage.HasUsage)
            return false;
        if (provider == AiProviderKind.Ollama)
            return true;
        if (!TryGetEstimatedRatesPerMillion(provider, model, out double inputRate, out double cachedRate, out double outputRate))
            return false;

        int cachedInput = Math.Clamp(usage.CachedInputTokens, 0, Math.Max(0, usage.InputTokens));
        int uncachedInput = Math.Max(0, usage.InputTokens - cachedInput);
        int output = Math.Max(0, usage.OutputTokens);
        usd = (uncachedInput * inputRate + cachedInput * cachedRate + output * outputRate) / 1_000_000d;
        return true;
    }

    private static bool TryGetEstimatedRatesPerMillion(AiProviderKind provider, string model,
        out double inputRate, out double cachedRate, out double outputRate)
    {
        inputRate = cachedRate = outputRate = 0d;
        if (string.IsNullOrWhiteSpace(model))
            return false;

        string id = model.Trim().ToLowerInvariant();
        int slash = id.LastIndexOf('/');
        if (slash >= 0 && slash + 1 < id.Length)
            id = id.Substring(slash + 1);

        if (id.StartsWith("gemini-2.5-flash-lite", StringComparison.Ordinal))
            return SetRates(0.10, 0.01, 0.40, out inputRate, out cachedRate, out outputRate);
        if (id.Contains("flash-lite", StringComparison.Ordinal))
            return SetRates(0.25, 0.025, 1.50, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gemini-2.5-flash", StringComparison.Ordinal))
            return SetRates(0.30, 0.03, 2.50, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gemini-2.5-pro", StringComparison.Ordinal))
            return SetRates(1.25, 0.125, 10.00, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gemini-2.0-flash", StringComparison.Ordinal))
            return SetRates(0.10, 0.025, 0.40, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gemini-", StringComparison.Ordinal) && id.Contains("flash", StringComparison.Ordinal))
            return SetRates(0.30, 0.03, 2.50, out inputRate, out cachedRate, out outputRate);

        if (id.StartsWith("gpt-4.1-nano", StringComparison.Ordinal))
            return SetRates(0.10, 0.025, 0.40, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-4.1-mini", StringComparison.Ordinal))
            return SetRates(0.40, 0.10, 1.60, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-4.1", StringComparison.Ordinal))
            return SetRates(2.00, 0.50, 8.00, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-4o-mini", StringComparison.Ordinal))
            return SetRates(0.15, 0.075, 0.60, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-4o", StringComparison.Ordinal))
            return SetRates(2.50, 1.25, 10.00, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-5-nano", StringComparison.Ordinal))
            return SetRates(0.05, 0.005, 0.40, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("gpt-5-mini", StringComparison.Ordinal))
            return SetRates(0.25, 0.025, 2.00, out inputRate, out cachedRate, out outputRate);

        if (id.Contains("haiku-4", StringComparison.Ordinal))
            return SetRates(1.00, 0.10, 5.00, out inputRate, out cachedRate, out outputRate);
        if (id.Contains("haiku", StringComparison.Ordinal))
            return SetRates(0.80, 0.08, 4.00, out inputRate, out cachedRate, out outputRate);
        if (id.Contains("sonnet", StringComparison.Ordinal))
            return SetRates(3.00, 0.30, 15.00, out inputRate, out cachedRate, out outputRate);

        if (id.StartsWith("grok-4-fast", StringComparison.Ordinal))
            return SetRates(0.20, 0.05, 0.50, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("grok-4", StringComparison.Ordinal))
            return SetRates(3.00, 0.75, 15.00, out inputRate, out cachedRate, out outputRate);
        if (id.StartsWith("grok-2-vision", StringComparison.Ordinal))
            return SetRates(2.00, 2.00, 10.00, out inputRate, out cachedRate, out outputRate);

        if (id.Contains("llama-4-scout", StringComparison.Ordinal))
            return SetRates(0.11, 0.11, 0.34, out inputRate, out cachedRate, out outputRate);
        if (id.Contains("llama-4-maverick", StringComparison.Ordinal))
            return SetRates(0.20, 0.20, 0.60, out inputRate, out cachedRate, out outputRate);

        return provider == AiProviderKind.Ollama;
    }

    private static bool SetRates(double input, double cached, double output,
        out double inputRate, out double cachedRate, out double outputRate)
    {
        inputRate = input;
        cachedRate = cached;
        outputRate = output;
        return true;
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
