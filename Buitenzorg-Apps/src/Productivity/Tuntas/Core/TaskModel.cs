using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Tuntas.Core;

public enum TaskStatus { Todo = 0, Doing = 1, Done = 2 }
public enum TaskPriority { Low = 0, Medium = 1, High = 2 }
public enum PomodoroPhase { Focus = 0, ShortBreak = 1, LongBreak = 2 }

public sealed class TaskItem
{
    public string Id = "";
    public string TitleId = "";
    public string TitleEn = "";
    public string Tag = "Kerja";
    public string Due = "28 Des";
    public TaskStatus Status = TaskStatus.Todo;
    public TaskPriority Priority = TaskPriority.Medium;
    public int PomodorosDone;

    public string Title => I18n.IsEn ? (string.IsNullOrEmpty(TitleEn) ? TitleId : TitleEn) : (string.IsNullOrEmpty(TitleId) ? TitleEn : TitleId);
}

public sealed class TaskBoard
{
    public readonly List<TaskItem> Tasks = new();
    public int CompletedPomodoros { get; set; } = 3;
    public int TotalFocusMinutes { get; set; } = 75;
    public PomodoroPhase Phase { get; set; } = PomodoroPhase.Focus;
    public int RemainingSeconds { get; set; } = 25 * 60;
    public bool TimerRunning { get; set; }
    public string ActiveTaskId { get; set; } = "T-104";

    int _nextId = 200;

    public static string DefaultDataDir()
    {
        if (Directory.Exists("/disk")) return "/disk/APPDATA/TUNTAS";
        if (Directory.Exists("/ram")) return "/ram/TUNTAS";
        return Path.Combine(Path.GetTempPath(), "BuitenzorgTuntas");
    }

    public static TaskBoard CreateDefault()
    {
        var b = new TaskBoard();
        // To Do
        b.Tasks.Add(new TaskItem { Id = "T-101", TitleId = "Susun skrip CI cross-compile Servo", TitleEn = "Prepare Servo cross-compile CI script", Tag = "Rilis", Due = "29 Des", Status = TaskStatus.Todo, Priority = TaskPriority.High });
        b.Tasks.Add(new TaskItem { Id = "T-102", TitleId = "Rancang kamus offline KamusNusantara", TitleEn = "Design KamusNusantara offline dictionary", Tag = "Belajar", Due = "30 Des", Status = TaskStatus.Todo, Priority = TaskPriority.Medium });
        b.Tasks.Add(new TaskItem { Id = "T-103", TitleId = "Ulas 25 kartu Jepang di IngatKartu", TitleEn = "Review 25 Japanese cards in IngatKartu", Tag = "Belajar", Due = "Hari Ini", Status = TaskStatus.Todo, Priority = TaskPriority.Low });
        // In Progress
        b.Tasks.Add(new TaskItem { Id = "T-104", TitleId = "Rilis Siklus 2: Naskah, Kalender, Tuntas, Sudoku", TitleEn = "Ship Cycle 2: Naskah, Kalender, Tuntas, Sudoku", Tag = "Rilis", Due = "Hari Ini", Status = TaskStatus.Doing, Priority = TaskPriority.High, PomodorosDone = 2 });
        b.Tasks.Add(new TaskItem { Id = "T-105", TitleId = "Verifikasi 16 screenshot QEMU & kit marketing", TitleEn = "Verify 16 QEMU screenshots & marketing kit", Tag = "QA", Due = "Hari Ini", Status = TaskStatus.Doing, Priority = TaskPriority.Medium, PomodorosDone = 1 });
        // Done
        b.Tasks.Add(new TaskItem { Id = "T-106", TitleId = "Luncurkan LembarKerja v1.0 (30/30 OK)", TitleEn = "Ship LembarKerja v1.0 (30/30 OK)", Tag = "Rilis", Due = "27 Des", Status = TaskStatus.Done, Priority = TaskPriority.High, PomodorosDone = 3 });
        b.Tasks.Add(new TaskItem { Id = "T-107", TitleId = "Luncurkan IngatKartu SM-2 v1.0 (20/20 OK)", TitleEn = "Ship IngatKartu SM-2 v1.0 (20/20 OK)", Tag = "Belajar", Due = "27 Des", Status = TaskStatus.Done, Priority = TaskPriority.Medium, PomodorosDone = 2 });
        b.Tasks.Add(new TaskItem { Id = "T-108", TitleId = "Luncurkan Catur Nusantara v1.0 (20/20 OK)", TitleEn = "Ship Catur Nusantara v1.0 (20/20 OK)", Tag = "Game", Due = "27 Des", Status = TaskStatus.Done, Priority = TaskPriority.Medium, PomodorosDone = 2 });
        return b;
    }

    public int PhaseDurationSeconds => Phase switch
    {
        PomodoroPhase.ShortBreak => 5 * 60,
        PomodoroPhase.LongBreak  => 15 * 60,
        _                        => 25 * 60,
    };

    public double PhaseProgress => 1.0 - Math.Clamp(RemainingSeconds / (double)Math.Max(1, PhaseDurationSeconds), 0.0, 1.0);

    public TaskItem ActiveTask
    {
        get
        {
            foreach (var t in Tasks) if (t.Id == ActiveTaskId) return t;
            foreach (var t in Tasks) if (t.Status == TaskStatus.Doing) return t;
            return Tasks.Count > 0 ? Tasks[0] : null;
        }
    }

    public List<TaskItem> Column(TaskStatus st, int filterPriority = -1)
    {
        var list = new List<TaskItem>();
        foreach (var t in Tasks)
            if (t.Status == st && (filterPriority < 0 || (int)t.Priority == filterPriority))
                list.Add(t);
        return list;
    }

    public int DoneCount
    {
        get { int n = 0; foreach (var t in Tasks) if (t.Status == TaskStatus.Done) n++; return n; }
    }

    public int CompletionPercent => Tasks.Count == 0 ? 0 : (int)Math.Round(DoneCount * 100.0 / Tasks.Count);

    public TaskItem AddTask(string title, TaskPriority prio, string tag = "Kerja")
    {
        var t = new TaskItem
        {
            Id = "T-" + (++_nextId),
            TitleId = title.Trim(),
            TitleEn = title.Trim(),
            Tag = tag,
            Due = I18n.IsEn ? "Today" : "Hari Ini",
            Status = TaskStatus.Todo,
            Priority = prio
        };
        Tasks.Insert(0, t);
        return t;
    }

    public bool MoveTask(string id, int delta)
    {
        foreach (var t in Tasks)
        {
            if (t.Id == id)
            {
                int ns = Math.Clamp((int)t.Status + delta, 0, 2);
                if (ns == (int)t.Status) return false;
                t.Status = (TaskStatus)ns;
                if (t.Status == TaskStatus.Doing) ActiveTaskId = t.Id;
                return true;
            }
        }
        return false;
    }

    public bool DeleteTask(string id)
    {
        for (int i = 0; i < Tasks.Count; i++)
            if (Tasks[i].Id == id) { Tasks.RemoveAt(i); return true; }
        return false;
    }

    public void TickTimer(int seconds = 1)
    {
        if (!TimerRunning) return;
        RemainingSeconds -= seconds;
        if (RemainingSeconds <= 0) NextPhase(completed: true);
    }

    public void NextPhase(bool completed)
    {
        if (Phase == PomodoroPhase.Focus)
        {
            if (completed)
            {
                CompletedPomodoros++;
                TotalFocusMinutes += 25;
                if (ActiveTask != null) ActiveTask.PomodorosDone++;
            }
            Phase = CompletedPomodoros % 4 == 0 && CompletedPomodoros > 0 ? PomodoroPhase.LongBreak : PomodoroPhase.ShortBreak;
        }
        else
        {
            Phase = PomodoroPhase.Focus;
        }
        RemainingSeconds = PhaseDurationSeconds;
        TimerRunning = false;
    }

    public void ResetTimer()
    {
        TimerRunning = false;
        RemainingSeconds = PhaseDurationSeconds;
    }

    public string FormatClock() => $"{RemainingSeconds / 60:00}:{RemainingSeconds % 60:00}";

    public string SaveTnt(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "BOARD.TNT");
        var sb = new StringBuilder();
        sb.AppendLine($"TNT1|{CompletedPomodoros}|{TotalFocusMinutes}");
        foreach (var t in Tasks)
            sb.AppendLine($"{t.Id}|{(int)t.Status}|{(int)t.Priority}|{t.PomodorosDone}|{Esc(t.Tag)}|{Esc(t.Due)}|{Esc(t.TitleId)}|{Esc(t.TitleEn)}");
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    public static TaskBoard LoadTnt(string path)
    {
        if (!File.Exists(path)) return CreateDefault();
        var b = new TaskBoard();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            if (line.StartsWith("TNT1|"))
            {
                var h = line.Split('|');
                if (h.Length >= 3)
                {
                    if (int.TryParse(h[1], out int p)) b.CompletedPomodoros = p;
                    if (int.TryParse(h[2], out int m)) b.TotalFocusMinutes = m;
                }
            }
            else if (!string.IsNullOrWhiteSpace(line))
            {
                var p = line.Split('|', 8);
                if (p.Length == 8 && int.TryParse(p[1], out int st) && int.TryParse(p[2], out int pr) && int.TryParse(p[3], out int pm))
                {
                    b.Tasks.Add(new TaskItem
                    {
                        Id = p[0], Status = (TaskStatus)Math.Clamp(st, 0, 2),
                        Priority = (TaskPriority)Math.Clamp(pr, 0, 2),
                        PomodorosDone = pm, Tag = p[4], Due = p[5], TitleId = p[6], TitleEn = p[7]
                    });
                }
            }
        }
        return b.Tasks.Count == 0 ? CreateDefault() : b;
    }

    public string ExportMarkdown(string dir)
    {
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "TUNTAS.MD");
        var sb = new StringBuilder();
        sb.AppendLine("# Tuntas — Kanban Board");
        sb.AppendLine($"Progress: {DoneCount}/{Tasks.Count} ({CompletionPercent}%) · Pomodoro: {CompletedPomodoros} ({TotalFocusMinutes} min)\n");
        foreach (var st in new[] { TaskStatus.Todo, TaskStatus.Doing, TaskStatus.Done })
        {
            sb.AppendLine($"## {st}");
            foreach (var t in Column(st))
                sb.AppendLine($"- [{(st == TaskStatus.Done ? "x" : " ")}] **{t.Title}** `[{t.Priority}]` ({t.Tag}, {t.Due})");
            sb.AppendLine();
        }
        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        return path;
    }

    static string Esc(string s) => (s ?? "").Replace("|", "/").Replace("\r", "").Replace("\n", " ");
}
