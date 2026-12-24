using Buitenzorg.Runtime.Apps;

namespace Buitenzorg.Runtime.Tests;

public class AppManifestTests
{
    private const string SpecExample = """
        {
          "id": "com.example.myapp",
          "name": "My App",
          "type": "desktop",
          "language": "csharp",
          "version": "1.0.0",
          "permissions": ["filesystem.read", "network", "ai.llm", "camera"],
          "theme": "system"
        }
        """;

    [Fact]
    public void ParsesTheSpecExample()
    {
        var m = AppManifest.Parse(SpecExample);
        Assert.Equal("com.example.myapp", m.Id);
        Assert.Equal("desktop", m.Type);
        Assert.Equal("csharp", m.Language);
        Assert.Empty(m.Validate());
    }

    [Fact]
    public void RejectsInvalidTypeLanguageAndPermission()
    {
        var m = AppManifest.Parse(SpecExample);
        m.Type = "daemon";
        m.Language = "cobol";
        m.Permissions.Add("root.everything");
        var problems = m.Validate();
        Assert.Equal(3, problems.Count);
    }

    [Fact]
    public void RoundTripsThroughJson()
    {
        var m = AppManifest.Parse(SpecExample);
        var again = AppManifest.Parse(m.ToJson());
        Assert.Equal(m.Id, again.Id);
        Assert.Equal(m.Permissions, again.Permissions);
    }

    /// <summary>What `bz new` writes passes `bz manifest validate`, and has
    /// only what the schema (completion in editors) knows.</summary>
    [Fact]
    public void EveryTemplateIsValid()
    {
        string sdk = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(sdk, "sdk", "templates"))) sdk = Path.GetDirectoryName(sdk) ?? throw new DirectoryNotFoundException("sdk/templates");
        sdk = Path.Combine(sdk, "sdk");
        using var schema = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(sdk, "manifest.schema.json")));
        var known = schema.RootElement.GetProperty("properties");
        string[] Allowed(string property) => [.. known.GetProperty(property).GetProperty("enum").EnumerateArray().Select(e => e.GetString()!)];
        Assert.Equal(AppManifest.ValidLanguages, Allowed("language"));
        Assert.Equal(AppManifest.ValidTypes, Allowed("type"));
        var files = Directory.GetFiles(Path.Combine(sdk, "templates"), "app.manifest", SearchOption.AllDirectories);
        Assert.True(files.Length >= 18);
        foreach (string file in files)
        {
            Assert.True(AppManifest.Load(file).Validate() is [], file + ": " + string.Join("; ", AppManifest.Load(file).Validate()));
            using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            foreach (var p in manifest.RootElement.EnumerateObject()) Assert.True(known.TryGetProperty(p.Name, out _), file + ": " + p.Name);
        }
    }

    [Fact]
    public void FormFactorsAndInputs()
    {
        var m = AppManifest.Parse(SpecExample);
        Assert.Empty(m.FormFactors);
        m.FormFactors.AddRange(["phone", "tv"]);
        m.Input.Add("remote");
        Assert.Empty(m.Validate());
        var again = AppManifest.Parse(m.ToJson());
        Assert.Equal(m.FormFactors, again.FormFactors);
        Assert.Equal(m.Input, again.Input);
        m.FormFactors.Add("toaster");
        m.Input.Add("mind");
        Assert.Equal(2, m.Validate().Count);
    }
}
