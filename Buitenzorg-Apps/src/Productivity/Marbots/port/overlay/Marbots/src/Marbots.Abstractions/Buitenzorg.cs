using System.Runtime.InteropServices;

namespace Marbots.Abstractions;

/// <summary>The port to Buitenzorg OS: whether Marbots runs there, and what a model should know about it.</summary>
public static class Buitenzorg
{
    public static bool Here { get; } = RuntimeInformation.RuntimeIdentifier.StartsWith("buitenzorg-", StringComparison.Ordinal);

    /// <summary>Database, keys and the bots' workspaces: a folder the user finds in Files.</summary>
    public const string DataDirectory = "/disk/MARBOTS";

    /// <summary>The desktop's language: "id" or "en".</summary>
    public static string Language => (Environment.GetEnvironmentVariable("LANG") ?? "").StartsWith("id", StringComparison.OrdinalIgnoreCase) ? "id" : "en";

    /// <summary>How to write console, desktop and web programs on the system; it is packed beside this program.</summary>
    public static string Guide => Path.Combine(AppContext.BaseDirectory, "ASSETS", "BUITENZORG.MD");

    /// <summary>The guide, or the list of Buitenzorg.UI beside it, when <paramref name="path"/> names one of them: a bot may read those outside its workspace.</summary>
    public static string? Document(string path)
    {
        string[] packed = [Guide, Path.Combine(Path.GetDirectoryName(Guide)!, "BZUI.MD")];
        return Here ? Array.Find(packed, p => path.EndsWith("/" + Path.GetFileName(p), StringComparison.Ordinal)) : null;
    }

    private const string Commands =
        "It has sh syntax (if, for, while, case, functions, pipes, $(...), here-documents) and ls, cat, cp, mv, rm, mkdir, find, grep, sed, cut, tr, sort, uniq, head, tail, wc, printf, xargs, tar, unzip, curl. "
        + "There is no git, python, node, docker or dotnet and no package manager; `help` lists the commands. ";

    public static string About =>
        "Buitenzorg OS. Not Linux: run_shell runs Buitenzorg's own shell. " + Commands
        + "`csc` compiles C# (.NET 10 projects, NuGet packages, ASP.NET Core and Blazor), and the system has libraries for windows. Before you write or build a program, read how: read_file with the path " + Guide + ".";

    public static string Shell =>
        "Run a command in Buitenzorg's shell, in the workspace folder, and return its output and the exit code. " + Commands + "`csc FOLDER` builds a C# project; start a program with a window or a server with `open`.";
}
