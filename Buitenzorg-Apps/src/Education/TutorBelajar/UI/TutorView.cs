using System;
using System.Collections.Generic;
using Buitenzorg.UI;
using TutorBelajar.Core;

namespace TutorBelajar.UI;

public enum TutorTab { Tutor, Quiz }

public sealed class TutorWorkspace : Control
{
    readonly TutorApp _app;
    readonly TextBox _askBox;

    public TutorTab Tab { get; set; } = TutorTab.Tutor;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    const int TopBarH = 48;
    const int BottomH = 28;
    const int SideW = 286;

    public TutorWorkspace(TutorApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;
        _askBox = new TextBox { Watermark = I18n.T("lbl.ask"), Padding = new Thickness(9, 4), FontSize = 13 };
        AddVisualChild(_askBox);
    }

    public void RefreshWatermark() => _askBox.Watermark = I18n.T("lbl.ask");

    protected override void ArrangeOverride(Rect bounds)
    {
        if (Tab != TutorTab.Tutor)
        {
            _askBox.Arrange(new Rect(-2000, -2000, 10, 10));
            return;
        }
        int mx = bounds.X + 14 + SideW + 14;
        int mw = Math.Max(300, bounds.Right - mx - 14);
        _askBox.Arrange(new Rect(mx + 12, bounds.Bottom - BottomH - 54, mw - 102, 32));
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- 1. TOP BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 12, ty = b.Y + 10, bh = 28;
        string brand = "TutorBelajar";
        int bw = Txt.Width(brand, 13, Txt.Bold) + 22;
        dc.FillRoundRect(new Rect(tx, ty, bw, bh), 8, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, bh), 8, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, bh), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 10;

        tx = DrawBtn(dc, 10, tx, ty, bh, I18n.T("tab.tutor"), Tab == TutorTab.Tutor, "tab:tutor");
        DrawBtn(dc, 11, tx, ty, bh, I18n.T("tab.quiz"),       Tab == TutorTab.Quiz,  "tab:quiz");

        int rx = b.Right - 10;
        rx = DrawRightBtn(dc, 40, rx, ty, bh, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false, "theme");
        rx = DrawRightBtn(dc, 41, rx, ty, bh, I18n.IsEn ? "EN" : "ID", true, "lang");
        rx = DrawRightBtn(dc, 42, rx, ty, bh, I18n.T("btn.export"), false, "export");
        DrawRightBtn(dc, 43, rx, ty, bh, I18n.T("btn.save"), false, "save");

        // ---- 2. BODY ----
        var body = new Rect(b.X, b.Y + TopBarH, b.Width, b.Height - TopBarH - BottomH);
        int sy = body.Y + 12, sh = body.Height - 24;
        var sideR = new Rect(body.X + 14, sy, SideW, sh);
        var mainR = new Rect(sideR.Right + 14, sy, Math.Max(300, body.Right - sideR.Right - 28), sh);

        RenderSidebar(dc, sideR, p);
        if (Tab == TutorTab.Quiz) RenderQuizPane(dc, mainR, p);
        else RenderTutorPane(dc, mainR, p);

        // ---- 3. BOTTOM STATUS BAR ----
        int by = b.Bottom - BottomH;
        dc.FillRect(new Rect(b.X, by, b.Width, BottomH), p.Surface);
        dc.Line(b.X, by, b.Right, by, p.Line);
        Txt.Draw(dc, b.X + 14, by + 7, I18n.T("status.tail"), p.Muted, 11);
        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 11, Txt.Bold);
            Txt.Draw(dc, b.Right - tw - 14, by + 7, _app.ToastText, p.Gold, 11, Txt.Bold);
        }
    }

    void RenderSidebar(DrawingContext dc, Rect r, TutorPalette p)
    {
        var eng = _app.Engine;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int y = r.Y + 12;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.subjects"), p.Muted, 10, Txt.Bold);
        y += 20;

        string[] keys = { "subj.math", "subj.cs", "subj.phys", "subj.lang" };
        for (int i = 0; i < 4; i++)
        {
            var subj = (StudySubject)i;
            bool act = eng.ActiveSubject == subj;
            int col = TutorEngine.SubjectColors[i];
            var sr = new Rect(r.X + 10, y, r.Width - 20, 44);
            dc.FillRoundRect(sr, 9, act ? p.Raised : p.Bg);
            dc.StrokeRoundRect(sr, 9, act ? col : p.LineSoft, act ? 2 : 1);

            Txt.Draw(dc, sr.X + 10, sr.Y + 7, I18n.T(keys[i]), p.Ink, 12, Txt.Bold);
            string pct = $"{eng.Mastery[i]}%";
            Txt.Draw(dc, sr.Right - Txt.Width(pct, 11, Txt.Bold) - 10, sr.Y + 8, pct, col, 11, Txt.Bold);

            // Mastery bar
            var barBg = new Rect(sr.X + 10, sr.Y + 29, sr.Width - 20, 6);
            dc.FillRoundRect(barBg, 3, p.LineSoft);
            dc.FillRoundRect(new Rect(barBg.X, barBg.Y, Math.Max(8, barBg.Width * eng.Mastery[i] / 100), 6), 3, col);

            _hits.Add((100 + i, sr, $"subj:{i}"));
            y += 50;
        }

        y += 6;
        dc.Line(r.X + 10, y, r.Right - 10, y, p.LineSoft);
        y += 10;
        Txt.Draw(dc, r.X + 12, y, I18n.T("sec.prompts"), p.Muted, 10, Txt.Bold);
        y += 20;

        var topics = eng.TopicsFor(eng.ActiveSubject);
        for (int i = 0; i < topics.Count; i++)
        {
            var t = topics[i];
            if (y + 52 > r.Bottom - 8) break;
            var pr = new Rect(r.X + 10, y, r.Width - 20, 48);
            dc.FillRoundRect(pr, 8, p.Raised);
            dc.StrokeRoundRect(pr, 8, p.LineSoft, 1);
            string label = I18n.IsEn ? t.PromptEn : t.PromptId;
            var lines = Txt.Wrap(label, pr.Width - 20, 11);
            if (lines.Count > 0) Txt.Draw(dc, pr.X + 10, pr.Y + 8, lines[0], p.Ink, 11, Txt.Bold);
            if (lines.Count > 1) Txt.Draw(dc, pr.X + 10, pr.Y + 24, Txt.Fit(lines[1], pr.Width - 20, 11), p.Sub, 11);
            _hits.Add((120 + i, pr, $"topic:{eng.Topics.IndexOf(t)}"));
            y += 54;
        }
    }

    void RenderTutorPane(DrawingContext dc, Rect r, TutorPalette p)
    {
        var eng = _app.Engine;
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        Txt.Draw(dc, r.X + 14, r.Y + 12, I18n.T("sec.chat"), p.Muted, 10, Txt.Bold);

        // Render last 4 chat entries cleanly above input bar
        int y = r.Y + 34;
        int limitY = r.Bottom - 56;
        int start = Math.Max(0, eng.Dialog.Count - 4);
        for (int i = start; i < eng.Dialog.Count; i++)
        {
            var msg = eng.Dialog[i];
            var lines = Txt.Wrap(msg.Text, r.Width - 52, 12);
            int lh = Txt.LineH(12) + 2;
            int boxH = 26 + lines.Count * lh + (string.IsNullOrEmpty(msg.Formula) ? 0 : 30);
            if (y + boxH > limitY) break;

            var br = new Rect(r.X + 14, y, r.Width - 28, boxH);
            dc.FillRoundRect(br, 10, msg.FromTutor ? p.Raised : p.AccentSoft);
            dc.StrokeRoundRect(br, 10, msg.FromTutor ? p.Line : p.Accent, 1);

            Txt.Draw(dc, br.X + 12, br.Y + 7, msg.FromTutor ? I18n.T("lbl.tutor") : I18n.T("lbl.you"),
                msg.FromTutor ? p.Gold : p.Accent, 10, Txt.Bold);

            int ly = br.Y + 22;
            foreach (string ln in lines) { Txt.Draw(dc, br.X + 12, ly, ln, p.Ink, 12); ly += lh; }

            if (!string.IsNullOrEmpty(msg.Formula))
            {
                var fr = new Rect(br.X + 12, ly + 3, br.Width - 24, 22);
                dc.FillRoundRect(fr, 5, p.Bg);
                Txt.Draw(dc, fr.X + 8, fr.Y + 4, Txt.Fit(msg.Formula, fr.Width - 16, 11, Txt.Mono), p.Cyan, 11, Txt.Mono);
            }
            y += boxH + 8;
        }

        // Ask button next to TextBox
        var askR = new Rect(r.Right - 84, r.Bottom - 42, 72, 32);
        dc.FillRoundRect(askR, 7, p.Accent);
        Txt.DrawCenter(dc, askR, I18n.T("btn.ask"), p.OnAccent, 12, Txt.Bold);
        _hits.Add((150, askR, "ask"));
    }

    void RenderQuizPane(DrawingContext dc, Rect r, TutorPalette p)
    {
        var eng = _app.Engine;
        var q = eng.Questions[eng.QuizIndex];
        dc.FillRoundRect(r, 12, p.Surface);
        dc.StrokeRoundRect(r, 12, p.Line, 1);

        int x = r.X + 20, y = r.Y + 16, w = r.Width - 40;
        Txt.Draw(dc, x, y, $"{I18n.T("sec.quiz")}  ·  #{eng.QuizIndex + 1}/{eng.Questions.Count}", p.Gold, 11, Txt.Bold);
        string scoreTxt = $"{I18n.T("lbl.score")}: {eng.QuizCorrect}/{eng.QuizAttempted}";
        Txt.Draw(dc, r.Right - Txt.Width(scoreTxt, 12, Txt.Bold) - 20, y, scoreTxt, p.Accent, 12, Txt.Bold);
        y += 28;

        // Question card
        var qCard = new Rect(x, y, w, 74);
        dc.FillRoundRect(qCard, 11, p.Raised);
        dc.StrokeRoundRect(qCard, 11, TutorEngine.SubjectColors[(int)q.Subject], 2);
        string qTxt = I18n.IsEn ? q.QuestionEn : q.QuestionId;
        var qLines = Txt.Wrap(qTxt, w - 28, 15);
        for (int i = 0; i < qLines.Count && i < 2; i++)
            Txt.Draw(dc, qCard.X + 14, qCard.Y + 14 + i * 24, qLines[i], p.Ink, 15, Txt.Bold);
        y += 90;

        // 4 Option buttons A..D
        var opts = I18n.IsEn ? q.OptionsEn : q.OptionsId;
        string[] tags = { "A", "B", "C", "D" };
        for (int i = 0; i < 4; i++)
        {
            var or = new Rect(x, y, w, 46);
            bool answered = eng.SelectedChoice >= 0;
            bool isCorrect = i == q.CorrectIndex;
            bool isPicked = i == eng.SelectedChoice;

            int bg = p.Bg, rim = p.Line, badgeBg = p.Raised, badgeFg = p.Ink;
            if (answered)
            {
                if (isCorrect) { bg = p.AccentSoft; rim = p.Accent; badgeBg = p.Accent; badgeFg = p.OnAccent; }
                else if (isPicked) { bg = 0x3D1C22; rim = p.Danger; badgeBg = p.Danger; badgeFg = 0xFFFFFF; }
            }
            dc.FillRoundRect(or, 9, bg);
            dc.StrokeRoundRect(or, 9, rim, isCorrect && answered ? 2 : 1);
            var tagR = new Rect(or.X + 10, or.Y + 9, 28, 28);
            dc.FillRoundRect(tagR, 7, badgeBg);
            Txt.DrawCenter(dc, tagR, tags[i], badgeFg, 12, Txt.Bold);
            Txt.Draw(dc, tagR.Right + 12, or.Y + 14, opts[i], p.Ink, 13, Txt.Bold);
            if (!answered) _hits.Add((200 + i, or, $"ans:{i}"));
            y += 54;
        }

        // Explanation card & Next button if answered
        if (eng.SelectedChoice >= 0)
        {
            bool ok = eng.SelectedChoice == q.CorrectIndex;
            var expR = new Rect(x, y + 6, w, 82);
            dc.FillRoundRect(expR, 10, p.Raised);
            dc.StrokeRoundRect(expR, 10, ok ? p.Accent : p.Gold, 1);
            Txt.Draw(dc, expR.X + 14, expR.Y + 10, ok ? I18n.T("lbl.correct") : I18n.T("lbl.wrong"), ok ? p.Accent : p.Gold, 11, Txt.Bold);
            string exp = I18n.IsEn ? q.ExplainEn : q.ExplainId;
            var eLines = Txt.Wrap(exp, expR.Width - 28, 12);
            for (int i = 0; i < eLines.Count && i < 2; i++)
                Txt.Draw(dc, expR.X + 14, expR.Y + 30 + i * 20, eLines[i], p.Sub, 12);

            var nxtR = new Rect(r.Right - 160, r.Bottom - 44, 140, 32);
            dc.FillRoundRect(nxtR, 8, p.Accent);
            Txt.DrawCenter(dc, nxtR, I18n.T("btn.next"), p.OnAccent, 12, Txt.Bold);
            _hits.Add((210, nxtR, "quiz:next"));
        }
    }

    int DrawBtn(DrawingContext dc, int id, int x, int y, int h, string label, bool active, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, active ? p.Accent : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 11, Txt.Bold);
        return x + w + 5;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool accent, string arg)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 16;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, arg));
        bool hov = _hoverId == id;
        dc.FillRoundRect(r, 7, accent ? p.AccentSoft : (hov ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 7, accent ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, accent ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 5;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { nh = _hits[i].Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        for (int i = _hits.Count - 1; i >= 0; i--)
            if (_hits[i].R.Contains(e.X, e.Y)) { HandleCmd(_hits[i].Arg); e.Handled = true; return; }
    }

    void HandleCmd(string arg)
    {
        var eng = _app.Engine;
        if (arg == "tab:tutor") { Tab = TutorTab.Tutor; _app.W.UpdateLayout(); }
        else if (arg == "tab:quiz") { Tab = TutorTab.Quiz; _app.W.UpdateLayout(); }
        else if (arg == "theme") _app.SetTheme(!_app.Dark);
        else if (arg == "lang") _app.ToggleLang();
        else if (arg == "save") _app.SaveProgress();
        else if (arg == "export") _app.ExportNotes();
        else if (arg == "ask" && !string.IsNullOrWhiteSpace(_askBox.Text))
        {
            eng.AskQuestion(_askBox.Text, I18n.IsEn);
            _askBox.Text = "";
        }
        else if (arg == "quiz:next") eng.NextQuiz();
        else if (arg.StartsWith("subj:") && int.TryParse(arg.Substring(5), out int si)) eng.ActiveSubject = (StudySubject)si;
        else if (arg.StartsWith("topic:") && int.TryParse(arg.Substring(6), out int ti) && ti >= 0 && ti < eng.Topics.Count)
        {
            Tab = TutorTab.Tutor;
            var t = eng.Topics[ti];
            eng.AskQuestion(I18n.IsEn ? t.PromptEn : t.PromptId, I18n.IsEn);
            _app.W.UpdateLayout();
        }
        else if (arg.StartsWith("ans:") && int.TryParse(arg.Substring(4), out int ci)) eng.AnswerQuiz(ci);
        InvalidateVisual();
    }
}
