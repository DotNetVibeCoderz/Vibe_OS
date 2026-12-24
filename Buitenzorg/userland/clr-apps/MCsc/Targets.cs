using System.Text;

namespace MCsc;

/// <summary>A task or a target said the build is over; the message has been printed.</summary>
public sealed class BuildFailed : Exception
{
    public BuildFailed(string message) : base(message) { }
}

/// <summary>Runs the targets of an evaluated project in MSBuild's order: a
/// target's DependsOnTargets, its BeforeTargets, the target itself, its
/// AfterTargets; each one once.</summary>
public sealed class TargetRunner
{
    public readonly Evaluation E;
    public readonly BuildOptions Options;
    public readonly Builder Builder;
    static readonly Scope Running = new() { Running = true };

    sealed class State { public bool Busy, Ok; public List<Item> Results = new(); }

    readonly Dictionary<string, State> _state = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Target>> _before = new(StringComparer.OrdinalIgnoreCase), _after = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>An error that ContinueOnError=ErrorAndContinue let pass.</summary>
    bool _failed;

    public TargetRunner(Evaluation e, BuildOptions options, Builder builder)
    {
        (E, Options, Builder) = (e, options, builder);
        foreach (var t in e.Order)
        {
            if (t.Own) continue;
            bool waits = false, found = false;
            void Hook(string attribute, Dictionary<string, List<Target>> map)
            {
                foreach (var name in Evaluation.List(e.Expand(t.Xml[attribute] ?? "", Scope.None)))
                {
                    waits = true;
                    found |= e.Targets.ContainsKey(name) || Elsewhere.Contains(name);
                    if (!map.TryGetValue(name, out var list)) map[name] = list = new List<Target>();
                    list.Add(t);
                }
            }
            Hook("BeforeTargets", _before);
            Hook("AfterTargets", _after);
            if (waits && !found && t.File.StartsWith(e.Folder + "/", StringComparison.OrdinalIgnoreCase))
                e.Note(t.File + ": target " + t.Name + " menunggu " + (t.Xml["BeforeTargets"] ?? t.Xml["AfterTargets"]) + ", target yang tidak ada di csc; tidak dijalankan");
        }
    }

    /// <summary>Targets of the SDK that a build does not come to: one that
    /// waits for them is rightly left out.</summary>
    static readonly HashSet<string> Elsewhere = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pack", "GenerateNuspec", "PackTool", "VSTest", "Test", "DispatchToInnerBuilds", "ComputeRunArguments", "Run", "CollectPackageReferences", "CollectUpToDateCheckInputDesignTime",
        "ResolveAssemblyReferencesDesignTime", "ResolveProjectReferencesDesignTime", "CompileDesignTime", "ComputeFilesToPublish", "ComputeResolvedFilesToPublishList", "PrepareForPublish", "GenerateBundle", "_GetPackageFiles",
    };

    public bool Failed => _failed;

    public void Say(string s) => Options.Say(s);
    /// <summary>What only `-v` shows.</summary>
    public void Detail(string s) { if (Options.Verbose) Options.Say(s); }

    /// <summary>The targets asked for, or those the project starts with.</summary>
    public bool Run(IEnumerable<string> targets)
    {
        try
        {
            foreach (var t in targets) if (!Run(t)) return false;
            return !_failed;
        }
        catch (BuildFailed) { return false; }
    }

    /// <summary>What one of the SDK's own targets returns.</summary>
    public void Give(string target, Item result) { if (_state.TryGetValue(target, out var s)) s.Results.Add(result); }

    public List<Item> ResultsOf(string target) => _state.TryGetValue(target, out var s) ? s.Results : new List<Item>();

    public bool Run(string name)
    {
        if (!E.Targets.TryGetValue(name, out var t)) { Say("error: " + E.File + ": target \"" + name + "\" tidak ada"); return false; }
        if (_state.TryGetValue(t.Name, out var s))
        {
            if (!s.Busy) return s.Ok;
            Say("error: " + E.File + ": target " + t.Name + " bergantung pada dirinya sendiri");
            return false;
        }
        _state[t.Name] = s = new State { Busy = true };
        string condition = t.Own ? null : t.Xml["Condition"];
        if (!t.Own) E.In(t.File);
        bool runs = condition == null || E.Condition(condition, Running);
        if (runs)
            foreach (var d in Evaluation.List(E.Expand(t.Own ? t.DependsOn : t.Xml["DependsOnTargets"] ?? "", Running)))
                if (!Run(d)) return false;
        if (_before.TryGetValue(t.Name, out var before))
            foreach (var b in before) if (!Again(b) && !Run(b.Name)) return false;
        if (!runs) { Detail("target " + t.Name + ": syaratnya salah"); s.Ok = true; }
        else
        {
            if (!t.Own || t.Body != null) Detail("target " + t.Name);
            s.Ok = t.Own ? Own(t) : Body(t, s);
        }
        s.Busy = false;
        if (!s.Ok) return false;
        if (_after.TryGetValue(t.Name, out var after))
            foreach (var a in after) if (!Again(a) && !Run(a.Name)) return false;
        // one skipped by its condition is asked again the next time
        if (!runs) _state.Remove(t.Name);
        return true;
    }

    /// <summary>A target that runs around another and is running, or did.</summary>
    bool Again(Target t) => _state.ContainsKey(t.Name);

    static bool Own(Target t) { t.Body?.Invoke(); return true; }

    bool Body(Target t, State s)
    {
        E.In(t.File);
        foreach (var scope in E.Batches(new[] { t.Xml["Inputs"], t.Xml["Outputs"], t.Xml["Returns"] }, Running))
        {
            bool infer = UpToDate(t, scope);
            if (infer) Detail("target " + t.Name + ": keluarannya sudah terbaru");
            foreach (var x in t.Xml.Children)
            {
                bool ok = true;
                switch (x.Name)
                {
                    case "PropertyGroup": Properties(x, scope); break;
                    case "ItemGroup": Items(x, scope, t.File); break;
                    case "OnError": break;
                    default: ok = Task(x, scope, infer, t); break;
                }
                if (ok) continue;
                foreach (var e in t.Xml.Children)
                    if (e.Name == "OnError" && E.Condition(e["Condition"], scope))
                        foreach (var name in Evaluation.List(E.Expand(e["ExecuteTargets"] ?? "", scope))) Run(name);
                return false;
            }
            s.Results.AddRange(E.Includes(t.Xml["Returns"] ?? t.Xml["Outputs"] ?? "", scope, t.Name, false));
        }
        return true;
    }

    void Properties(Xml group, Scope outer)
    {
        if (!E.Condition(group["Condition"], outer)) return;
        foreach (var p in group.Children)
            foreach (var scope in E.Batches(new[] { p["Condition"], p.Text }, outer))
                if (E.Condition(p["Condition"], scope)) E[p.Name] = E.Expand(p.Text, scope);
    }

    void Items(Xml group, Scope outer, string file)
    {
        if (!E.Condition(group["Condition"], outer)) return;
        foreach (var i in group.Children)
        {
            var texts = i.Attributes.Select(a => a.Value).Concat(i.Children.SelectMany(c => new[] { c.Text, c["Condition"] }));
            foreach (var scope in E.Batches(texts, outer, i["Include"] == null && i["Remove"] == null ? i.Name : null))
                if (E.Condition(i["Condition"], scope)) E.Apply(i, file, scope);
        }
    }

    /// <summary>Every output is there, and as new as every input.</summary>
    bool UpToDate(Target t, Scope scope)
    {
        if (t.Xml["Inputs"] == null || t.Xml["Outputs"] == null || Options.Rebuild) return false;
        var inputs = Evaluation.List(E.Expand(t.Xml["Inputs"], scope));
        var outputs = Evaluation.List(E.Expand(t.Xml["Outputs"], scope));
        if (inputs.Count == 0 || outputs.Count == 0) return true;
        DateTime newest = DateTime.MinValue, oldest = DateTime.MaxValue;
        foreach (var i in inputs)
        {
            if (Time(i) is not DateTime at) return false;
            if (at > newest) newest = at;
        }
        foreach (var o in outputs)
        {
            if (Time(o) is not DateTime at) return false;
            if (at < oldest) oldest = at;
        }
        return newest <= oldest;
    }

    DateTime? Time(string path)
    {
        string f = Evaluation.Resolve(path, E.Folder);
        return File.Exists(f) ? File.GetLastWriteTimeUtc(f) : Directory.Exists(f) ? Directory.GetLastWriteTimeUtc(f) : null;
    }

    static readonly string[] TaskAttributes = { "Condition", "ContinueOnError", "MSBuildRuntime", "MSBuildArchitecture" };

    /// <summary>One task element: once for each batch.</summary>
    bool Task(Xml x, Scope outer, bool infer, Target target)
    {
        var outputs = x.Children.Where(c => c.Name == "Output").ToList();
        var texts = x.Attributes.Select(a => a.Value).Concat(outputs.SelectMany(o => o.Attributes.Select(a => a.Value)));
        foreach (var scope in E.Batches(texts, outer))
        {
            if (!E.Condition(x["Condition"], scope)) continue;
            var call = new TaskCall(this, x.Name, scope, target);
            foreach (var a in x.Attributes) if (Array.IndexOf(TaskAttributes, a.Key) < 0) call.Given[a.Key] = a.Value;
            string on = E.Text(x["ContinueOnError"] ?? "false", scope);
            bool goesOn = Evaluation.IsTrue(on) || on.Equals("WarnAndContinue", StringComparison.OrdinalIgnoreCase), errors = on.Equals("ErrorAndContinue", StringComparison.OrdinalIgnoreCase);
            call.ErrorsAre = goesOn ? "warning" : "error";
            bool ok = true;
            if (!infer)
            {
                try { ok = call.Run(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or ArgumentException or NotSupportedException) { call.Error(e.Message); ok = false; }
                E["MSBuildLastTaskResult"] = ok ? "true" : "false";
            }
            foreach (var o in outputs)
            {
                if (!E.Condition(o["Condition"], scope)) continue;
                string parameter = E.Text(o["TaskParameter"] ?? "", scope);
                var values = call.Result(parameter);
                if (values == null) continue;
                if (o["PropertyName"] is string property) E[E.Text(property, scope)] = string.Join(";", values.Select(v => v.Include));
                if (o["ItemName"] is string item)
                {
                    string type = E.Text(item, scope);
                    foreach (var v in values) if (v.Include.Length > 0) E.Of(type).Add(v.Copy(type));
                }
            }
            if (ok) continue;
            if (goesOn) continue;
            _failed = true;
            if (!errors) return false;
        }
        return true;
    }
}
