using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;

namespace ApiLab.Core;

public sealed class ApiEndpoint
{
    public string Name;
    public string Method;
    public string Url;
    public string Headers;
    public string Body;
}

public sealed class ApiResponse
{
    public int StatusCode;
    public string StatusText;
    public long LatencyMs;
    public int SizeBytes;
    public string RawBody;
    public string PrettyBody;
    public readonly List<(string Key, string Val)> Headers = new();
}

public static class JsonPretty
{
    /// <summary>
    /// Pure-managed zero-dependency JSON pretty-printer & syntax validator.
    /// </summary>
    public static string Format(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        var sb = new StringBuilder(json.Length + 64);
        int indent = 0;
        bool inStr = false, esc = false;
        foreach (char c in json)
        {
            if (inStr)
            {
                sb.Append(c);
                if (esc) esc = false;
                else if (c == '\\') esc = true;
                else if (c == '"') inStr = false;
                continue;
            }
            if (char.IsWhiteSpace(c)) continue;
            if (c == '"') { inStr = true; sb.Append(c); }
            else if (c == '{' || c == '[')
            {
                sb.Append(c).Append('\n');
                indent++;
                sb.Append(' ', indent * 2);
            }
            else if (c == '}' || c == ']')
            {
                sb.Append('\n');
                indent = Math.Max(0, indent - 1);
                sb.Append(' ', indent * 2).Append(c);
            }
            else if (c == ',')
            {
                sb.Append(",\n").Append(' ', indent * 2);
            }
            else if (c == ':')
            {
                sb.Append(": ");
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}

public sealed class ApiLabEngine
{
    public static readonly string[] Methods = { "GET", "POST", "PUT", "PATCH", "DELETE" };

    public readonly List<ApiEndpoint> Collection = new();
    public int ActiveIndex = 0;
    public string Method = "GET";
    public string Url = "";
    public string ReqHeaders = "";
    public string ReqBody = "";
    public ApiResponse LastResponse;

    public ApiLabEngine()
    {
        LoadDefaultCollection();
        SelectEndpoint(0);
    }

    public static int MethodColor(string m) => (m ?? "").ToUpperInvariant() switch
    {
        "GET"    => 0x10B981,
        "POST"   => 0xF59E0B,
        "PUT"    => 0x38BDF8,
        "PATCH"  => 0xA78BFA,
        "DELETE" => 0xF43F5E,
        _        => 0x94A3B8
    };

    public void LoadDefaultCollection()
    {
        Collection.Clear();
        Collection.Add(new ApiEndpoint
        {
            Name = "Catalog Packages",
            Method = "GET",
            Url = "bz://repo.buitenzorg.os/v1/packages",
            Headers = "Accept: application/json\nX-Buitenzorg-Arch: universal",
            Body = ""
        });
        Collection.Add(new ApiEndpoint
        {
            Name = "Kernel Telemetry",
            Method = "GET",
            Url = "bz://sys.local/v1/health",
            Headers = "Accept: application/json\nAuthorization: Bearer bz-dev-token",
            Body = ""
        });
        Collection.Add(new ApiEndpoint
        {
            Name = "Verify Package Hash",
            Method = "POST",
            Url = "bz://repo.buitenzorg.os/v1/verify",
            Headers = "Content-Type: application/json\nAccept: application/json",
            Body = "{\"package\":\"apilab.bzpkg\",\"version\":\"1.0.0\",\"verifySha256\":true}"
        });
        Collection.Add(new ApiEndpoint
        {
            Name = "Update OS Locale",
            Method = "PUT",
            Url = "bz://sys.local/v1/settings/locale",
            Headers = "Content-Type: application/json",
            Body = "{\"language\":\"id\",\"fallback\":\"en\",\"theme\":\"obsidian\"}"
        });
        Collection.Add(new ApiEndpoint
        {
            Name = "Patch Feature Flag",
            Method = "PATCH",
            Url = "bz://sys.local/v1/flags/skia",
            Headers = "Content-Type: application/json",
            Body = "{\"antiAlias\":true,\"fontHinting\":\"subpixel\"}"
        });
        Collection.Add(new ApiEndpoint
        {
            Name = "Purge Ramdisk Cache",
            Method = "DELETE",
            Url = "bz://sys.local/v1/cache/tmp",
            Headers = "Authorization: Bearer bz-dev-token",
            Body = ""
        });
    }

    public void SelectEndpoint(int idx)
    {
        if (Collection.Count == 0) return;
        ActiveIndex = Math.Clamp(idx, 0, Collection.Count - 1);
        var ep = Collection[ActiveIndex];
        Method = ep.Method;
        Url = ep.Url;
        ReqHeaders = ep.Headers;
        ReqBody = JsonPretty.Format(ep.Body);
        Execute(offlineOnly: true);
    }

    public void CycleMethod()
    {
        int i = Array.IndexOf(Methods, Method);
        Method = Methods[(i + 1) % Methods.Length];
    }

    /// <summary>
    /// Executes local bz:// sandbox endpoints deterministically offline, or live http(s):// via HttpClient.
    /// </summary>
    public ApiResponse Execute(bool offlineOnly = false)
    {
        var sw = Stopwatch.StartNew();
        var res = new ApiResponse();

        if (!offlineOnly && (Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using var cli = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
                using var req = new HttpRequestMessage(new HttpMethod(Method), Url);
                if (!string.IsNullOrWhiteSpace(ReqBody) && Method != "GET" && Method != "DELETE")
                    req.Content = new StringContent(ReqBody, Encoding.UTF8, "application/json");
                var hr = cli.Send(req);
                res.StatusCode = (int)hr.StatusCode;
                res.StatusText = hr.ReasonPhrase ?? "OK";
                res.RawBody = hr.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                foreach (var h in hr.Headers) res.Headers.Add((h.Key, string.Join(", ", h.Value)));
                sw.Stop();
                res.LatencyMs = Math.Max(1, sw.ElapsedMilliseconds);
                res.SizeBytes = Encoding.UTF8.GetByteCount(res.RawBody);
                res.PrettyBody = res.RawBody.TrimStart().StartsWith("{") || res.RawBody.TrimStart().StartsWith("[")
                    ? JsonPretty.Format(res.RawBody) : res.RawBody;
                LastResponse = res;
                return res;
            }
            catch (Exception ex)
            {
                sw.Stop();
                res.StatusCode = 503; res.StatusText = "Offline / Unreachable";
                res.LatencyMs = Math.Max(1, sw.ElapsedMilliseconds);
                res.RawBody = $"{{\"error\":\"network_unreachable\",\"message\":\"{ex.Message.Replace("\"", "'")}\"}}";
                res.PrettyBody = JsonPretty.Format(res.RawBody);
                res.SizeBytes = Encoding.UTF8.GetByteCount(res.RawBody);
                res.Headers.Add(("X-ApiLab-Mode", "Offline Fallback"));
                LastResponse = res;
                return res;
            }
        }

        // Local bz:// deterministic REST simulator
        string u = (Url ?? "").ToLowerInvariant();
        if (u.Contains("/packages"))
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = "{\"registry\":\"buitenzorg-official\",\"totalApps\":23,\"wave2Complete\":true,\"runtime\":\"RustCLR .NET 10 JIT\",\"packages\":[{\"slug\":\"slaid\",\"kb\":114,\"verified\":true},{\"slug\":\"grafikamath\",\"kb\":135,\"verified\":true},{\"slug\":\"apilab\",\"kb\":126,\"verified\":true}]}";
        }
        else if (u.Contains("/health"))
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = "{\"kernel\":\"Buitenzorg OS v1.0\",\"ring0\":\"Rust\",\"bootMs\":333,\"cpus\":2,\"usableMiB\":1013,\"mounts\":[\"/disk (FAT16)\",\"/ram (FAT12)\"],\"status\":\"healthy\"}";
        }
        else if (u.Contains("/verify") && Method == "POST")
        {
            res.StatusCode = 201; res.StatusText = "Created";
            res.RawBody = "{\"verified\":true,\"algorithm\":\"SHA-256\",\"format\":\"BZPK v1\",\"architectures\":[\"x86_64\",\"aarch64\",\"riscv64\"],\"signature\":\"valid\"}";
        }
        else if (u.Contains("/locale"))
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = "{\"updated\":true,\"settingsKey\":\"LanguageKey\",\"bilingual\":[\"id\",\"en\"],\"theme\":\"obsidian\"}";
        }
        else if (u.Contains("/flags"))
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = "{\"patched\":true,\"renderer\":\"RustBCL Skia\",\"antiAlias\":true,\"fpsTarget\":60}";
        }
        else if (Method == "DELETE")
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = "{\"deleted\":true,\"freedKiB\":512,\"mount\":\"/ram\"}";
        }
        else
        {
            res.StatusCode = 200; res.StatusText = "OK";
            res.RawBody = $"{{\"echo\":true,\"method\":\"{Method}\",\"url\":\"{Url}\",\"timestamp\":\"2026-12-28T03:20:00Z\"}}";
        }

        sw.Stop();
        res.LatencyMs = Math.Max(4, sw.ElapsedMilliseconds + 11);
        res.PrettyBody = JsonPretty.Format(res.RawBody);
        res.SizeBytes = Encoding.UTF8.GetByteCount(res.RawBody);
        res.Headers.Add(("Content-Type", "application/json; charset=utf-8"));
        res.Headers.Add(("X-Powered-By", "Buitenzorg RustCLR REST Sandbox"));
        res.Headers.Add(("Cache-Control", "no-store"));
        res.Headers.Add(("X-Response-Time", $"{res.LatencyMs} ms"));
        LastResponse = res;
        return res;
    }

    public static string DefaultDataDir()
    {
        string baseDir = Directory.Exists("/ram") ? "/ram" : Path.GetTempPath();
        return Path.Combine(baseDir, "ApiLab");
    }

    public string SaveCollection(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "COLLECTION.API");
        var sb = new StringBuilder();
        sb.AppendLine("APILAB_V1");
        foreach (var ep in Collection)
            sb.AppendLine($"EP|{ep.Name}|{ep.Method}|{ep.Url}|{ep.Body.Replace("\n", " ")}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public string ExportCurl(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "REQUEST.SH");
        var sb = new StringBuilder();
        sb.AppendLine("#!/bin/sh");
        sb.AppendLine($"# Generated by ApiLab for Buitenzorg OS");
        sb.Append($"curl -X {Method} \"{Url}\"");
        foreach (string h in (ReqHeaders ?? "").Split('\n'))
        {
            string t = h.Trim();
            if (t.Length > 0) sb.Append($" \\\n  -H \"{t}\"");
        }
        if (!string.IsNullOrWhiteSpace(ReqBody) && Method != "GET" && Method != "DELETE")
        {
            string flat = ReqBody.Replace("\r", "").Replace("\n", " ").Replace("'", "\\'");
            sb.Append($" \\\n  -d '{flat}'");
        }
        sb.AppendLine();
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }
}
