using System.Runtime.InteropServices;

namespace DotCode.Engine.Util;

/// <summary>The port to Buitenzorg OS: whether DotCode runs there, and what a model should know about it.</summary>
public static class Buitenzorg
{
    public static bool Here { get; } = RuntimeInformation.RuntimeIdentifier.StartsWith("buitenzorg-", StringComparison.Ordinal);

    public static string About =>
        "Buitenzorg OS. Not Linux: the Bash tool runs Buitenzorg's own shell. It has sh syntax (if, for, while, case, functions, pipes, $(...), here-documents) and "
        + "ls, cat, cp, mv, rm, mkdir, find, grep, sed, cut, tr, sort, uniq, head, tail, wc, printf, xargs, tar, unzip, curl. "
        + "There is no git, python, node or dotnet, and no job control; `help` lists the commands. Files are in /disk (short names may be shown in capitals; case does not matter), temporary ones in /ram. "
        + "`csc` compiles C# (.NET 10 projects, NuGet packages, ASP.NET Core and Blazor), and the system has libraries for windows. Before you write or build a program, read " + Guide;

    /// <summary>How to write console, desktop and web programs on the system; it is packed beside this program.</summary>
    public static string Guide => Path.Combine(AppContext.BaseDirectory, "ASSETS", "BUITENZORG.MD");
}
