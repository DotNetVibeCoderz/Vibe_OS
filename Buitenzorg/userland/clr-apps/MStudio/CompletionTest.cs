// Studio self-test: code completion and signature help, on the engine and
// through a real editor (keys typed into a headless window).

using Buitenzorg.UI;

namespace MStudio;

public sealed partial class Studio
{
    static List<string> Labels(CompletionResult r) => r.Items.Select(i => i.Label).ToList();

    static CompletionResult CompleteAtEnd(string lang, string text, bool explicitly = false)
    {
        var lines = text.Split('\n').ToList();
        return Completion.At(lang, lines, lines.Count - 1, lines[lines.Count - 1].Length, explicitly);
    }

    static void SelfTestCompletion(Checks c)
    {
        // the engine
        var r = CompleteAtEnd("cs", "Console.Wri");
        c.That(r.Receiver == "Console" && Labels(r).Take(2).SequenceEqual(new[] { "Write", "WriteLine" }), "completion: Console.Wri -> Write, WriteLine (" + string.Join(",", Labels(r).Take(3)) + ")");
        r = CompleteAtEnd("cs", "Console.wl");
        c.That(r.Items.Count > 0 && r.Items[0].Label == "WriteLine", "completion: word initials, wl -> WriteLine");
        r = CompleteAtEnd("cs", "var xs = new List<int>();\nxs.");
        c.That(Labels(r).Contains("Add") && Labels(r).Contains("Count") && !Labels(r).Contains("WriteLine"), "completion: members of a variable's type (var xs = new List<int>())");
        string js = "function hitung(alas, tinggi) {\n    let hasil = alas * tinggi;\n    return hasil;\n}\n";
        r = CompleteAtEnd("js", js + "hit");
        c.That(r.Items.Count > 0 && r.Items[0].Label == "hitung" && r.Items[0].Kind == ItemKind.Function && r.Items[0].Params == "(alas, tinggi)", "completion: the document's own function, with its parameters");
        var inside = Completion.At("js", js.Split('\n').ToList(), 2, 14, false); // "    return has|"
        r = CompleteAtEnd("js", js + "ala");
        c.That(Labels(inside).Contains("hasil") && !Labels(r).Contains("alas"), "completion: a parameter / local is offered only inside its function");
        var lines = (js + "hitung(3, ").Split('\n').ToList();
        var sig = Completion.Signature("js", lines, lines.Count - 1, lines[lines.Count - 1].Length);
        c.That(sig != null && sig.Name == "hitung" && sig.Active == 1 && sig.Parameters[1] == "tinggi", "signature help: hitung(alas, tinggi), at the 2nd argument");
        r = CompleteAtEnd("py", "def luas(p, l):\n    return p * l\n\nlu");
        var r2 = CompleteAtEnd("py", "for i in ran");
        c.That(Labels(r).FirstOrDefault() == "luas" && Labels(r2).Contains("range"), "completion: Python def + built-in range");
        r = CompleteAtEnd("js", "print(\"Con");
        var any = CompleteAtEnd("js", "x = 1;\n", true);
        c.That(r.Items.Count == 0 && any.Items.Count > 20, "completion: quiet inside a string; Ctrl+Space with no prefix lists " + any.Items.Count);
        r = CompleteAtEnd("csx", "Math.");
        r2 = CompleteAtEnd("cs", "Math.");
        var ui = CompleteAtEnd("csx", "Ui.Te");
        c.That(!Labels(r).Contains("Atan2") && Labels(r2).Contains("Atan2") && Labels(ui).Contains("Text") && Labels(ui).Contains("TextWidth"), "completion: a C# script gets only what csx implements (Ui.Te -> Text, TextWidth)");

        // expression types: a chain of calls / indexes / literals, generics, the document's own members
        r = CompleteAtEnd("cs", "string s = \"a,b\";\nvar t = s.Trim().Split(',');\nt[0].Sub");
        r2 = CompleteAtEnd("cs", "\"abc\".ToUpper().");
        c.That(Labels(r).Contains("Substring") && Labels(r2).Contains("Length") && !Labels(r2).Contains("Add"),
            "expression types: s.Trim().Split(',') -> string[], t[0]. -> string; \"abc\".ToUpper(). -> string");
        r = CompleteAtEnd("cs", "var d = new Dictionary<string, List<int>>();\nd[\"a\"].");
        r2 = CompleteAtEnd("cs", "var d = new Dictionary<string, List<int>>();\nforeach (var n in d[\"a\"])\n    n.");
        var r3 = CompleteAtEnd("cs", "var xs = new List<string>();\nxs.First().Pad");
        c.That(Labels(r).Contains("Add") && Labels(r2).Contains("CompareTo") && Labels(r3).Contains("PadLeft"),
            "expression types: generics -- d[\"a\"] -> List<int>, foreach over it -> int, List<string>.First() -> string");
        r = CompleteAtEnd("cs", "class Kebun {\n    public string Nama() { return \"\"; }\n    public List<int> Pohon = new List<int>();\n}\nvar k = new Kebun();\nk.Nama().");
        r2 = CompleteAtEnd("cs", "class Kebun {\n    public string Nama() { return \"\"; }\n    public List<int> Pohon = new List<int>();\n}\nvar k = new Kebun();\nvar p = k.Pohon;\np.");
        c.That(Labels(r).Contains("Length") && Labels(r2).Contains("Add"), "expression types: the document's method / field types (k.Nama(). -> string, var p = k.Pohon -> List<int>)");
        // overloads
        r = CompleteAtEnd("cs", "Math.Rou");
        var round = r.Items.FirstOrDefault(i => i.Label == "Round");
        lines = "double x = Math.Round(2.567, ".Split('\n').ToList();
        sig = Completion.Signature("cs", lines, 0, lines[0].Length);
        var sig1 = Completion.Signature("cs", new List<string> { "\"abc\".Substring(" }, 0, 16);
        c.That(round != null && round.Overloads.Count == 2 && round.Detail.Contains("+2 overload")
            && sig != null && sig.Count == 3 && sig.Parameters.Length == 2 && sig.Active == 1
            && sig1 != null && sig1.Name == "Substring" && sig1.Count == 2,
            "overloads: Math.Round has 3, the 2nd argument picks Round(x, digits); \"abc\".Substring( finds string's 2 (" + (sig == null ? "none" : sig.Index + "/" + sig.Count) + ")");

        // a real editor: typing opens, filters and inserts
        var w = new Window("uji", 640, 400, headless: true);
        var ed = new CodeEditor { Language = "cs", Text = "using System;\n" };
        w.Content = ed;
        w.RenderFrame();
        ed.Focus();
        ed.MoveTo(1, 0);
        w.SimulateKeys("Con");
        bool opened = ed.CompletionOpen && ed.SelectedCompletion?.Label == "Console";
        w.SimulateKeys("\n");
        bool inserted = ed.LineAt(1) == "Console" && !ed.CompletionOpen;
        w.SimulateKeys(".wl");
        bool members = ed.CompletionOpen && ed.SelectedCompletion?.Label == "WriteLine";
        w.SimulateKeys("\n");
        var s = ed.CurrentSignature;
        c.That(opened && inserted && members && ed.LineAt(1) == "Console.WriteLine(" && s != null && s.Name == "WriteLine",
            "editor: Con + Enter, .wl + Enter -> '" + ed.LineAt(1) + "', signature " + (s == null ? "none" : s.Name));
        w.SimulateKeys("\"teks\")");
        bool closed = ed.CurrentSignature == null;
        ed.Text = "int jumlah = 0;\n";
        ed.MoveTo(1, 0);
        w.SimulateKeys("ju");
        bool open2 = ed.CompletionOpen;
        w.SimulateKeys(((char)27).ToString());
        bool esc = !ed.CompletionOpen && ed.LineAt(1) == "ju";
        w.SimulateKeys(Keys.CtrlSpace.ToString());
        bool ctrlSpace = ed.CompletionOpen && ed.SelectedCompletion?.Label == "jumlah";
        w.SimulateKeys(Keys.Down.ToString());
        bool down = ed.CompletionIndex == 1 || ed.CompletionItems.Count == 1;
        w.SimulateKeys("\t");
        w.RenderFrame();
        c.That(closed && open2 && esc && ctrlSpace && down && !ed.CompletionOpen && ed.LineAt(1) != "ju",
            "editor: ')' ends the signature, Esc closes, Ctrl+Space reopens, Down + Tab accept ('" + ed.LineAt(1) + "')");
        // Up / Down walk a call's overloads while its signature shows
        ed.Text = "";
        ed.MoveTo(0, 0);
        w.SimulateKeys("Math.Round(");
        if (ed.CompletionOpen) w.SimulateKeys(((char)27).ToString());
        var s0 = ed.CurrentSignature;
        int first = s0?.Index ?? -1;
        w.SimulateKeys(Keys.Down.ToString());
        var s1 = ed.CurrentSignature;
        w.SimulateKeys("1");
        var s2 = ed.CurrentSignature;
        c.That(s0 != null && s0.Count == 3 && s1 != null && s1.Index == (first + 1) % 3 && s2 != null && s2.Index == s1.Index && ed.LineAt(0) == "Math.Round(1",
            "editor: Down shows the next overload of Math.Round, and it stays while typing (" + (s1 == null ? "none" : s1.Index + 1 + "/" + s1.Count) + ")");
    }
}
