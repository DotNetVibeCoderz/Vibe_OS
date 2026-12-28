namespace CodeMentorAI;

internal static class Review
{
    internal static readonly string[] Languages = { "C#", "Rust", "Python", "Blood" };
    internal static readonly string[] Examples = {
        "int total = 0;\nfor (int i = 0; i <= items.Length; i++) {\n    total += items[i];\n}\nreturn total;",
        "let mut sum = 0;\nfor x in values {\n    sum += x;\n}\nreturn sum;",
        "for x in points:\n    for y in points:\n        print(x, y)",
        "let mut i = 0;\nwhile i < n {\n    i = i + 1;\n}\nreturn i;"
    };
    internal record Report(string Order,string Notes,string[] Lines);
    internal static Report Analyze(string code,int language,bool english)
    {
        if (code.Trim().Length == 0 || code.Length > 12000) throw new FormatException();
        string T(string id,string en) => english ? en : id;
        var notes = new List<string>();
        var rows = new List<string>();
        var nesting = new Stack<int>();
        bool python = language == 2;
        int depth = 0, most = 0, line = 0;
        bool halves = false;
        foreach (var original in code.Replace("\r","").Split('\n'))
        {
            line++;
            var raw = original.Replace("\t","    ");
            var s = raw.Trim();
            if (s.Length == 0) continue;
            bool comment = s.StartsWith(python ? "#" : "//");
            int position = python ? raw.Length-raw.TrimStart().Length : Math.Max(0,depth-(s.StartsWith("}") ? 1 : 0));
            if (!comment)
                while (nesting.Count > 0 && nesting.Peek() >= position) nesting.Pop();
            bool loop = !comment && new[]{"for ","for(","while ","while(","foreach ","foreach("}.Any(prefix => s.StartsWith(prefix));
            if (loop)
            {
                nesting.Push(position);
                most = Math.Max(most,nesting.Count);
                if (s.Contains(" *= 2") || s.Contains(" /= 2")) halves = true;
            }
            if (!comment)
            {
                depth += s.Count(c => c == '{')-s.Count(c => c == '}');
                halves |= nesting.Count > 0 && (s.Contains(" //= 2") || s.Contains(" /= 2") || s.Contains(" >>= 1"));
                if (s.Contains("<=") && (s.Contains(".Length") || s.Contains("len(")))
                    notes.Add($"L{line}  "+T("Periksa batas indeks. Gunakan < untuk indeks mulai nol.","Check the bound. Use < for zero-based indexing."));
                if (s.EndsWith("/ 0;") || s.EndsWith("/ 0"))
                    notes.Add($"L{line}  "+T("Pembagi nol. Periksa nilai sebelum membagi.","Zero divisor. Check the value before dividing."));
                if (s.Contains(".unwrap()"))
                    notes.Add($"L{line}  "+T("Tangani hasil kosong atau galat secara eksplisit.","Handle missing values or errors explicitly."));
            }
            string action = comment ? T("Komentar","Comment") : loop ? T("Ulang","Loop") :
                s.StartsWith("return") ? T("Hasil","Return") :
                s.StartsWith("if ") ? T("Kondisi","Branch") :
                s.Contains('=') ? T("Isi nilai","Assign") : T("Langkah","Step");
            rows.Add($"{line,2}  {action,-9}  {s}");
        }
        if (!python && depth != 0) notes.Add(T("Periksa pasangan kurung kurawal.","Check matching braces."));
        if (most > 1) notes.Add(T("Periksa apakah indeks atau tabel pencarian bisa mengganti loop dalam.",
            "Consider whether an index or lookup table could replace the inner loop."));
        if (notes.Count == 0) notes.Add(T("Uji masukan kosong, satu elemen dan batas ukuran.","Test empty input, one item and size limits."));
        string order = most switch { 0 => "O(1)", 1 => halves ? "O(log n)" : "O(n)", 2 => "O(n^2)", _ => $"O(n^{most})" };
        return new Report(order,string.Join("\n",notes),rows.ToArray());
    }
}

internal sealed class Quiz
{
    internal int Stage, Correct, Attempts;
    internal string Question => Stage switch
    {
        0 => "return items[0]",
        1 => "for x in items: print(x)",
        2 => "while n > 1: n //= 2",
        _ => "for x in items:\n    for y in items: print(x, y)"
    };
    internal static readonly string[] Answers = { "O(1)", "O(n)", "O(log n)", "O(n^2)" };
    internal bool Grade(int answer)
    {
        Attempts++;
        bool ok = answer == Stage;
        if (ok) Correct++;
        Stage = ok ? (Stage+1)%4 : Math.Max(0,Stage-1);
        return ok;
    }
}
