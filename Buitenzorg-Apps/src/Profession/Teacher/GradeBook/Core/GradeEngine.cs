using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GradeBook.Core;

public sealed class StudentRecord
{
    public int Id { get; init; }
    public string Nis { get; init; } = "";
    public string Name { get; init; } = "";
    public int Tugas { get; set; }  // 25%
    public int Uts { get; set; }    // 35%
    public int Uas { get; set; }    // 40%
    public string Attendance { get; set; } = "Hadir"; // Hadir, Izin, Sakit, Alfa

    public double FinalScore => Math.Round(Tugas * 0.25 + Uts * 0.35 + Uas * 0.40, 1);
    public string Predicate => FinalScore switch
    {
        >= 88.0 => "A",
        >= 75.0 => "B",
        >= 62.0 => "C",
        _ => "D"
    };
}

public sealed class GradeEngine
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "GRADEBOOK.DB");
    public string ClassTitle { get; } = "XI IPA-1 · Matematika & Fisika";
    public int Kkm { get; set; } = 75;
    public int SelectedIdx { get; set; }
    public int StateVersion { get; private set; } = 1;
    public List<StudentRecord> Students { get; } = new();

    public GradeEngine(string? dataDir = null)
    {
        DataDir = dataDir ?? (Directory.Exists("/disk") ? "/disk/GRADEBOOK" : Path.Combine(Path.GetTempPath(), "buitenzorg_gradebook"));
        LoadClass();
    }

    public void LoadClass()
    {
        Students.Clear();
        Students.Add(new StudentRecord { Id = 1,  Nis = "2601", Name = "Alya Rahma",      Tugas = 92, Uts = 88, Uas = 94, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 2,  Nis = "2602", Name = "Budi Santoso",    Tugas = 80, Uts = 76, Uas = 82, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 3,  Nis = "2603", Name = "Citra Lestari",   Tugas = 95, Uts = 92, Uas = 96, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 4,  Nis = "2604", Name = "Dimas Pratama",   Tugas = 70, Uts = 66, Uas = 68, Attendance = "Sakit" });
        Students.Add(new StudentRecord { Id = 5,  Nis = "2605", Name = "Eka Putri",       Tugas = 86, Uts = 84, Uas = 88, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 6,  Nis = "2606", Name = "Fajar Nugroho",   Tugas = 64, Uts = 58, Uas = 62, Attendance = "Alfa" });
        Students.Add(new StudentRecord { Id = 7,  Nis = "2607", Name = "Gita Salsabila",  Tugas = 90, Uts = 85, Uas = 91, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 8,  Nis = "2608", Name = "Hendra Wijaya",   Tugas = 78, Uts = 74, Uas = 79, Attendance = "Izin" });
        Students.Add(new StudentRecord { Id = 9,  Nis = "2609", Name = "Intan Permata",   Tugas = 88, Uts = 90, Uas = 92, Attendance = "Hadir" });
        Students.Add(new StudentRecord { Id = 10, Nis = "2610", Name = "Joko Susilo",     Tugas = 74, Uts = 72, Uas = 77, Attendance = "Hadir" });
        SaveSqlite();
        StateVersion++;
    }

    public double ClassAverage()
    {
        double sum = 0;
        foreach (var s in Students) sum += s.FinalScore;
        return Students.Count > 0 ? Math.Round(sum / Students.Count, 1) : 0;
    }

    public int PassCount() { int n = 0; foreach (var s in Students) if (s.FinalScore >= Kkm) n++; return n; }
    public double PassRatePct() => Students.Count > 0 ? Math.Round(PassCount() * 100.0 / Students.Count, 1) : 0;
    public double MaxScore() { double m = 0; foreach (var s in Students) if (s.FinalScore > m) m = s.FinalScore; return m; }
    public double MinScore() { double m = 100; foreach (var s in Students) if (s.FinalScore < m) m = s.FinalScore; return m; }

    public int[] GradeBuckets()
    {
        int[] b = new int[4]; // 0=A, 1=B, 2=C, 3=D
        foreach (var s in Students)
        {
            if (s.Predicate == "A") b[0]++;
            else if (s.Predicate == "B") b[1]++;
            else if (s.Predicate == "C") b[2]++;
            else b[3]++;
        }
        return b;
    }

    public void AdjustScore(int idx, string field, int delta)
    {
        if (idx < 0 || idx >= Students.Count) return;
        var s = Students[idx];
        if (field == "tugas") s.Tugas = Math.Clamp(s.Tugas + delta, 0, 100);
        else if (field == "uts") s.Uts = Math.Clamp(s.Uts + delta, 0, 100);
        else if (field == "uas") s.Uas = Math.Clamp(s.Uas + delta, 0, 100);
        SaveSqlite();
        StateVersion++;
    }

    public void CycleAttendance(int idx)
    {
        if (idx < 0 || idx >= Students.Count) return;
        var s = Students[idx];
        s.Attendance = s.Attendance switch { "Hadir" => "Izin", "Izin" => "Sakit", "Sakit" => "Alfa", _ => "Hadir" };
        SaveSqlite();
        StateVersion++;
    }

    public string SaveSqlite()
    {
        Directory.CreateDirectory(DataDir);
        var tStu = new Sqlite3File.TableDef
        {
            Name = "students",
            CreateSql = "CREATE TABLE students (id INTEGER PRIMARY KEY, nis TEXT, name TEXT, tugas INTEGER, uts INTEGER, uas INTEGER, final_score REAL, predicate TEXT, attendance TEXT)"
        };
        foreach (var s in Students)
            tStu.Rows.Add((s.Id, new object?[] { (long)s.Id, s.Nis, s.Name, (long)s.Tugas, (long)s.Uts, (long)s.Uas, s.FinalScore, s.Predicate, s.Attendance }));

        var tMeta = new Sqlite3File.TableDef
        {
            Name = "class_summary",
            CreateSql = "CREATE TABLE class_summary (id INTEGER PRIMARY KEY, class_name TEXT, kkm INTEGER, avg_score REAL, pass_pct REAL)"
        };
        tMeta.Rows.Add((1, new object?[] { 1L, ClassTitle, (long)Kkm, ClassAverage(), PassRatePct() }));

        Sqlite3File.Write(DbPath, new[] { tStu, tMeta });
        return DbPath;
    }

    public string ExportCsv()
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, "RAPOR_XI_IPA1.CSV");
        var sb = new StringBuilder();
        sb.AppendLine($"# CLASS={ClassTitle},KKM={Kkm},AVG={ClassAverage():F1},PASS_PCT={PassRatePct():F1}%");
        sb.AppendLine("NIS,Name,Tugas25,UTS35,UAS40,Final,Predicate,Status,Attendance");
        foreach (var s in Students)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4},{5:F1},{6},{7},{8}",
                s.Nis, s.Name, s.Tugas, s.Uts, s.Uas, s.FinalScore, s.Predicate,
                s.FinalScore >= Kkm ? "PASS" : "REMEDIAL", s.Attendance));
        File.WriteAllText(path, sb.ToString());
        return path;
    }
}
