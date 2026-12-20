// Buitenzorg.AI -- one programming model for local models and cloud AI APIs,
// shaped after Microsoft.Extensions.AI (github.com/dotnet/extensions,
// src/Libraries/Microsoft.Extensions.AI.Abstractions): IChatClient with
// ChatMessage / ChatRole / AIContent (TextContent, DataContent, UriContent),
// ChatOptions, ChatResponse with UsageDetails; IImageGenerator with
// ImageGenerationRequest / Options / Response; GetService for metadata.
//
// Differences, on purpose: every call also has a synchronous form (the
// interpreter's threads make *Async a Task.Run around it), and streaming is
// an IEnumerable<ChatResponseUpdate> rather than IAsyncEnumerable. Plus a
// client the extensions library has no abstraction for: IDecisionClient
// (Microsoft Decision: yes/no, choice, score with probabilities).
//
// Clients: LocalChatClient (the on-device GGUF model), LocalImageGenerator
// (genart), OpenAIChatClient (Azure OpenAI v1, OpenAI, DeepSeek and other
// OpenAI-compatible APIs), AnthropicChatClient, ReplicateChatClient,
// ReplicateImageGenerator, ReplicateCaptioner, MaiImageGenerator (Azure
// MAI-Image), MicrosoftDecisionClient. API keys come from the OS secret
// vault through AiProviders -- see AiProviders.cs.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Buitenzorg.Net;

namespace Buitenzorg.AI;

// ---------------------------------------------------------------- contents

public readonly struct ChatRole : IEquatable<ChatRole>
{
    public string Value { get; }
    public ChatRole(string value) { Value = value; }
    public static ChatRole System => new ChatRole("system");
    public static ChatRole User => new ChatRole("user");
    public static ChatRole Assistant => new ChatRole("assistant");
    public static ChatRole Tool => new ChatRole("tool");
    public bool Equals(ChatRole o) => string.Equals(Value, o.Value, StringComparison.OrdinalIgnoreCase);
    public override bool Equals(object? o) => o is ChatRole r && Equals(r);
    public override int GetHashCode() => (Value ?? "").ToLowerInvariant().GetHashCode();
    public static bool operator ==(ChatRole a, ChatRole b) => a.Equals(b);
    public static bool operator !=(ChatRole a, ChatRole b) => !a.Equals(b);
    public override string ToString() => Value;
}

public abstract class AIContent { }

public sealed class TextContent : AIContent
{
    public string Text { get; set; }
    public TextContent(string text) { Text = text ?? ""; }
    public override string ToString() => Text;
}

/// <summary>Bytes with a media type (a picture, a sound).</summary>
public sealed class DataContent : AIContent
{
    public byte[] Data { get; }
    public string MediaType { get; }
    public DataContent(byte[] data, string mediaType) { Data = data; MediaType = mediaType; }
    public string Uri => "data:" + MediaType + ";base64," + Convert.ToBase64String(Data);
}

/// <summary>Content somewhere else (a URL a cloud service returned).</summary>
public sealed class UriContent : AIContent
{
    public string Uri { get; }
    public string MediaType { get; }
    public UriContent(string uri, string mediaType) { Uri = uri; MediaType = mediaType; }
}

public sealed class ChatMessage
{
    public ChatRole Role { get; set; }
    public List<AIContent> Contents { get; } = new List<AIContent>();
    public ChatMessage() { Role = ChatRole.User; }
    public ChatMessage(ChatRole role, string text) { Role = role; Contents.Add(new TextContent(text)); }
    public ChatMessage(ChatRole role, IEnumerable<AIContent> contents) { Role = role; Contents.AddRange(contents); }
    public string Text => string.Concat(Contents.OfType<TextContent>().Select(t => t.Text));
    public override string ToString() => Text;
}

public sealed class ChatOptions
{
    public string? ModelId { get; set; }
    public float? Temperature { get; set; }
    public int? MaxOutputTokens { get; set; }
    public float? TopP { get; set; }
    public List<string>? StopSequences { get; set; }
    public string? Instructions { get; set; }
}

public sealed class UsageDetails
{
    public long? InputTokenCount { get; set; }
    public long? OutputTokenCount { get; set; }
    public long? TotalTokenCount { get; set; }
}

public sealed class ChatResponse
{
    public List<ChatMessage> Messages { get; } = new List<ChatMessage>();
    public string? ModelId { get; set; }
    public string? FinishReason { get; set; }
    public UsageDetails? Usage { get; set; }
    /// <summary>Wall time of the call (Buitenzorg addition).</summary>
    public TimeSpan Duration { get; set; }
    public ChatResponse() { }
    public ChatResponse(ChatMessage m) { Messages.Add(m); }
    public string Text => string.Concat(Messages.Select(m => m.Text));
    public override string ToString() => Text;
}

public sealed class ChatResponseUpdate
{
    public ChatRole Role { get; set; } = ChatRole.Assistant;
    public string Text { get; set; } = "";
    public override string ToString() => Text;
}

/// <summary>Who answers (GetService(typeof(ChatClientMetadata))).</summary>
public sealed class ChatClientMetadata
{
    public string? ProviderName { get; }
    public Uri? ProviderUri { get; }
    public string? DefaultModelId { get; }
    public ChatClientMetadata(string? providerName = null, Uri? providerUri = null, string? defaultModelId = null)
    {
        ProviderName = providerName;
        ProviderUri = providerUri;
        DefaultModelId = defaultModelId;
    }
}

public interface IChatClient : IDisposable
{
    Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default);
    object? GetService(Type serviceType, object? serviceKey = null);
}

/// <summary>Base for the clients here: the synchronous call does the work.</summary>
public abstract class ChatClientBase : IChatClient
{
    protected abstract ChatResponse Respond(List<ChatMessage> messages, ChatOptions? options);
    public abstract ChatClientMetadata Metadata { get; }

    public ChatResponse GetResponse(IEnumerable<ChatMessage> messages, ChatOptions? options = null)
    {
        var sw = Stopwatch.StartNew();
        var r = Respond(messages.ToList(), options);
        r.Duration = sw.Elapsed;
        return r;
    }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        return Task.Run(() => GetResponse(list, options), cancellationToken);
    }

    /// <summary>Pieces of the answer as they come (whole answer at once for the cloud clients).</summary>
    public virtual IEnumerable<ChatResponseUpdate> GetStreamingResponse(IEnumerable<ChatMessage> messages, ChatOptions? options = null)
    {
        yield return new ChatResponseUpdate { Text = GetResponse(messages, options).Text };
    }

    public virtual object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(ChatClientMetadata) ? Metadata : serviceType.IsInstanceOfType(this) ? this : null;

    public virtual void Dispose() { }
}

public static class ChatClientExtensions
{
    public static ChatResponse GetResponse(this IChatClient c, string prompt, ChatOptions? options = null) =>
        c is ChatClientBase b ? b.GetResponse(new[] { new ChatMessage(ChatRole.User, prompt) }, options)
                              : c.GetResponseAsync(new[] { new ChatMessage(ChatRole.User, prompt) }, options).GetAwaiter().GetResult();

    public static Task<ChatResponse> GetResponseAsync(this IChatClient c, string prompt, ChatOptions? options = null, CancellationToken ct = default) =>
        c.GetResponseAsync(new[] { new ChatMessage(ChatRole.User, prompt) }, options, ct);

    public static ChatClientMetadata? GetMetadata(this IChatClient c) => c.GetService(typeof(ChatClientMetadata)) as ChatClientMetadata;
}

// ---------------------------------------------------------------- images

public sealed class ImageGenerationRequest
{
    public string Prompt { get; set; } = "";
    /// <summary>Pictures to edit or describe (image-to-image / image-to-text).</summary>
    public List<AIContent>? OriginalImages { get; set; }
    public ImageGenerationRequest() { }
    public ImageGenerationRequest(string prompt) { Prompt = prompt; }
}

public sealed class ImageGenerationOptions
{
    public int Count { get; set; } = 1;
    public int Width { get; set; } = 1024;
    public int Height { get; set; } = 1024;
    public string? ModelId { get; set; }
    public string MediaType { get; set; } = "image/png";
    /// <summary>A variation number for generators that take one (the local one).</summary>
    public int Variant { get; set; }
}

public sealed class ImageGenerationResponse
{
    public List<AIContent> Contents { get; } = new List<AIContent>();
    public string? ModelId { get; set; }
    public TimeSpan Duration { get; set; }
    /// <summary>Local pictures come as pixels already (0xFFRRGGBB), with their size.</summary>
    public int[]? Pixels { get; set; }
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
}

public sealed class ImageGeneratorMetadata
{
    public string? ProviderName { get; }
    public Uri? ProviderUri { get; }
    public string? DefaultModelId { get; }
    public ImageGeneratorMetadata(string? providerName = null, Uri? providerUri = null, string? defaultModelId = null)
    {
        ProviderName = providerName;
        ProviderUri = providerUri;
        DefaultModelId = defaultModelId;
    }
}

public interface IImageGenerator : IDisposable
{
    Task<ImageGenerationResponse> GenerateAsync(ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default);
    object? GetService(Type serviceType, object? serviceKey = null);
}

public abstract class ImageGeneratorBase : IImageGenerator
{
    protected abstract ImageGenerationResponse Make(ImageGenerationRequest request, ImageGenerationOptions options);
    public abstract ImageGeneratorMetadata Metadata { get; }

    public ImageGenerationResponse Generate(ImageGenerationRequest request, ImageGenerationOptions? options = null)
    {
        var sw = Stopwatch.StartNew();
        var r = Make(request, options ?? new ImageGenerationOptions());
        r.Duration = sw.Elapsed;
        return r;
    }

    public Task<ImageGenerationResponse> GenerateAsync(ImageGenerationRequest request, ImageGenerationOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Generate(request, options), cancellationToken);

    public virtual object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType == typeof(ImageGeneratorMetadata) ? Metadata : serviceType.IsInstanceOfType(this) ? this : null;

    public virtual void Dispose() { }
}

// ---------------------------------------------------------------- decisions

public enum DecisionKind { YesNo, Choice, Score }

public sealed class DecisionQuestion
{
    public string Name { get; set; } = "q";
    public DecisionKind Kind { get; set; }
    public string Instructions { get; set; } = "";
    /// <summary>YesNo: "true"/"false" descriptions; Choice: label -> description; Score: level names in order.</summary>
    public List<KeyValuePair<string, string>> Criteria { get; } = new List<KeyValuePair<string, string>>();
}

public sealed class DecisionAnswer
{
    public string Name { get; set; } = "";
    /// <summary>YesNo: P(yes). Score: the probability-weighted level index.</summary>
    public double Value { get; set; }
    /// <summary>Choice: the picked label.</summary>
    public string? Choice { get; set; }
    /// <summary>How sure the model is of its answer (0..1).</summary>
    public double Confidence { get; set; }
    /// <summary>Choice: label -> probability; Score: level name -> probability.</summary>
    public List<KeyValuePair<string, double>> Probabilities { get; } = new List<KeyValuePair<string, double>>();
}

public sealed class DecisionResponse
{
    public List<DecisionAnswer> Answers { get; } = new List<DecisionAnswer>();
    public string? ModelId { get; set; }
    public TimeSpan Duration { get; set; }
    public long InputTokens { get; set; }
    public DecisionAnswer? this[string name] => Answers.FirstOrDefault(a => a.Name == name);
}

public interface IDecisionClient : IDisposable
{
    DecisionResponse Decide(string state, IEnumerable<DecisionQuestion> questions);
}

// ---------------------------------------------------------------- shared HTTP

/// <summary>JSON over HTTPS for the cloud clients; errors become AiException with the service's message.</summary>
internal static class Http
{
    internal static object? PostJson(string url, object body, string headers, int timeoutMs = 120000)
    {
        var http = new Buitenzorg.Net.HttpClient { TimeoutMs = timeoutMs, MaxBody = 24 << 20, UserAgent = "Buitenzorg/1.0 (Buitenzorg.AI)" };
        var bytes = Encoding.UTF8.GetBytes(Json.Write(body));
        HttpResponse r;
        try { r = http.Send("POST", url, "application/json", bytes, headers); }
        catch (NetException e) { throw new AiException("jaringan: " + e.Message); }
        return Decode(r);
    }

    /// <summary>POST JSON, answer = bytes (audio); type = the Content-Type.</summary>
    internal static byte[] PostBytes(string url, object body, string headers, int timeoutMs, out string type)
    {
        var http = new Buitenzorg.Net.HttpClient { TimeoutMs = timeoutMs, MaxBody = 24 << 20, UserAgent = "Buitenzorg/1.0 (Buitenzorg.AI)" };
        HttpResponse r;
        try { r = http.Send("POST", url, "application/json", Encoding.UTF8.GetBytes(Json.Write(body)), headers); }
        catch (NetException e) { throw new AiException("jaringan: " + e.Message); }
        type = r.Header("Content-Type") ?? "";
        int semi = type.IndexOf(';');
        if (semi >= 0) type = type.Substring(0, semi).Trim();
        if (r.Status >= 200 && r.Status < 300 && !type.StartsWith("application/json")) return r.Body;
        Decode(r);
        throw new AiException("jawaban bukan suara (" + type + ")");
    }

    internal static object? GetJson(string url, string headers)
    {
        var http = new Buitenzorg.Net.HttpClient { TimeoutMs = 60000, UserAgent = "Buitenzorg/1.0 (Buitenzorg.AI)" };
        HttpResponse r;
        try { r = http.Send("GET", url, null, null, headers); }
        catch (NetException e) { throw new AiException("jaringan: " + e.Message); }
        return Decode(r);
    }

    internal static byte[] GetBytes(string url)
    {
        var http = new Buitenzorg.Net.HttpClient { TimeoutMs = 60000, MaxBody = 24 << 20, UserAgent = "Buitenzorg/1.0 (Buitenzorg.AI)" };
        HttpResponse r;
        try { r = http.Get(url); }
        catch (NetException e) { throw new AiException("jaringan: " + e.Message); }
        if (r.Status != 200) throw new AiException("unduh hasil: HTTP " + r.Status);
        return r.Body;
    }

    static object? Decode(HttpResponse r)
    {
        string text = Encoding.UTF8.GetString(r.Body);
        object? j = null;
        try { j = text.Length > 0 ? Json.Parse(text) : null; } catch (FormatException) { }
        if (r.Status < 200 || r.Status >= 300)
        {
            string msg = Json.Str(j, "error", "message") ?? Json.Str(j, "error") ?? Json.Str(j, "detail") ?? Json.Str(j, "detail", "message") ?? Json.Str(j, "message")
                         ?? (text.Length > 200 ? text.Substring(0, 200) : text);
            throw new AiException("HTTP " + r.Status + ": " + msg) { Status = r.Status };
        }
        return j;
    }

    internal static string Join(string a, string b) => a.TrimEnd('/') + "/" + b.TrimStart('/');
}

public sealed class AiException : Exception
{
    public int Status { get; set; }
    public AiException(string message) : base(message) { }
}

// ---------------------------------------------------------------- local

/// <summary>The on-device language model (GGUF, /disk/STORIES.GGU by default) as an IChatClient.</summary>
public sealed class LocalChatClient : ChatClientBase
{
    readonly string? _path;
    LanguageModel? _model;
    public LocalChatClient(string? path = null) { _path = path; }
    public override ChatClientMetadata Metadata => new ChatClientMetadata("local", null, _path ?? "stories260K");

    LanguageModel Model => _model ??= LanguageModel.Load(_path) ?? throw new AiException("model lokal tidak ada");

    protected override ChatResponse Respond(List<ChatMessage> messages, ChatOptions? options)
    {
        string prompt = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? "";
        int max = options?.MaxOutputTokens ?? 48;
        string text = Model.Generate(prompt, max, options?.Temperature ?? 0);
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
        {
            ModelId = Metadata.DefaultModelId,
            FinishReason = "length",
            Usage = new UsageDetails { InputTokenCount = Model.LastPromptTokens, OutputTokenCount = Model.LastTokens },
        };
    }

    public override IEnumerable<ChatResponseUpdate> GetStreamingResponse(IEnumerable<ChatMessage> messages, ChatOptions? options = null)
    {
        string prompt = messages.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? "";
        foreach (var t in Model.Stream(prompt, options?.MaxOutputTokens ?? 48, options?.Temperature ?? 0))
            yield return new ChatResponseUpdate { Text = t };
    }

    public override void Dispose() { _model?.Dispose(); _model = null; }
}

/// <summary>The procedural scene generator (genart) as an IImageGenerator: pixels, no network.</summary>
public sealed class LocalImageGenerator : ImageGeneratorBase
{
    public override ImageGeneratorMetadata Metadata => new ImageGeneratorMetadata("local", null, "genart");

    protected override ImageGenerationResponse Make(ImageGenerationRequest request, ImageGenerationOptions o)
    {
        int w = Math.Clamp(o.Width, 16, 1024), h = Math.Clamp(o.Height, 16, 1024);
        var px = ImageGenerator.Generate(request.Prompt, w, h, o.Variant);
        return new ImageGenerationResponse { ModelId = "genart", Pixels = px, PixelWidth = w, PixelHeight = h };
    }
}

// ---------------------------------------------------------------- OpenAI-compatible

/// <summary>
/// Chat Completions: Azure OpenAI (v1 API at <c>https://NAME.openai.azure.com/openai/v1</c>; a bare resource
/// endpoint gets <c>openai/v1</c> added), OpenAI, DeepSeek (<c>https://api.deepseek.com</c>) and other
/// compatible services. The key goes in both <c>Authorization: Bearer</c> and <c>api-key</c>.
/// </summary>
public sealed class OpenAIChatClient : ChatClientBase
{
    readonly string _base, _key, _model, _provider;
    public OpenAIChatClient(string endpoint, string apiKey, string model, string providerName = "openai")
    {
        _base = Normalize(endpoint);
        _key = apiKey;
        _model = model;
        _provider = providerName;
    }

    public override ChatClientMetadata Metadata => new ChatClientMetadata(_provider, new Uri(_base), _model);

    internal static string Normalize(string endpoint)
    {
        string e = endpoint.Trim().TrimEnd('/');
        var u = Url.Parse(e);
        bool azure = u != null && (u.Host.EndsWith(".openai.azure.com") || u.Host.EndsWith(".cognitiveservices.azure.com") || u.Host.EndsWith(".services.ai.azure.com"));
        if (azure && !e.Contains("/openai")) e += "/openai/v1";
        return e;
    }

    protected override ChatResponse Respond(List<ChatMessage> messages, ChatOptions? o)
    {
        var msgs = new List<object?>();
        if (!string.IsNullOrEmpty(o?.Instructions)) msgs.Add(Json.Obj("role", "system", "content", o!.Instructions));
        foreach (var m in messages) msgs.Add(Json.Obj("role", m.Role.Value, "content", m.Text));
        string model = o?.ModelId ?? _model;
        var body = Json.Obj("model", model, "messages", msgs);
        // reasoning models (gpt-5, o-series) take max_completion_tokens and only the default temperature
        bool reasoning = model.StartsWith("gpt-5") || model.StartsWith("o1") || model.StartsWith("o3") || model.StartsWith("o4");
        if (o?.MaxOutputTokens is int max) body[reasoning ? "max_completion_tokens" : "max_tokens"] = max;
        if (o?.Temperature is float t && !reasoning) body["temperature"] = (double)t;
        if (o?.TopP is float p && !reasoning) body["top_p"] = (double)p;
        var j = Http.PostJson(Http.Join(_base, "chat/completions"), body, "Authorization: Bearer " + _key + "\r\napi-key: " + _key + "\r\n");
        string text = Json.Str(j, "choices", 0, "message", "content") ?? "";
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
        {
            ModelId = Json.Str(j, "model") ?? model,
            FinishReason = Json.Str(j, "choices", 0, "finish_reason"),
            Usage = new UsageDetails
            {
                InputTokenCount = (long)Json.Num(j, 0, "usage", "prompt_tokens"),
                OutputTokenCount = (long)Json.Num(j, 0, "usage", "completion_tokens"),
                TotalTokenCount = (long)Json.Num(j, 0, "usage", "total_tokens"),
            },
        };
    }
}

/// <summary>Anthropic's Messages API (<c>https://api.anthropic.com/v1/messages</c>).</summary>
public sealed class AnthropicChatClient : ChatClientBase
{
    readonly string _base, _key, _model;
    readonly string? _workspace;
    /// <param name="workspace">Sent as anthropic-workspace-id (keys not scoped to one workspace need it).</param>
    public AnthropicChatClient(string apiKey, string model, string endpoint = "https://api.anthropic.com", string? workspace = null)
    {
        _workspace = string.IsNullOrWhiteSpace(workspace) ? null : workspace.Trim();
        _key = apiKey;
        _model = model;
        _base = string.IsNullOrWhiteSpace(endpoint) ? "https://api.anthropic.com" : endpoint.TrimEnd('/');
    }

    public override ChatClientMetadata Metadata => new ChatClientMetadata("anthropic", new Uri(_base), _model);

    protected override ChatResponse Respond(List<ChatMessage> messages, ChatOptions? o)
    {
        var msgs = new List<object?>();
        string system = o?.Instructions ?? "";
        foreach (var m in messages)
        {
            if (m.Role == ChatRole.System) { system += (system.Length > 0 ? "\n" : "") + m.Text; continue; }
            msgs.Add(Json.Obj("role", m.Role == ChatRole.Assistant ? "assistant" : "user", "content", m.Text));
        }
        string model = o?.ModelId ?? _model;
        var body = Json.Obj("model", model, "max_tokens", o?.MaxOutputTokens ?? 512, "messages", msgs);
        if (system.Length > 0) body["system"] = system;
        if (o?.Temperature is float t) body["temperature"] = (double)t;
        string url = _base.EndsWith("/v1") ? _base + "/messages" : _base + "/v1/messages";
        var j = Http.PostJson(url, body, "x-api-key: " + _key + "\r\nanthropic-version: 2023-06-01\r\n" + (_workspace != null ? "anthropic-workspace-id: " + _workspace + "\r\n" : ""));
        var sb = new StringBuilder();
        if (Json.At(j, "content") is List<object?> parts)
            foreach (var part in parts) if (Json.Str(part, "type") == "text") sb.Append(Json.Str(part, "text"));
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, sb.ToString()))
        {
            ModelId = Json.Str(j, "model") ?? model,
            FinishReason = Json.Str(j, "stop_reason"),
            Usage = new UsageDetails
            {
                InputTokenCount = (long)Json.Num(j, 0, "usage", "input_tokens"),
                OutputTokenCount = (long)Json.Num(j, 0, "usage", "output_tokens"),
            },
        };
    }
}

// ---------------------------------------------------------------- Replicate

/// <summary>Replicate predictions (<c>https://api.replicate.com/v1</c>), waited for with <c>Prefer: wait</c>.</summary>
internal static class Replicate
{
    internal const string Api = "https://api.replicate.com/v1";

    /// <summary>Run model "owner/name" (official models) or "owner/name:version" with an input object.</summary>
    internal static object? Run(string key, string model, Dictionary<string, object?> input)
    {
        string headers = "Authorization: Bearer " + key + "\r\nPrefer: wait=60\r\n";
        object? j;
        int colon = model.IndexOf(':');
        if (colon > 0)
            j = Http.PostJson(Api + "/predictions", Json.Obj("version", model.Substring(colon + 1), "input", input), headers, 180000);
        else
            j = Http.PostJson(Api + "/models/" + model + "/predictions", Json.Obj("input", input), headers, 180000);
        // still running after the wait: poll the prediction
        for (int i = 0; i < 60; i++)
        {
            string status = Json.Str(j, "status") ?? "";
            if (status == "succeeded") return Json.At(j, "output");
            if (status == "failed" || status == "canceled") throw new AiException("Replicate: " + (Json.Str(j, "error") ?? status));
            string? get = Json.Str(j, "urls", "get");
            if (get == null) throw new AiException("Replicate: jawaban tanpa status");
            Thread.Sleep(1500);
            j = Http.GetJson(get, "Authorization: Bearer " + key + "\r\n");
        }
        throw new AiException("Replicate: hasil tidak datang dalam waktunya");
    }

    /// <summary>The latest version id of a community model (those need one).</summary>
    internal static string Latest(string key, string model)
    {
        var j = Http.GetJson(Api + "/models/" + model, "Authorization: Bearer " + key + "\r\n");
        return Json.Str(j, "latest_version", "id") ?? throw new AiException("Replicate: model " + model + " tanpa versi");
    }

    internal static string Text(object? output) => output switch
    {
        string s => s,
        List<object?> a => string.Concat(a.Select(x => x as string ?? "")),
        _ => "",
    };
}

/// <summary>A language model on Replicate (official models such as meta/meta-llama-3-8b-instruct).</summary>
public sealed class ReplicateChatClient : ChatClientBase
{
    readonly string _key, _model;
    public ReplicateChatClient(string apiKey, string model = "meta/meta-llama-3-8b-instruct") { _key = apiKey; _model = model; }
    public override ChatClientMetadata Metadata => new ChatClientMetadata("replicate", new Uri(Replicate.Api), _model);

    protected override ChatResponse Respond(List<ChatMessage> messages, ChatOptions? o)
    {
        var prompt = new StringBuilder();
        foreach (var m in messages.Where(m => m.Role != ChatRole.System)) prompt.Append(m.Text).Append('\n');
        var input = Json.Obj("prompt", prompt.ToString().TrimEnd(), "max_new_tokens", o?.MaxOutputTokens ?? 256);
        string? sys = o?.Instructions ?? messages.FirstOrDefault(m => m.Role == ChatRole.System)?.Text;
        if (!string.IsNullOrEmpty(sys)) input["system_prompt"] = sys;
        if (o?.Temperature is float t) input["temperature"] = (double)t;
        string text = Replicate.Text(Replicate.Run(_key, o?.ModelId ?? _model, input));
        return new ChatResponse(new ChatMessage(ChatRole.Assistant, text.Trim())) { ModelId = o?.ModelId ?? _model };
    }
}

/// <summary>Text-to-image on Replicate (black-forest-labs/flux-schnell by default; PNG asked for).</summary>
public sealed class ReplicateImageGenerator : ImageGeneratorBase
{
    readonly string _key, _model;
    public ReplicateImageGenerator(string apiKey, string model = "black-forest-labs/flux-schnell") { _key = apiKey; _model = model; }
    public override ImageGeneratorMetadata Metadata => new ImageGeneratorMetadata("replicate", new Uri(Replicate.Api), _model);

    protected override ImageGenerationResponse Make(ImageGenerationRequest request, ImageGenerationOptions o)
    {
        var input = Json.Obj("prompt", request.Prompt, "num_outputs", Math.Clamp(o.Count, 1, 4), "output_format", "png", "aspect_ratio", Aspect(o.Width, o.Height));
        if (_model.Contains("schnell")) input["go_fast"] = true;
        var output = Replicate.Run(_key, o.ModelId ?? _model, input);
        var r = new ImageGenerationResponse { ModelId = o.ModelId ?? _model };
        var urls = output is List<object?> a ? a.OfType<string>().ToList() : output is string s ? new List<string> { s } : new List<string>();
        foreach (var url in urls) r.Contents.Add(new DataContent(Http.GetBytes(url), "image/png"));
        if (r.Contents.Count == 0) throw new AiException("Replicate: tidak ada gambar");
        return r;
    }

    static string Aspect(int w, int h)
    {
        double a = (double)w / Math.Max(1, h);
        return a > 1.6 ? "16:9" : a > 1.2 ? "4:3" : a < 0.62 ? "9:16" : a < 0.83 ? "3:4" : "1:1";
    }
}

/// <summary>Image-to-text on Replicate (salesforce/blip captioning by default).</summary>
public sealed class ReplicateCaptioner
{
    readonly string _key, _model;
    string? _version;
    public ReplicateCaptioner(string apiKey, string model = "salesforce/blip") { _key = apiKey; _model = model; }
    public string Model => _model;

    public (string Caption, TimeSpan Duration) Describe(byte[] png, string? question = null)
    {
        var sw = Stopwatch.StartNew();
        _version ??= _model.Contains(':') ? _model.Substring(_model.IndexOf(':') + 1) : Replicate.Latest(_key, _model);
        var input = Json.Obj("image", new DataContent(png, "image/png").Uri, "task", question == null ? "image_captioning" : "visual_question_answering");
        if (question != null) input["question"] = question;
        string model = _model.Contains(':') ? _model : _model + ":" + _version;
        string text = Replicate.Text(Replicate.Run(_key, model, input));
        if (text.StartsWith("Caption:", StringComparison.OrdinalIgnoreCase)) text = text.Substring(8);
        return (text.Trim(), sw.Elapsed);
    }
}

// ---------------------------------------------------------------- Azure AI Foundry (Microsoft)

/// <summary>MAI-Image (Azure AI Foundry): <c>POST {endpoint}/mai/v1/images/generations</c>, <c>api-key</c>, PNG as base64.
/// Width and height are at least 768.</summary>
public sealed class MaiImageGenerator : ImageGeneratorBase
{
    readonly string _base, _key, _deployment;
    public MaiImageGenerator(string endpoint, string apiKey, string deployment)
    {
        var u = Url.Parse(endpoint.Trim()) ?? throw new ArgumentException("endpoint");
        _base = (u.Secure ? "https://" : "http://") + u.Host + (u.Port == 443 || u.Port == 80 ? "" : ":" + u.Port);
        _key = apiKey;
        _deployment = deployment;
    }

    public override ImageGeneratorMetadata Metadata => new ImageGeneratorMetadata("azure-mai", new Uri(_base), _deployment);

    protected override ImageGenerationResponse Make(ImageGenerationRequest request, ImageGenerationOptions o)
    {
        int w = Math.Max(768, o.Width), h = Math.Max(768, o.Height);
        var body = Json.Obj("model", o.ModelId ?? _deployment, "prompt", request.Prompt, "width", w, "height", h, "n", 1);
        var j = Http.PostJson(_base + "/mai/v1/images/generations?api-version=preview", body, "api-key: " + _key + "\r\n", 180000);
        var r = new ImageGenerationResponse { ModelId = o.ModelId ?? _deployment };
        if (Json.At(j, "data") is List<object?> data)
            foreach (var d in data)
                if (Json.Str(d, "b64_json") is string b64) r.Contents.Add(new DataContent(Convert.FromBase64String(b64), "image/png"));
        if (r.Contents.Count == 0) throw new AiException("MAI-Image: jawaban tanpa gambar");
        return r;
    }
}

/// <summary>Microsoft Decision (Azure AI Foundry): <c>POST {endpoint}/providers/microsoft/v1/systemone</c> --
/// typed judgments with probabilities, no prose.</summary>
public sealed class MicrosoftDecisionClient : IDecisionClient
{
    readonly string _base, _key, _deployment;
    public MicrosoftDecisionClient(string endpoint, string apiKey, string deployment)
    {
        var u = Url.Parse(endpoint.Trim()) ?? throw new ArgumentException("endpoint");
        _base = (u.Secure ? "https://" : "http://") + u.Host + (u.Port == 443 || u.Port == 80 ? "" : ":" + u.Port);
        _key = apiKey;
        _deployment = deployment;
    }

    public string Deployment => _deployment;

    public DecisionResponse Decide(string state, IEnumerable<DecisionQuestion> questions)
    {
        var sw = Stopwatch.StartNew();
        var qs = new Dictionary<string, object?>();
        var list = questions.ToList();
        foreach (var q in list)
        {
            var o = Json.Obj("type", q.Kind == DecisionKind.YesNo ? "noul" : q.Kind == DecisionKind.Choice ? "choice" : "score", "instructions", q.Instructions);
            if (q.Kind == DecisionKind.Score) o["criteria"] = new List<object?>(q.Criteria.Select(c => (object?)c.Key));
            else if (q.Criteria.Count > 0)
            {
                var c = new Dictionary<string, object?>();
                foreach (var kv in q.Criteria) c[kv.Key] = kv.Value;
                o["criteria"] = c;
            }
            qs[q.Name] = o;
        }
        var j = Http.PostJson(_base + "/providers/microsoft/v1/systemone", Json.Obj("model", _deployment, "state", state, "questions", qs), "api-key: " + _key + "\r\n");
        var r = new DecisionResponse { ModelId = Json.Str(j, "model") ?? _deployment };
        foreach (var q in list)
        {
            var a = Json.At(j, "answers", q.Name);
            var ans = new DecisionAnswer { Name = q.Name, Confidence = Json.Num(a, 0, "confidence") };
            if (Json.At(a, "probabilities") is Dictionary<string, object?> pd)
                foreach (var kv in pd)
                {
                    string label = kv.Key;
                    if (q.Kind == DecisionKind.Score && Json.Str(a, "legend", kv.Key) is string lg) label = lg;
                    ans.Probabilities.Add(new KeyValuePair<string, double>(label, kv.Value is double pv ? pv : 0));
                }
            switch (q.Kind)
            {
                case DecisionKind.YesNo:
                    ans.Value = a is double d ? d : Json.Num(a, 0, "noul");
                    break;
                case DecisionKind.Score:
                    ans.Value = a is double sc ? sc : Json.Num(a, 0, "score");
                    break;
                default:
                    ans.Choice = a as string ?? Json.Str(a, "choice");
                    if (ans.Choice == null && ans.Probabilities.Count > 0) ans.Choice = ans.Probabilities.OrderByDescending(x => x.Value).First().Key;
                    break;
            }
            r.Answers.Add(ans);
        }
        r.InputTokens = (long)Json.Num(j, 0, "usage", "input_tokens");
        r.Duration = sw.Elapsed;
        LastRaw = j;
        return r;
    }

    /// <summary>The last response as parsed JSON (for apps that show more than the answers).</summary>
    public object? LastRaw { get; private set; }
    public void Dispose() { }
}
