using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Buitenzorg.Runtime.Apps;

/// <summary>
/// Unified app manifest (requirements.md §11): one model for all four app
/// variants (console/desktop/web/widget) and all languages (C#, JS, TS, Python, C, Zig, Rust, Blood).
/// </summary>
public sealed class AppManifest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>console | desktop | web | widget | game | theme | wallpaper</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "console";

    /// <summary>csharp | js | ts | python | c | zig | rust | blood</summary>
    [JsonPropertyName("language")]
    public string Language { get; set; } = "csharp";

    /// <summary>The file that starts, e.g. main.js or MYAPP.DLL; empty = found by `bz pack`.</summary>
    [JsonPropertyName("entry")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Entry { get; set; }

    [JsonPropertyName("version")]
    public string Version { get; set; } = "0.1.0";

    [JsonPropertyName("permissions")]
    public List<string> Permissions { get; set; } = [];

    /// <summary>Devices the app is made for (desktop, tablet, phone, tv, watch, hmi); empty = every device.
    /// The App Store on the device leaves out apps that do not fit it.</summary>
    [JsonPropertyName("formFactors")]
    public List<string> FormFactors { get; set; } = [];

    /// <summary>Inputs the app works with (keyboard, pointer, touch, remote, gamepad, pen); empty = any.</summary>
    [JsonPropertyName("input")]
    public List<string> Input { get; set; } = [];

    /// <summary>system | dark | light | a theme id</summary>
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "system";

    /// <summary>What the App Store shows it under (GAME, MULTIMEDIA, ...); empty = from the type.</summary>
    [JsonPropertyName("category")]
    public string Category { get; set; } = "";

    [JsonPropertyName("author")]
    public string Author { get; set; } = "";

    [JsonPropertyName("license")]
    public string License { get; set; } = "";

    /// <summary>One or two sentences for the App Store.</summary>
    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    /// <summary>theme and wallpaper are packages without a program: THEMES/X.THM, WALLS/X.BMP.</summary>
    public static readonly string[] ValidTypes = ["console", "desktop", "web", "widget", "game", "theme", "wallpaper"];
    /// <summary>The long names mean the short ones.</summary>
    public static readonly string[] ValidLanguages = ["csharp", "js", "javascript", "ts", "typescript", "python", "c", "zig", "rust", "blood"];

    /// <summary>Known permission ids (§11); grows with the platform.</summary>
    public static readonly string[] KnownPermissions =
    [
        "filesystem.read", "filesystem.write", "network",
        "ai.llm", "ai.vision", "ai.genai", "ai.cloud",
        "camera", "microphone", "gallery",
        "audio", "devices", "system",
    ];

    /// <summary>Known form factors (kernel pkg::form).</summary>
    public static readonly string[] KnownFormFactors = ["desktop", "tablet", "phone", "tv", "watch", "hmi"];

    /// <summary>Known inputs (kernel device::input).</summary>
    public static readonly string[] KnownInputs = ["keyboard", "pointer", "touch", "remote", "gamepad", "pen"];

    public static AppManifest Load(string path)
        => Parse(File.ReadAllText(path));

    public static AppManifest Parse(string json)
        => JsonSerializer.Deserialize(json, ManifestJsonContext.Default.AppManifest)
           ?? throw new InvalidDataException("app.manifest is empty");

    public string ToJson()
        => JsonSerializer.Serialize(this, ManifestJsonContext.Default.AppManifest);

    /// <summary>Validate the manifest; returns human-readable problems (empty = valid).</summary>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(Id) || !Id.Contains('.'))
            problems.Add("id: required, reverse-DNS style (e.g. com.example.myapp)");
        if (string.IsNullOrWhiteSpace(Name))
            problems.Add("name: required");
        if (!ValidTypes.Contains(Type))
            problems.Add($"type: '{Type}' is not one of: {string.Join(", ", ValidTypes)}");
        if (!ValidLanguages.Contains(Language))
            problems.Add($"language: '{Language}' is not one of: {string.Join(", ", ValidLanguages)}");
        if (!System.Version.TryParse(Version, out _))
            problems.Add($"version: '{Version}' is not a valid version number");
        foreach (var p in Permissions.Where(p => !KnownPermissions.Contains(p)))
            problems.Add($"permissions: unknown permission '{p}'");
        foreach (var f in FormFactors.Where(f => !KnownFormFactors.Contains(f)))
            problems.Add($"formFactors: unknown device '{f}' (one of: {string.Join(", ", KnownFormFactors)})");
        foreach (var i in Input.Where(i => !KnownInputs.Contains(i)))
            problems.Add($"input: unknown input '{i}' (one of: {string.Join(", ", KnownInputs)})");
        return problems;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppManifest))]
public sealed partial class ManifestJsonContext : JsonSerializerContext;
