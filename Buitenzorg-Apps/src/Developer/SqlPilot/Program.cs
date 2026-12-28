using Assist;
using Buitenzorg.App;
using SqlPilot;
using System.Text;

internal sealed class SqlApp : Desk
{
    static int Main(string[] args) => new SqlApp().Start(args);
    protected override string Title => "SqlPilot";

    string question = "Total omzet penjualan per kota";
    string dbPath = "";

    protected override void Init()
    {
        string dir = Directory.Exists("/disk") ? "/disk/SQLPILOT" : Path.Combine(Path.GetTempPath(), "buitenzorg_sqlpilot");
        dbPath = SqlEngine.WriteDemoSqlite(dir);
    }

    void ExportCsv()
    {
        var res = SqlEngine.RunNaturalQuery(question);
        string csv = SqlEngine.ExportCsv(res);
        string file = "/disk/DOCS/SQL" + Guid.NewGuid().ToString("N")[..5] + ".CSV";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, csv)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var res = SqlEngine.RunNaturalQuery(question);
        string prompt = AI.Local
            ? "SQL SELECT for " + question[..Math.Min(65, question.Length)]
            : $"Given SQLite schema `orders(id, city, product, qty, total_k)`, write a safe read-only SELECT query and explain the query plan for: '{question}'. Current SQL: {res.Sql}. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "SqlPilot AI", AI.Ask(prompt, 380));
    }

    protected override void Draw()
    {
        var res = SqlEngine.RunNaturalQuery(question);

        // Left panel: NL prompt + quick query presets + Guard Tester
        Block(20, 77, 345, 448, P.Panel);
        Text(40, 96, T("Tanya Database SQLite", "Ask SQLite Database"), P.Ink, 18, true);
        Button(40, 134, 305, T("Tulis Pertanyaan NL / SQL", "Type NL Question"), () =>
            Edit("Total omzet per kota", question, s => { if (s.Length < 2) throw new FormatException(); question = s; }, false, 140));
        Lines(42, 176, question, 35, 2, P.Gold, 13);

        Text(40, 224, T("Preset Cepat & Uji Keamanan:", "Quick Presets & Guard Test:"), P.Cyan, 12, true);
        Button(40, 248, 305, T("Total omzet per kota (GROUP BY)", "Revenue by city (GROUP BY)"), () => question = "Total omzet penjualan per kota", question.Contains("kota"), 32);
        Button(40, 286, 305, T("Pesanan di Bogor (WHERE)", "Orders in Bogor (WHERE)"), () => question = "Pesanan di Bogor", question.Contains("Bogor"), 32);
        Button(40, 324, 305, T("4 transaksi tertinggi (LIMIT 4)", "Top 4 orders (LIMIT 4)"), () => question = "Top 4 transaksi tertinggi", question.Contains("Top"), 32);
        Button(40, 362, 305, T("Uji Guard: DROP TABLE (Blokir)", "Test Guard: DROP TABLE (Block)"), () => question = "DROP TABLE orders", res.Blocked, 32);

        Text(40, 412, $"DB: {Path.GetFileName(dbPath)} (8 rows · SQLite 3)", P.Ink2, 12);
        Button(40, 460, 148, T("Ekspor .CSV", "Export .CSV"), ExportCsv);
        Button(197, 460, 148, AI.Local ? "Local GGUF" : T("Tanya AI SQL", "Ask AI SQL"), AskAi, true);

        // Right panel: Generated SQL + Read-Only Guard + Query Plan + Results Table
        Block(380, 77, 520, 448, P.Panel);
        Text(402, 96, T("Kueri SQL & EXPLAIN PLAN", "Generated SQL & EXPLAIN PLAN"), P.Ink, 17, true);
        Text(718, 99, res.Blocked ? T("DIBLOKIR!", "BLOCKED!") : "READ-ONLY OK", res.Blocked ? P.Red : P.Accent, 12, true);

        Block(402, 128, 476, 66, res.Blocked ? 0x3A1618 : P.Surface);
        Lines(416, 138, res.Sql, 54, 2, res.Blocked ? P.Red : P.Cyan, 13);

        Text(402, 206, "EXPLAIN QUERY PLAN:", P.Gold, 12, true);
        Lines(402, 224, res.Plan, 58, 2, P.Ink2, 12);

        // Results table
        Block(402, 268, 476, 182, P.Surface);
        string hdr = string.Join("  |  ", res.Columns.Select(c => c.PadRight(9)));
        Text(416, 278, hdr, P.Accent, 12, true);
        int ry = 304;
        foreach (var row in res.Rows.Take(5))
        {
            string line = string.Join("  |  ", row.Select(v => (v.Length > 11 ? v[..11] : v).PadRight(9)));
            Text(416, ry, line, res.Blocked ? P.Red : P.Ink, 12);
            ry += 26;
        }

        Button(402, 460, 476, T("Salin SQL ke Clipboard", "Copy SQL to Clipboard"), () =>
        {
            if (Clipboard.SetText(res.Sql)) Notice = T("SQL tersalin!", "SQL copied!");
        }, true);
    }

    protected override void Verify()
    {
        var grp = SqlEngine.RunNaturalQuery("Total omzet penjualan per kota");
        Check(!grp.Blocked && grp.Rows.Count == 5 && grp.Sql.Contains("GROUP BY"), "group by nl2sql");
        var bog = SqlEngine.RunNaturalQuery("Pesanan di Bogor");
        Check(!bog.Blocked && bog.Rows.Count == 3, "where bogor filter");
        var blk = SqlEngine.RunNaturalQuery("DROP TABLE orders");
        Check(blk.Blocked && !SqlEngine.IsReadOnlySafe("DELETE FROM orders", out _), "read-only guard");
        byte[] hdr = File.ReadAllBytes(dbPath);
        var tbls = Sqlite3File.Read(dbPath);
        Check(Encoding.ASCII.GetString(hdr, 0, 15) == "SQLite format 3" && tbls["orders"].Count == 8, "sqlite3 binary db");
        Check(SqlEngine.ExportCsv(grp).Contains("Bogor"), "csv export");
        Check(AI.Ask("SQL", 6).Length > 0, "local ai");
    }
}
