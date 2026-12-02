using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

internal struct AiHttpResponse
{
    public bool Succeeded;
    public bool Canceled;
    public long StatusCode;
    public int RetryAfterSeconds;
    public string Body;
    public string Error;
}

internal struct AiTokenUsage
{
    public bool HasUsage;
    public int InputTokens;
    public int CachedInputTokens;
    public int OutputTokens;
    public int ThinkingTokens;
}

internal enum AiThinkingMode
{
    None = 0,
    GeminiBudgetZero = 1,
    GeminiLevelMinimal = 2,
    GeminiLevelLow = 3,
    OpenAiEffortMinimal = 4,
    OpenAiEffortLow = 5
}

internal struct AiRequestOptions
{
    public int MaxOutputTokens;
    public bool LowMediaResolution;
    public bool IncludeJsonObjectFormat;
    public bool UseMaxCompletionTokens;
    public AiThinkingMode ThinkingMode;
}

[Flags]
internal enum AiParamErrorKind
{
    None = 0,
    ResponseFormat = 1,
    Thinking = 2,
    MediaResolution = 4,
    ImageDetail = 8,
    MaxTokens = 16
}

internal sealed class AiRequestHandle
{
    private UnityWebRequest webRequest;
    private CancellationTokenSource cancellation;
    private bool aborted;

    public bool IsAborted => aborted;

    public void Attach(UnityWebRequest request)
    {
        webRequest = request;
        if (aborted)
            request?.Abort();
    }

    public CancellationToken CreateToken()
    {
        cancellation = new CancellationTokenSource();
        if (aborted)
            cancellation.Cancel();
        return cancellation.Token;
    }

    public void Abort()
    {
        aborted = true;
        webRequest?.Abort();
        try
        {
            cancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already completed and disposed.
        }
    }

    public void Release()
    {
        webRequest = null;
        if (cancellation != null)
        {
            cancellation.Dispose();
            cancellation = null;
        }
    }
}

internal static class AiApiTransport
{
    private const string AnthropicVersion = "2023-06-01";
    private const int AnthropicMaxTokens = 1024;

    private static readonly HttpClient LocalHttpClient = CreateLocalHttpClient();

    [Serializable] private sealed class GeminiResponse
    {
        public GeminiCandidate[] candidates = null;
        public GeminiPromptFeedback promptFeedback = null;
        public GeminiUsageMetadata usageMetadata = null;
    }
    [Serializable] private sealed class GeminiUsageMetadata
    {
        public int promptTokenCount = 0;
        public int candidatesTokenCount = 0;
        public int thoughtsTokenCount = 0;
        public int cachedContentTokenCount = 0;
        public int totalTokenCount = 0;
    }
    [Serializable] private sealed class GeminiPromptFeedback { public string blockReason = null; }
    [Serializable] private sealed class GeminiCandidate
    {
        public GeminiContent content = null;
        public string finishReason = null;
    }
    [Serializable] private sealed class GeminiContent { public GeminiPart[] parts = null; }
    [Serializable] private sealed class GeminiPart
    {
        public string text = null;
        public bool thought = false;
    }
    [Serializable] private sealed class GeminiModelList
    {
        public GeminiModelInfo[] models = null;
    }
    [Serializable] private sealed class GeminiModelInfo
    {
        public string name = null;
        public string[] supportedGenerationMethods = null;
    }

    [Serializable] private sealed class OpenAiResponse
    {
        public OpenAiChoice[] choices = null;
        public OpenAiUsage usage = null;
    }
    [Serializable] private sealed class OpenAiUsage
    {
        public int prompt_tokens = 0;
        public int completion_tokens = 0;
        public int total_tokens = 0;
        public OpenAiPromptTokensDetails prompt_tokens_details = null;
        public OpenAiCompletionTokensDetails completion_tokens_details = null;
    }
    [Serializable] private sealed class OpenAiPromptTokensDetails
    {
        public int cached_tokens = 0;
    }
    [Serializable] private sealed class OpenAiCompletionTokensDetails
    {
        public int reasoning_tokens = 0;
    }
    [Serializable] private sealed class OpenAiChoice
    {
        public OpenAiMessage message = null;
        public string finish_reason = null;
    }
    [Serializable] private sealed class OpenAiMessage
    {
        public string content = null;
        public string refusal = null;
    }
    [Serializable] private sealed class OpenAiModelList
    {
        public OpenAiModelInfo[] data = null;
    }
    [Serializable] private sealed class OpenAiModelInfo
    {
        public string id = null;
    }

    [Serializable] private sealed class AnthropicResponse
    {
        public AnthropicContentBlock[] content = null;
        public string stop_reason = null;
        public AnthropicUsage usage = null;
    }
    [Serializable] private sealed class AnthropicUsage
    {
        public int input_tokens = 0;
        public int output_tokens = 0;
        public int cache_creation_input_tokens = 0;
        public int cache_read_input_tokens = 0;
    }
    [Serializable] private sealed class AnthropicContentBlock
    {
        public string type = null;
        public string text = null;
    }

    private static HttpClient CreateLocalHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false
        };
        return new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public static string BuildModelCheckUrl(AiProviderKind kind, string baseUrl, string model)
    {
        AiApiProtocol protocol = AiProviderConfig.GetPreset(kind).Protocol;
        return protocol == AiApiProtocol.Gemini
            ? $"{baseUrl}/models/{Uri.EscapeDataString(model)}"
            : $"{baseUrl}/models";
    }

    public static string BuildModelListUrl(AiProviderKind kind, string baseUrl)
    {
        AiApiProtocol protocol = AiProviderConfig.GetPreset(kind).Protocol;
        return protocol == AiApiProtocol.Gemini
            ? $"{baseUrl}/models?pageSize=200"
            : $"{baseUrl}/models";
    }

    public static string BuildGenerateUrl(AiProviderKind kind, string baseUrl, string model)
    {
        AiApiProtocol protocol = AiProviderConfig.GetPreset(kind).Protocol;
        return protocol switch
        {
            AiApiProtocol.Gemini => $"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent",
            AiApiProtocol.Anthropic => $"{baseUrl}/messages",
            _ => $"{baseUrl}/chat/completions"
        };
    }

    public static Dictionary<string, string> BuildHeaders(AiProviderKind kind, string apiKey)
    {
        var headers = new Dictionary<string, string>(4);
        AiApiProtocol protocol = AiProviderConfig.GetPreset(kind).Protocol;
        switch (protocol)
        {
            case AiApiProtocol.Gemini:
                if (!string.IsNullOrEmpty(apiKey))
                    headers["x-goog-api-key"] = apiKey;
                break;
            case AiApiProtocol.Anthropic:
                if (!string.IsNullOrEmpty(apiKey))
                    headers["x-api-key"] = apiKey;
                headers["anthropic-version"] = AnthropicVersion;
                break;
            default:
                if (!string.IsNullOrEmpty(apiKey))
                    headers["Authorization"] = "Bearer " + apiKey;
                if (kind == AiProviderKind.OpenRouter)
                    headers["X-Title"] = "StreamChat";
                break;
        }
        return headers;
    }

    public static string BuildVisionRequestBody(AiApiProtocol protocol, string model, string systemPrompt,
        string userPrompt, byte[] jpeg, string geminiSchemaJson, AiRequestOptions options)
    {
        string base64 = Convert.ToBase64String(jpeg);
        switch (protocol)
        {
            case AiApiProtocol.Gemini:
                return BuildGeminiBody(systemPrompt, userPrompt, base64, geminiSchemaJson, options);
            case AiApiProtocol.Anthropic:
                return BuildAnthropicBody(model, systemPrompt, userPrompt, base64, options);
            default:
                return BuildOpenAiBody(model, systemPrompt, userPrompt, base64, options);
        }
    }

    private static string BuildGeminiBody(string systemPrompt, string userPrompt, string base64Jpeg,
        string geminiSchemaJson, AiRequestOptions options)
    {
        var sb = new StringBuilder(base64Jpeg.Length + userPrompt.Length + 640);
        sb.Append('{');
        if (!string.IsNullOrEmpty(systemPrompt))
        {
            sb.Append("\"systemInstruction\":{\"parts\":[{\"text\":");
            AppendQuotedJson(sb, systemPrompt);
            sb.Append("}]},");
        }
        sb.Append("\"contents\":[{\"parts\":[{\"text\":");
        AppendQuotedJson(sb, userPrompt);
        sb.Append("},{\"inlineData\":{\"mimeType\":\"image/jpeg\",\"data\":\"");
        sb.Append(base64Jpeg);
        sb.Append("\"}}]}],\"generationConfig\":{\"responseMimeType\":\"application/json\"");
        if (!string.IsNullOrEmpty(geminiSchemaJson))
        {
            sb.Append(",\"responseJsonSchema\":");
            sb.Append(geminiSchemaJson);
        }
        if (options.MaxOutputTokens > 0)
        {
            sb.Append(",\"maxOutputTokens\":");
            sb.Append(options.MaxOutputTokens);
        }
        if (options.LowMediaResolution)
        {
            sb.Append(",\"mediaResolution\":\"MEDIA_RESOLUTION_LOW\"");
        }
        switch (options.ThinkingMode)
        {
            case AiThinkingMode.GeminiBudgetZero:
                sb.Append(",\"thinkingConfig\":{\"thinkingBudget\":0}");
                break;
            case AiThinkingMode.GeminiLevelMinimal:
                sb.Append(",\"thinkingConfig\":{\"thinkingLevel\":\"MINIMAL\"}");
                break;
            case AiThinkingMode.GeminiLevelLow:
                sb.Append(",\"thinkingConfig\":{\"thinkingLevel\":\"LOW\"}");
                break;
        }
        sb.Append("}}");
        return sb.ToString();
    }

    private static string BuildOpenAiBody(string model, string systemPrompt, string userPrompt, string base64Jpeg,
        AiRequestOptions options)
    {
        var sb = new StringBuilder(base64Jpeg.Length + userPrompt.Length + 640);
        sb.Append("{\"model\":");
        AppendQuotedJson(sb, model);
        sb.Append(",\"messages\":[");
        if (!string.IsNullOrEmpty(systemPrompt))
        {
            sb.Append("{\"role\":\"system\",\"content\":");
            AppendQuotedJson(sb, systemPrompt);
            sb.Append("},");
        }
        sb.Append("{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":");
        AppendQuotedJson(sb, userPrompt);
        sb.Append("},{\"type\":\"image_url\",\"image_url\":{\"url\":\"data:image/jpeg;base64,");
        sb.Append(base64Jpeg);
        sb.Append('"');
        if (options.LowMediaResolution)
            sb.Append(",\"detail\":\"low\"");
        sb.Append("}}]}]");
        if (options.MaxOutputTokens > 0)
        {
            sb.Append(options.UseMaxCompletionTokens ? ",\"max_completion_tokens\":" : ",\"max_tokens\":");
            sb.Append(options.MaxOutputTokens);
        }
        if (options.ThinkingMode == AiThinkingMode.OpenAiEffortMinimal)
            sb.Append(",\"reasoning_effort\":\"minimal\"");
        else if (options.ThinkingMode == AiThinkingMode.OpenAiEffortLow)
            sb.Append(",\"reasoning_effort\":\"low\"");
        if (options.IncludeJsonObjectFormat)
            sb.Append(",\"response_format\":{\"type\":\"json_object\"}");
        sb.Append('}');
        return sb.ToString();
    }

    private static string BuildAnthropicBody(string model, string systemPrompt, string userPrompt, string base64Jpeg,
        AiRequestOptions options)
    {
        int maxTokens = options.MaxOutputTokens > 0 ? options.MaxOutputTokens : AnthropicMaxTokens;
        var sb = new StringBuilder(base64Jpeg.Length + userPrompt.Length + 512);
        sb.Append("{\"model\":");
        AppendQuotedJson(sb, model);
        sb.Append(",\"max_tokens\":");
        sb.Append(maxTokens);
        if (!string.IsNullOrEmpty(systemPrompt))
        {
            sb.Append(",\"system\":");
            AppendQuotedJson(sb, systemPrompt);
        }
        sb.Append(",\"messages\":[{\"role\":\"user\",\"content\":[{\"type\":\"image\",\"source\":{\"type\":\"base64\",\"media_type\":\"image/jpeg\",\"data\":\"");
        sb.Append(base64Jpeg);
        sb.Append("\"}},{\"type\":\"text\",\"text\":");
        AppendQuotedJson(sb, userPrompt);
        sb.Append("}]}]}");
        return sb.ToString();
    }

    public static IEnumerator Send(string method, string url, bool isLocalHttp, Dictionary<string, string> headers,
        string jsonBody, int timeoutSeconds, AiRequestHandle handle, Action<AiHttpResponse> onDone)
    {
        return isLocalHttp
            ? SendLocalHttp(method, url, headers, jsonBody, timeoutSeconds, handle, onDone)
            : SendUnityWebRequest(method, url, headers, jsonBody, timeoutSeconds, handle, onDone);
    }

    private static IEnumerator SendUnityWebRequest(string method, string url, Dictionary<string, string> headers,
        string jsonBody, int timeoutSeconds, AiRequestHandle handle, Action<AiHttpResponse> onDone)
    {
        using var web = new UnityWebRequest(url, method);
        try
        {
            handle.Attach(web);
            web.timeout = timeoutSeconds;
            web.redirectLimit = 0;
            web.downloadHandler = new DownloadHandlerBuffer();
            if (jsonBody != null)
            {
                web.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                web.SetRequestHeader("Content-Type", "application/json");
            }
            if (headers != null)
            {
                foreach (KeyValuePair<string, string> header in headers)
                    web.SetRequestHeader(header.Key, header.Value);
            }

            UnityWebRequestAsyncOperation operation = web.SendWebRequest();
            while (!operation.isDone)
                yield return null;

            bool canceled = handle.IsAborted;
            string body = null;
            try
            {
                body = web.downloadHandler?.text;
            }
            catch (Exception)
            {
                body = null;
            }

            onDone(new AiHttpResponse
            {
                Succeeded = !canceled && web.result == UnityWebRequest.Result.Success,
                Canceled = canceled,
                StatusCode = web.responseCode,
                RetryAfterSeconds = ParseRetryAfterSeconds(web.GetResponseHeader("Retry-After")),
                Body = body,
                Error = web.error
            });
        }
        finally
        {
            handle.Release();
        }
    }

    private static IEnumerator SendLocalHttp(string method, string url, Dictionary<string, string> headers,
        string jsonBody, int timeoutSeconds, AiRequestHandle handle, Action<AiHttpResponse> onDone)
    {
        try
        {
            CancellationToken abortToken = handle.CreateToken();
            Task<AiHttpResponse> task = Task.Run(() => ExecuteLocalHttpAsync(
                method, url, headers, jsonBody, timeoutSeconds, abortToken));
            while (!task.IsCompleted)
                yield return null;

            AiHttpResponse response = task.Status == TaskStatus.RanToCompletion
                ? task.Result
                : new AiHttpResponse
                {
                    Succeeded = false,
                    Canceled = handle.IsAborted,
                    Error = task.Exception?.GetBaseException().Message
                };

            if (handle.IsAborted)
                response.Canceled = true;
            onDone(response);
        }
        finally
        {
            handle.Release();
        }
    }

    private static async Task<AiHttpResponse> ExecuteLocalHttpAsync(string method, string url,
        Dictionary<string, string> headers, string jsonBody, int timeoutSeconds, CancellationToken abortToken)
    {
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(abortToken, timeoutCts.Token);
        using var request = new HttpRequestMessage(new HttpMethod(method), url);

        if (jsonBody != null)
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        if (headers != null)
        {
            foreach (KeyValuePair<string, string> header in headers)
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        try
        {
            using HttpResponseMessage response = await LocalHttpClient
                .SendAsync(request, HttpCompletionOption.ResponseContentRead, linked.Token)
                .ConfigureAwait(false);
            string body = response.Content != null
                ? await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                : string.Empty;
            int code = (int)response.StatusCode;
            int retryAfter = 0;
            if (response.Headers.RetryAfter != null)
            {
                if (response.Headers.RetryAfter.Delta.HasValue)
                {
                    retryAfter = ClampRetryAfter(response.Headers.RetryAfter.Delta.Value.TotalSeconds);
                }
                else if (response.Headers.RetryAfter.Date.HasValue)
                {
                    retryAfter = ClampRetryAfter((response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow).TotalSeconds);
                }
            }
            return new AiHttpResponse
            {
                Succeeded = response.IsSuccessStatusCode,
                Canceled = false,
                StatusCode = code,
                RetryAfterSeconds = retryAfter,
                Body = body,
                Error = response.IsSuccessStatusCode ? null : response.ReasonPhrase
            };
        }
        catch (OperationCanceledException)
        {
            return new AiHttpResponse
            {
                Succeeded = false,
                Canceled = abortToken.IsCancellationRequested,
                StatusCode = 0,
                Error = timeoutCts.IsCancellationRequested ? "timeout" : "canceled"
            };
        }
        catch (HttpRequestException exception)
        {
            return new AiHttpResponse
            {
                Succeeded = false,
                Canceled = false,
                StatusCode = 0,
                Error = exception.Message
            };
        }
    }

    public static bool TryExtractModelText(AiApiProtocol protocol, string responseJson,
        out string text, out string stopDetail)
    {
        text = null;
        stopDetail = "응답 해석 실패";
        if (string.IsNullOrWhiteSpace(responseJson))
        {
            stopDetail = "빈 응답을 받았어요";
            return false;
        }

        try
        {
            switch (protocol)
            {
                case AiApiProtocol.Gemini:
                    return TryExtractGeminiText(responseJson, out text, out stopDetail);
                case AiApiProtocol.Anthropic:
                    return TryExtractAnthropicText(responseJson, out text, out stopDetail);
                default:
                    return TryExtractOpenAiText(responseJson, out text, out stopDetail);
            }
        }
        catch (ArgumentException)
        {
            stopDetail = "AI 응답 해석 실패";
            return false;
        }
    }

    private static bool TryExtractGeminiText(string json, out string text, out string stopDetail)
    {
        text = null;
        stopDetail = "분석 결과 없음";
        var response = new GeminiResponse();
        JsonUtility.FromJsonOverwrite(json, response);
        if (response.candidates == null || response.candidates.Length == 0)
        {
            stopDetail = DescribeGeminiStop(response.promptFeedback?.blockReason) ?? "분석 결과 없음";
            return false;
        }

        foreach (GeminiCandidate candidate in response.candidates)
        {
            string reason = DescribeGeminiStop(candidate?.finishReason);
            if (reason != null)
            {
                stopDetail = reason;
                continue;
            }
            var combined = new StringBuilder();
            foreach (GeminiPart part in candidate?.content?.parts ?? Array.Empty<GeminiPart>())
            {
                if (part != null && !part.thought && !string.IsNullOrEmpty(part.text))
                    combined.Append(part.text);
            }
            string candidateText = combined.ToString();
            if (!string.IsNullOrWhiteSpace(candidateText))
            {
                text = candidateText;
                return true;
            }
        }
        return false;
    }

    private static bool TryExtractOpenAiText(string json, out string text, out string stopDetail)
    {
        text = null;
        stopDetail = "분석 결과 없음";
        var response = new OpenAiResponse();
        JsonUtility.FromJsonOverwrite(json, response);
        if (response.choices == null || response.choices.Length == 0)
            return false;

        foreach (OpenAiChoice choice in response.choices)
        {
            if (choice == null)
                continue;
            if (choice.finish_reason == "content_filter")
            {
                stopDetail = "AI가 안전 정책으로 분석을 제한했어요";
                continue;
            }
            if (!string.IsNullOrWhiteSpace(choice.message?.refusal))
            {
                stopDetail = "AI가 요청을 거부했어요";
                continue;
            }
            if (!string.IsNullOrWhiteSpace(choice.message?.content))
            {
                text = choice.message.content;
                return true;
            }
            if (choice.finish_reason == "length")
                stopDetail = "AI 응답이 중간에 잘렸어요";
        }
        return false;
    }

    private static bool TryExtractAnthropicText(string json, out string text, out string stopDetail)
    {
        text = null;
        stopDetail = "분석 결과 없음";
        var response = new AnthropicResponse();
        JsonUtility.FromJsonOverwrite(json, response);
        if (response.stop_reason == "refusal")
        {
            stopDetail = "Claude가 안전 정책으로 분석을 제한했어요";
            return false;
        }
        if (response.content == null || response.content.Length == 0)
            return false;

        var combined = new StringBuilder();
        foreach (AnthropicContentBlock block in response.content)
        {
            if (block != null && string.Equals(block.type, "text", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(block.text))
            {
                combined.Append(block.text);
            }
        }
        if (combined.Length == 0)
        {
            if (response.stop_reason == "max_tokens")
                stopDetail = "AI 응답이 중간에 잘렸어요";
            return false;
        }
        text = combined.ToString();
        return true;
    }

    public static string[] ParseModelList(AiApiProtocol protocol, string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            return Array.Empty<string>();

        var models = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            if (protocol == AiApiProtocol.Gemini)
            {
                var list = new GeminiModelList();
                JsonUtility.FromJsonOverwrite(responseJson, list);
                foreach (GeminiModelInfo info in list.models ?? Array.Empty<GeminiModelInfo>())
                {
                    if (info == null || string.IsNullOrWhiteSpace(info.name))
                        continue;
                    if (info.supportedGenerationMethods is { Length: > 0 }
                        && Array.IndexOf(info.supportedGenerationMethods, "generateContent") < 0)
                    {
                        continue;
                    }
                    string id = info.name.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                        ? info.name.Substring("models/".Length)
                        : info.name;
                    if (id.Length > 0 && seen.Add(id))
                        models.Add(id);
                }
            }
            else
            {
                var list = new OpenAiModelList();
                JsonUtility.FromJsonOverwrite(responseJson, list);
                foreach (OpenAiModelInfo info in list.data ?? Array.Empty<OpenAiModelInfo>())
                {
                    string id = info?.id?.Trim();
                    if (!string.IsNullOrEmpty(id) && seen.Add(id))
                        models.Add(id);
                }
            }
        }
        catch (ArgumentException)
        {
            return Array.Empty<string>();
        }

        models.Sort(StringComparer.OrdinalIgnoreCase);
        return models.ToArray();
    }

    public static string ExtractJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        int start = -1;
        int depth = 0;
        bool inString = false;
        bool escaped = false;

        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    inString = false;
                }
                continue;
            }

            if (c == '"')
            {
                if (depth > 0)
                    inString = true;
            }
            else if (c == '{')
            {
                if (depth == 0)
                    start = i;
                depth++;
            }
            else if (c == '}' && depth > 0)
            {
                depth--;
                if (depth == 0 && start >= 0)
                    return raw.Substring(start, i - start + 1);
            }
        }

        return null;
    }

    public static bool TryExtractUsage(AiApiProtocol protocol, string responseJson, out AiTokenUsage usage)
    {
        usage = default;
        if (string.IsNullOrWhiteSpace(responseJson))
            return false;

        try
        {
            switch (protocol)
            {
                case AiApiProtocol.Gemini:
                {
                    var response = new GeminiResponse();
                    JsonUtility.FromJsonOverwrite(responseJson, response);
                    GeminiUsageMetadata meta = response.usageMetadata;
                    if (meta == null)
                        return false;
                    int input = Math.Max(0, meta.promptTokenCount);
                    int cached = Math.Clamp(meta.cachedContentTokenCount, 0, input);
                    int thinking = Math.Max(0, meta.thoughtsTokenCount);
                    int output = Math.Max(0, meta.candidatesTokenCount) + thinking;
                    if (input == 0 && output == 0 && meta.totalTokenCount <= 0)
                        return false;
                    usage = new AiTokenUsage
                    {
                        HasUsage = true,
                        InputTokens = input,
                        CachedInputTokens = cached,
                        OutputTokens = output,
                        ThinkingTokens = thinking
                    };
                    return true;
                }
                case AiApiProtocol.Anthropic:
                {
                    var response = new AnthropicResponse();
                    JsonUtility.FromJsonOverwrite(responseJson, response);
                    AnthropicUsage meta = response.usage;
                    if (meta == null)
                        return false;
                    int cached = Math.Max(0, meta.cache_read_input_tokens);
                    int input = Math.Max(0, meta.input_tokens) + Math.Max(0, meta.cache_creation_input_tokens) + cached;
                    int output = Math.Max(0, meta.output_tokens);
                    if (input == 0 && output == 0)
                        return false;
                    usage = new AiTokenUsage
                    {
                        HasUsage = true,
                        InputTokens = input,
                        CachedInputTokens = cached,
                        OutputTokens = output,
                        ThinkingTokens = 0
                    };
                    return true;
                }
                default:
                {
                    var response = new OpenAiResponse();
                    JsonUtility.FromJsonOverwrite(responseJson, response);
                    OpenAiUsage meta = response.usage;
                    if (meta == null)
                        return false;
                    int input = Math.Max(0, meta.prompt_tokens);
                    int cached = Math.Clamp(meta.prompt_tokens_details?.cached_tokens ?? 0, 0, input);
                    int output = Math.Max(0, meta.completion_tokens);
                    int thinking = Math.Clamp(meta.completion_tokens_details?.reasoning_tokens ?? 0, 0, output);
                    if (input == 0 && output == 0 && meta.total_tokens <= 0)
                        return false;
                    usage = new AiTokenUsage
                    {
                        HasUsage = true,
                        InputTokens = input,
                        CachedInputTokens = cached,
                        OutputTokens = output,
                        ThinkingTokens = thinking
                    };
                    return true;
                }
            }
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static AiParamErrorKind ClassifyParameterError(long statusCode, string body)
    {
        if (statusCode != 400 || string.IsNullOrEmpty(body))
            return AiParamErrorKind.None;

        AiParamErrorKind flags = AiParamErrorKind.None;
        if (ContainsIgnoreCase(body, "response_format")
            || ContainsIgnoreCase(body, "json_object")
            || ContainsIgnoreCase(body, "responseJsonSchema"))
        {
            flags |= AiParamErrorKind.ResponseFormat;
        }
        if (ContainsIgnoreCase(body, "thinkingConfig")
            || ContainsIgnoreCase(body, "thinkingBudget")
            || ContainsIgnoreCase(body, "thinkingLevel")
            || ContainsIgnoreCase(body, "reasoning_effort")
            || (ContainsIgnoreCase(body, "thinking") && (ContainsIgnoreCase(body, "unsupported") || ContainsIgnoreCase(body, "invalid") || ContainsIgnoreCase(body, "budget") || ContainsIgnoreCase(body, "level"))))
        {
            flags |= AiParamErrorKind.Thinking;
        }
        if (ContainsIgnoreCase(body, "mediaResolution") || ContainsIgnoreCase(body, "media_resolution"))
        {
            flags |= AiParamErrorKind.MediaResolution;
        }
        if (ContainsIgnoreCase(body, "detail")
            && (ContainsIgnoreCase(body, "image") || ContainsIgnoreCase(body, "invalid")
                || ContainsIgnoreCase(body, "unknown") || ContainsIgnoreCase(body, "unsupported")))
        {
            flags |= AiParamErrorKind.ImageDetail;
        }
        if (ContainsIgnoreCase(body, "max_tokens")
            || ContainsIgnoreCase(body, "max_completion_tokens")
            || ContainsIgnoreCase(body, "maxOutputTokens"))
        {
            flags |= AiParamErrorKind.MaxTokens;
        }
        return flags;
    }

    private static bool ContainsIgnoreCase(string text, string value)
    {
        return text.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static int ParseRetryAfterSeconds(string headerValue)
    {
        if (string.IsNullOrWhiteSpace(headerValue))
            return 0;

        string trimmed = headerValue.Trim();
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds))
            return ClampRetryAfter(seconds);
        if (DateTimeOffset.TryParse(trimmed, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
            return ClampRetryAfter((date - DateTimeOffset.UtcNow).TotalSeconds);
        return 0;
    }

    private static int ClampRetryAfter(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0d)
            return 0;
        return (int)Math.Min(600d, Math.Ceiling(seconds));
    }

    public static bool IsResponseFormatError(long statusCode, string body)
    {
        return (ClassifyParameterError(statusCode, body) & AiParamErrorKind.ResponseFormat) != 0;
    }

    public static string DescribeFailure(AiProviderKind kind, bool isLocalHttp, AiHttpResponse response, out bool rejected)
    {
        string providerName = AiProviderConfig.GetPreset(kind).DisplayName;
        long code = response.StatusCode;
        string body = response.Body ?? string.Empty;

        bool invalidKey = code == 400
            && (body.IndexOf("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) >= 0
                || body.IndexOf("API_KEY_EXPIRED", StringComparison.OrdinalIgnoreCase) >= 0
                || body.IndexOf("invalid_api_key", StringComparison.OrdinalIgnoreCase) >= 0);

        rejected = invalidKey || code is 401 or 403;
        if (invalidKey || code == 401)
            return $"{providerName} API 키를 거부했어요 ({code}).";
        if (code == 403)
            return $"{providerName} 접근이 거부되었어요 (403).";
        if (code == 404)
            return $"{providerName} 모델 또는 경로를 찾을 수 없어요 (404).";
        if (code == 429)
            return $"{providerName} 요청 한도/할당량을 확인하세요 (429).";

        if (code == 400)
        {
            if (body.IndexOf("vision", StringComparison.OrdinalIgnoreCase) >= 0
                || body.IndexOf("image", StringComparison.OrdinalIgnoreCase) >= 0
                || body.IndexOf("multimodal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "선택한 모델이 이미지 입력을 지원하지 않아요 (400).";
            }
            return $"{providerName} 요청 오류 (400). 모델 ID를 확인하세요.";
        }

        if (code >= 500)
            return $"{providerName} 서버 오류 ({code}). 잠시 후 다시 시도합니다.";

        if (string.Equals(response.Error, "timeout", StringComparison.OrdinalIgnoreCase))
            return $"{providerName} 응답 시간이 초과되었어요.";

        if (isLocalHttp)
            return $"{providerName} 로컬 서버에 연결할 수 없어요. 실행 상태를 확인하세요.";

        return $"{providerName} 연결에 실패했어요.";
    }

    private static string DescribeGeminiStop(string reason) => reason switch
    {
        "SAFETY" or "IMAGE_SAFETY" or "PROHIBITED_CONTENT" or "IMAGE_PROHIBITED_CONTENT" or "BLOCKLIST" or "SPII"
            => "AI가 안전 정책으로 분석을 제한했어요",
        "MAX_TOKENS" => "AI 응답이 중간에 잘렸어요",
        "MALFORMED_RESPONSE" => "AI가 응답 형식 오류를 반환했어요",
        _ => null
    };

    public static void AppendQuotedJson(StringBuilder sb, string value)
    {
        sb.Append('"');
        if (!string.IsNullOrEmpty(value))
        {
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
        }
        sb.Append('"');
    }
}
