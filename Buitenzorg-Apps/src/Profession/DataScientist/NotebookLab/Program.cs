using Assist;
using Buitenzorg.App;
using Buitenzorg.UI;
using NotebookLab;

internal sealed class NotebookApp : Desk
{
    static int Main(string[] args) => new NotebookApp().Start(args);
    protected override string Title => "NotebookLab";

    List<NbCell> cells = NotebookEngine.RunAll(NotebookEngine.DefaultCells());
    int selected = 2;

    void RunNotebook()
    {
        cells = NotebookEngine.RunAll(cells);
        Notice = T("Seluruh 4 sel selesai dieksekusi!", "All 4 notebook cells executed!");
    }

    void ExportIpynb()
    {
        string json = NotebookEngine.ExportIpynb(cells);
        string file = "/disk/DOCS/NB" + Guid.NewGuid().ToString("N")[..5] + ".IPYNB";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, json)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var cur = cells[selected];
        string prompt = AI.Local
            ? "Python data science code for " + cur.Title
            : $"Given this notebook cell '{cur.Title}' with code:\n{cur.Source}\nand output:\n{cur.Output}\nSuggest the next analytical hypothesis and pandas/numpy snippet in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Notebook AI", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        var cur = cells[selected];

        // Left panel: Notebook Cell Outline & Kernel Actions
        Block(20, 77, 325, 448, P.Panel);
        Text(40, 96, T("Daftar Sel Notebook", "Notebook Cells"), P.Ink, 18, true);
        Text(40, 122, "Kernel: Buitenzorg DataSci v4 (.IPYNB)", P.Cyan, 12);

        for (int i = 0; i < cells.Count; i++)
        {
            int idx = i;
            var c = cells[i];
            string tag = c.Kind == "code" ? $"In [{i + 1}]" : "MD";
            Button(40, 150 + i * 44, 286, $"{tag} · {c.Title}", () => selected = idx, i == selected, 36);
        }

        Button(40, 344, 286, T("▶ Jalankan Semua Sel (Run All)", "▶ Run All Cells"), RunNotebook, true, 38);
        Button(40, 394, 286, T("Edit Kode / Teks Sel Aktif", "Edit Active Cell Source"), () =>
            Edit(cur.Title, cur.Source.Replace("\n", " ; "), s =>
            {
                if (s.Length < 2) throw new FormatException();
                cells[selected] = cur with { Source = s.Replace(" ; ", "\n") };
                RunNotebook();
            }, false, 240), false, 34);

        Button(40, 458, 138, T("Ekspor .IPYNB", "Export .IPYNB"), ExportIpynb);
        Button(188, 458, 138, AI.Local ? "Local GGUF" : T("Bantu Kode AI", "AI Code Help"), AskAi, true);

        // Right panel: Active Cell Source + Live Output + Mini Vector Bar Plot
        Block(360, 77, 540, 448, P.Panel);
        Text(382, 96, $"{cur.Title}  ({cur.Kind.ToUpperInvariant()})", P.Gold, 17, true);

        Block(382, 130, 496, 102, P.Bg);
        Text(396, 138, "SOURCE:", P.Cyan, 11, true);
        Lines(396, 156, cur.Source, 56, 4, P.Ink, 13);

        Block(382, 242, 496, 106, P.Surface);
        Text(396, 250, "LIVE OUTPUT:", P.Accent, 11, true);
        Lines(396, 268, cur.Output, 56, 4, P.Ink, 13);

        // Mini Vector Chart Box
        Block(382, 358, 496, 88, P.Bg);
        Text(396, 366, T("Visualisasi Vektor Sel Aktif:", "Active Cell Vector Visualization:"), P.Gold, 11, true);
        var vals = cur.PlotValues ?? [12, 15, 18, 22, 26, 31];
        double minV = vals.Min(), maxV = vals.Max();
        double span = Math.Max(1e-6, maxV - Math.Min(0, minV));
        for (int i = 0; i < Math.Min(10, vals.Length); i++)
        {
            double norm = (vals[i] - Math.Min(0, minV)) / span;
            int bh = Math.Clamp((int)Math.Round(norm * 46.0), 6, 46);
            int bx = 402 + i * 46;
            D.FillRoundRect(new Rect(bx, 438 - bh, 30, bh), 4, i % 2 == 0 ? P.Accent : P.Cyan);
        }

        Button(382, 458, 496, T("Pratinjau JSON Jupyter (.IPYNB v4)", "Preview Jupyter JSON (.IPYNB v4)"), () =>
            ReadAll("NotebookLab .IPYNB", NotebookEngine.ExportIpynb(cells)), true);
    }

    protected override void Verify()
    {
        var ran = NotebookEngine.RunAll(NotebookEngine.DefaultCells());
        Check(ran[2].Output.Contains("mean(x) = 20.667"), "live mean calculation");
        Check(ran[2].Output.Contains("corr(x, y) = 0.99"), "live pearson correlation");
        Check(ran[3].Output.Contains("linreg(x, y)"), "live ols regression");
        Check(ran[3].PlotValues != null && ran[3].PlotValues.Length == 6, "zscore vector output");
        string ipynb = NotebookEngine.ExportIpynb(ran);
        Check(ipynb.Contains("\"nbformat\": 4") && ipynb.Contains("\"cell_type\": \"code\""), "valid jupyter ipynb v4");
        Check(AI.Ask("Jupyter", 6).Length > 0, "local ai");
    }
}
