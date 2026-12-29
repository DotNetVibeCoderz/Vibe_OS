using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace PerkaraDesk.Core;

public record Matter(
    string Number,
    string SubjectId,
    string SubjectEn,
    string Court,
    string Category,
    string OpposingParty,
    long ClaimIdr,
    int StageIdx,          // 0=Gugatan, 1=Mediasi, 2=Pembuktian, 3=Putusan, 4=Banding, 5=Kasasi
    string HearingDate,
    string AppealDeadline,
    string ReviewDeadline)
{
    public static DateTime Parse(string value) => DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static int DaysLeft(string date, DateTime today) => date == "-" ? 999 : (Parse(date) - today.Date).Days;
}

public record Exhibit(int Id, int CaseIdx, string Code, string Title, string Category, string FileName, int Bytes, string Sha256Hex, bool Verified);

public sealed class Registry
{
    public List<Matter> Cases { get; } = new();
    public List<Exhibit> Exhibits { get; } = new();
    public int SelectedCaseIdx { get; set; }
    public int ContractTemplateIdx { get; set; } // 0=PKS, 1=Sewa Komersial, 2=Somasi Wanprestasi, 3=NDA
    public bool ClauseForceMajeure { get; set; } = true;
    public bool ClauseArbitrationBani { get; set; } = true;
    public bool ClausePenaltyDaily { get; set; } = true;
    public string PartyA { get; set; } = "PT Nusantara Infrastruktur Tbk";
    public string PartyB { get; set; } = "CV Karya Mandiri Bogor";
    public string ContractScope { get; set; } = "Pembangunan Struktur Jembatan & Drainase Ruas Pajajaran";
    public string ContractValue { get; set; } = "Rp 2.450.000.000";
    public DateTime RefToday { get; } = new(2026, 12, 29);
    public int StateVersion { get; private set; } = 1;
    public string DirectoryPath { get; }
    public string DbPath => Path.Combine(DirectoryPath, "CASES.DB");

    public Matter CurrentCase => Cases[Math.Clamp(SelectedCaseIdx, 0, Math.Max(0, Cases.Count - 1))];

    public Registry(string dir)
    {
        DirectoryPath = dir;
        Directory.CreateDirectory(dir);
        SeedDefaultMatters();
        if (File.Exists(DbPath)) TryLoad();
        else Write();
    }

    void SeedDefaultMatters()
    {
        Cases.Clear();
        Cases.AddRange(new[]
        {
            new Matter("142/Pdt.G/2026/PN.Bgr", "Wanprestasi Kontrak Konstruksi", "Construction Breach of Contract", "PN Bogor", "Perdata", "CV Karya Mandiri", 2450000000L, 2, "2027-01-06", "2027-01-20", "2027-02-05"),
            new Matter("088/G/2026/PTUN.Bdg", "Pembatalan Sertifikat Ganda SHM", "Dual Land Title Annulment (TUN)", "PTUN Bandung", "TUN", "Kantor Pertanahan", 4100000000L, 3, "2027-01-03", "2027-01-12", "2027-01-26"),
            new Matter("319/Pdt.Sus-PHI/2026/PN.Jkt.Pst", "Perselisihan PHK & Pesangon", "Industrial Relations Severance", "PN Jakarta Pusat", "PHI", "Serikat Pekerja", 680000000L, 1, "2027-01-14", "2027-01-28", "2027-02-14"),
            new Matter("015/BANI/ARB/2026", "Arbitrase Pasokan Logistik Pelabuhan", "Port Logistics Arbitration", "BANI Jakarta", "Arbitrase", "PT Samudra Logistik", 1850000000L, 4, "2027-01-09", "2027-01-23", "2027-02-10"),
        });

        Exhibits.Clear();
        Exhibits.AddRange(new[]
        {
            new Exhibit(1, 0, "P-1", "Akta Perjanjian Kerja Sama No. 47", "Akta Notaris", "P01_AKTA_PKS.PDF", 842100, ComputeSha256("P01_AKTA_PKS_2026_BOGOR"), true),
            new Exhibit(2, 0, "P-2", "Bukti Transfer Termin I & II (BCA)", "Bukti Keuangan", "P02_TRANSFER_BCA.PDF", 314200, ComputeSha256("P02_BCA_TERMIN_1_2"), true),
            new Exhibit(3, 0, "P-3", "Surat Somasi I & II + Tanda Terima", "Korespondensi", "P03_SOMASI_RESMI.PDF", 198400, ComputeSha256("P03_SOMASI_WANPRESTASI"), true),
            new Exhibit(4, 1, "P-1", "Salinan SHM No. 1042 Kel. Babakan", "Sertifikat BPN", "P01_SHM_1042.PDF", 512800, ComputeSha256("P01_SHM_BABAKAN_BPN"), true),
            new Exhibit(5, 1, "P-2", "Peta Bidang Kadastral TM-3° BPN", "Surat Ukur", "P02_PETA_TM3.PNG", 420600, ComputeSha256("P02_SURAT_UKUR_TM3"), true),
            new Exhibit(6, 2, "P-1", "Perjanjian Kerja Waktu Tidak Tertentu", "Kontrak Kerja", "P01_PKWTT.PDF", 264000, ComputeSha256("P01_PKWTT_2026"), true),
            new Exhibit(7, 3, "P-1", "Bill of Lading & Manifest Kontainer", "Dokumen Kapal", "P01_BL_MANIFEST.PDF", 618900, ComputeSha256("P01_BL_SAMUDRA"), true),
        });
    }

    public static string ComputeSha256(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputeSha256Bytes(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public List<Exhibit> CurrentExhibits() => Exhibits.Where(e => e.CaseIdx == SelectedCaseIdx).ToList();
    public long TotalClaimIdr => Cases.Sum(c => c.ClaimIdr);
    public int UrgentDeadlinesCount => Cases.Count(c => Matter.DaysLeft(c.HearingDate, RefToday) <= 10 || Matter.DaysLeft(c.AppealDeadline, RefToday) <= 14);

    public void AdvanceCaseStage()
    {
        var c = CurrentCase;
        Cases[SelectedCaseIdx] = c with { StageIdx = (c.StageIdx + 1) % 6 };
        StateVersion++;
        Write();
    }

    public Exhibit AddDigitalExhibit(string title, string category, string payloadText)
    {
        int nextNum = CurrentExhibits().Count + 1;
        string code = $"P-{nextNum}";
        string fname = $"EX_{SelectedCaseIdx + 1}_{nextNum:D2}.TXT";
        byte[] data = Encoding.UTF8.GetBytes(payloadText);
        File.WriteAllBytes(Path.Combine(DirectoryPath, fname), data);
        var ex = new Exhibit(Exhibits.Count + 1, SelectedCaseIdx, code, title, category, fname, data.Length, ComputeSha256Bytes(data), true);
        Exhibits.Add(ex);
        StateVersion++;
        Write();
        return ex;
    }

    public string[] BuildContractLines(bool english)
    {
        string[] tplNames = english
            ? new[] { "COOPERATION AGREEMENT (PKS)", "COMMERCIAL LEASE AGREEMENT", "FORMAL DEMAND NOTICE (SOMASI)", "NON-DISCLOSURE AGREEMENT (NDA)" }
            : new[] { "PERJANJIAN KERJA SAMA (PKS)", "PERJANJIAN SEWA KOMERSIAL", "SURAT SOMASI WANPRESTASI", "PERJANJIAN KERAHASIAAN (NDA)" };

        var lines = new List<string>
        {
            $"═══ {tplNames[ContractTemplateIdx]} — DRAF HUKUM RESMI ═══",
            $"{(english ? "Matter Ref" : "Ref. Perkara")}: {CurrentCase.Number}  |  {(english ? "Jurisdiction" : "Yurisdiksi")}: {CurrentCase.Court}",
            "",
            english ? "ARTICLE 1 — PARTIES" : "PASAL 1 — PARA PIHAK",
            $"(1) {PartyA} ({(english ? "First Party" : "Pihak Pertama")})",
            $"(2) {PartyB} ({(english ? "Second Party" : "Pihak Kedua")})",
            "",
            english ? "ARTICLE 2 — OBJECT & COMMERCIAL VALUE" : "PASAL 2 — OBJEK & NILAI KOMERSIAL",
            $"{(english ? "Scope" : "Ruang Lingkup")}: {ContractScope}",
            $"{(english ? "Contract Value" : "Nilai Pekerjaan")}: {ContractValue} (excl. PPN 11% · KUHPerdata Pasal 1338)",
        };
        int art = 3;
        if (ClausePenaltyDaily)
        {
            lines.Add("");
            lines.Add(english ? $"ARTICLE {art++} — LIQUIDATED DAMAGES & DEFAULT" : $"PASAL {art++} — DENDA KETERLAMBATAN & WANPRESTASI");
            lines.Add(english
                ? "Delay beyond delivery milestone incurs 0.1% daily penalty capped at 5% of total value (Art. 1243 Civil Code)."
                : "Keterlambatan penyerahan dikenai denda 0,1% per hari (maks. 5% nilai kontrak) sesuai Pasal 1243 KUHPerdata.");
        }
        if (ClauseForceMajeure)
        {
            lines.Add("");
            lines.Add(english ? $"ARTICLE {art++} — FORCE MAJEURE (KEADAAN KAHAR)" : $"PASAL {art++} — KEADAAN KAHAR (FORCE MAJEURE)");
            lines.Add(english
                ? "Natural disasters, war, or government decrees require written notice within 7 calendar days with official proof."
                : "Bencana alam, kerusuhan, atau regulasi pemerintah wajib diberitahukan tertulis maksimal 7 hari kalender.");
        }
        if (ClauseArbitrationBani)
        {
            lines.Add("");
            lines.Add(english ? $"ARTICLE {art++} — DISPUTE RESOLUTION (BANI ARBITRATION)" : $"PASAL {art++} — PENYELESAIAN SENGKETA (ARBITRASE BANI)");
            lines.Add(english
                ? "Unresolved disputes after 30 days of negotiation shall be settled exclusively by BANI under Law No. 30/1999."
                : "Sengketa yang tidak selesai melalui musyawarah 30 hari diselesaikan secara final melalui BANI (UU No. 30/1999).");
        }
        lines.Add("");
        lines.Add(english ? "SIGNED DIGITALLY · PREPARED VIA PERKARADESK BUITENZORG OS" : "DISIAPKAN MELALUI PERKARADESK · BUITENZORG OS");
        return lines.ToArray();
    }

    public (string TxtPath, string HtmlPath) ExportContractDraft(bool english)
    {
        var lines = BuildContractLines(english);
        string baseName = $"CONTRACT_TPL{ContractTemplateIdx + 1}";
        string txtPath = Path.Combine(DirectoryPath, baseName + ".TXT");
        string htmlPath = Path.Combine(DirectoryPath, baseName + ".HTML");
        File.WriteAllLines(txtPath, lines);

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>PerkaraDesk Legal Draft</title></head>");
        sb.Append("<body style=\"font-family:Georgia,serif;max-width:740px;margin:32px auto;line-height:1.65;color:#0f172a;padding:28px;border:1px solid #cbd5e1;\">");
        foreach (string ln in lines)
        {
            if (ln.StartsWith("═══")) sb.Append($"<h1 style=\"text-align:center;font-size:18px;border-bottom:2px solid #0d9488;padding-bottom:10px;\">{WebUtility.HtmlEncode(ln.Trim('═', ' '))}</h1>");
            else if (ln.StartsWith("PASAL ") || ln.StartsWith("ARTICLE ")) sb.Append($"<h2 style=\"font-size:14px;color:#0f766e;margin-top:18px;\">{WebUtility.HtmlEncode(ln)}</h2>");
            else if (ln.Length > 0) sb.Append($"<p style=\"margin:6px 0;\">{WebUtility.HtmlEncode(ln)}</p>");
        }
        sb.Append("</body></html>");
        File.WriteAllText(htmlPath, sb.ToString());
        return (txtPath, htmlPath);
    }

    public void Write()
    {
        var tCases = new Sqlite3File.TableDef
        {
            Name = "matters",
            CreateSql = "CREATE TABLE matters(number TEXT, subj_id TEXT, subj_en TEXT, court TEXT, cat TEXT, opp TEXT, claim INTEGER, stage INTEGER, hearing TEXT, appeal TEXT, review TEXT)"
        };
        foreach (var m in Cases)
            tCases.Rows.Add((tCases.Rows.Count + 1, new object?[] { m.Number, m.SubjectId, m.SubjectEn, m.Court, m.Category, m.OpposingParty, m.ClaimIdr, m.StageIdx, m.HearingDate, m.AppealDeadline, m.ReviewDeadline }));

        var tEx = new Sqlite3File.TableDef
        {
            Name = "exhibits",
            CreateSql = "CREATE TABLE exhibits(case_idx INTEGER, code TEXT, title TEXT, cat TEXT, filename TEXT, bytes INTEGER, sha256 TEXT, verified INTEGER)"
        };
        foreach (var e in Exhibits)
            tEx.Rows.Add((e.Id, new object?[] { e.CaseIdx, e.Code, e.Title, e.Category, e.FileName, e.Bytes, e.Sha256Hex, e.Verified ? 1 : 0 }));

        string tmp = Path.ChangeExtension(DbPath, "TMP");
        Sqlite3File.Write(tmp, new[] { tCases, tEx });
        File.Move(tmp, DbPath, true);
    }

    void TryLoad()
    {
        try
        {
            var tables = Sqlite3File.Read(DbPath);
            if (!tables.ContainsKey("matters") || tables["matters"].Count == 0 || tables["matters"][0].Values.Length < 11) return;
            Cases.Clear();
            foreach (var row in tables["matters"])
            {
                var a = row.Values;
                Cases.Add(new Matter((string)a[0]!, (string)a[1]!, (string)a[2]!, (string)a[3]!, (string)a[4]!, (string)a[5]!,
                    Convert.ToInt64(a[6]), Convert.ToInt32(a[7]), (string)a[8]!, (string)a[9]!, (string)a[10]!));
            }
            Exhibits.Clear();
            if (tables.TryGetValue("exhibits", out var exRows))
            {
                foreach (var row in exRows)
                {
                    var a = row.Values;
                    if (a.Length < 8) continue;
                    Exhibits.Add(new Exhibit((int)row.RowId, Convert.ToInt32(a[0]), (string)a[1]!, (string)a[2]!, (string)a[3]!, (string)a[4]!, Convert.ToInt32(a[5]), (string)a[6]!, Convert.ToInt32(a[7]) != 0));
                }
            }
        }
        catch { SeedDefaultMatters(); }
    }

    public static string FormatBillion(long idr)
    {
        if (idr >= 1_000_000_000L) return string.Format(CultureInfo.InvariantCulture, "Rp {0:F2} M", idr / 1_000_000_000.0);
        if (idr >= 1_000_000L) return string.Format(CultureInfo.InvariantCulture, "Rp {0:F0} Jt", idr / 1_000_000.0);
        return "Rp " + idr.ToString("N0", CultureInfo.InvariantCulture).Replace(',', '.');
    }
}
