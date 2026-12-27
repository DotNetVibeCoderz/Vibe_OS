using System;
using System.Collections.Generic;
using System.Linq;
using Buitenzorg.UI;
using IngatKartu.Core;

namespace IngatKartu.UI;

public enum StudyTab { Decks, Study, Manage, Stats }

/// <summary>
/// Full 4-tab IngatKartu workspace: Decks Dashboard, Study Session (Flip & Type Quiz),
/// Card/Deck Manager, and Analytics Stats with Heatmap.
/// </summary>
public sealed class IngatKartuWorkspace : Control
{
    readonly IngatKartuApp _app;

    public StudyTab ActiveTab { get; set; } = StudyTab.Decks;
    public int SelectedDeckIndex { get; set; }
    public bool QuizMode { get; set; }
    public bool Revealed { get; set; }
    public bool ShowHint { get; set; }
    public bool? LastQuizCorrect { get; set; }
    public int SelectedCardIndex { get; set; }

    readonly List<Flashcard> _queue = new();
    int _sessionTotal;
    int _sessionDone;
    int _hoverId = -1;
    readonly List<(int Id, Rect R, string Arg)> _hits = new();

    readonly TextBox _quizBox;
    readonly TextBox _frontBox;
    readonly TextBox _backBox;
    readonly TextBox _noteBox;

    const int TopBarH = 50;

    public IngatKartuWorkspace(IngatKartuApp app)
    {
        _app = app;
        ClipToBounds = true;
        Focusable = true;

        _quizBox  = new TextBox { Watermark = I18n.T("study.type_ph") };
        _frontBox = new TextBox { Watermark = I18n.T("manage.front_ph") };
        _backBox  = new TextBox { Watermark = I18n.T("manage.back_ph") };
        _noteBox  = new TextBox { Watermark = I18n.T("manage.note_ph") };

        AddVisualChild(_quizBox);
        AddVisualChild(_frontBox);
        AddVisualChild(_backBox);
        AddVisualChild(_noteBox);

        UpdateChildVisibility();
    }

    public Deck ActiveDeck => _app.Store.Decks[Math.Clamp(SelectedDeckIndex, 0, _app.Store.Decks.Count - 1)];
    public Flashcard CurrentCard => _queue.Count > 0 ? _queue[0] : null;

    public void StartDeck(int idx, bool practiceAll = false)
    {
        SelectedDeckIndex = Math.Clamp(idx, 0, _app.Store.Decks.Count - 1);
        var d = ActiveDeck;
        _queue.Clear();
        var cards = practiceAll ? d.Cards.ToList() : d.Cards.Where(c => c.IsDue(_app.Today)).ToList();
        if (cards.Count == 0 && practiceAll) cards = d.Cards.ToList();
        _queue.AddRange(cards);
        _sessionTotal = _queue.Count;
        _sessionDone = 0;
        Revealed = false;
        ShowHint = false;
        LastQuizCorrect = null;
        _quizBox.Text = "";
        SwitchTab(StudyTab.Study);
    }

    public void SwitchTab(StudyTab tab)
    {
        ActiveTab = tab;
        if (tab == StudyTab.Study && _queue.Count == 0 && ActiveDeck.DueCount(_app.Today) > 0)
        {
            _queue.AddRange(ActiveDeck.Cards.Where(c => c.IsDue(_app.Today)));
            _sessionTotal = _queue.Count;
            _sessionDone = 0;
        }
        UpdateChildVisibility();
        InvalidateMeasure();
        _app.W.UpdateLayout();
        InvalidateVisual();
    }

    public void RefreshPlaceholders()
    {
        _quizBox.Watermark  = I18n.T("study.type_ph");
        _frontBox.Watermark = I18n.T("manage.front_ph");
        _backBox.Watermark  = I18n.T("manage.back_ph");
        _noteBox.Watermark  = I18n.T("manage.note_ph");
    }

    void UpdateChildVisibility()
    {
        bool showQuiz = ActiveTab == StudyTab.Study && QuizMode && !Revealed && CurrentCard != null;
        _quizBox.IsVisible = showQuiz;
        bool showMgr = ActiveTab == StudyTab.Manage;
        _frontBox.IsVisible = showMgr;
        _backBox.IsVisible = showMgr;
        _noteBox.IsVisible = showMgr;
    }

    protected override void ArrangeOverride(Rect bounds)
    {
        UpdateChildVisibility();
        int pad = 26;
        int w = Math.Min(bounds.Width - pad * 2, 920);
        int x = bounds.X + (bounds.Width - w) / 2;

        if (_quizBox.IsVisible)
            _quizBox.Arrange(new Rect(x + 48, bounds.Y + TopBarH + 292, Math.Max(200, w - 230), 36));
        else
            _quizBox.Arrange(new Rect(-999, -999, 10, 10));

        if (_frontBox.IsVisible)
        {
            int rightX = x + Math.Min(360, w / 2 - 20) + 18;
            int rightW = Math.Max(200, x + w - rightX - 18);
            int topY = bounds.Y + TopBarH + 114;
            _frontBox.Arrange(new Rect(rightX, topY, rightW, 34));
            _backBox.Arrange(new Rect(rightX, topY + 62, rightW, 34));
            _noteBox.Arrange(new Rect(rightX, topY + 124, rightW, 34));
        }
        else
        {
            _frontBox.Arrange(new Rect(-999, -999, 10, 10));
            _backBox.Arrange(new Rect(-999, -999, 10, 10));
            _noteBox.Arrange(new Rect(-999, -999, 10, 10));
        }
    }

    public override void Render(DrawingContext dc)
    {
        var p = _app.P;
        var b = Bounds;
        _hits.Clear();
        dc.FillRect(b, p.Bg);

        // ---- TOP NAVIGATION BAR ----
        dc.FillRect(new Rect(b.X, b.Y, b.Width, TopBarH), p.Surface);
        dc.Line(b.X, b.Y + TopBarH - 1, b.Right, b.Y + TopBarH - 1, p.Line);

        int tx = b.X + 18, ty = b.Y + 10, th = 30;
        // Brand pill
        string brand = "IngatKartu";
        int bw = Txt.Width(brand, 14, Txt.Bold) + 24;
        dc.FillRoundRect(new Rect(tx, ty, bw, th), 9, p.AccentSoft);
        dc.StrokeRoundRect(new Rect(tx, ty, bw, th), 9, p.Accent, 1);
        Txt.DrawCenter(dc, new Rect(tx, ty, bw, th), brand, p.Accent, 13, Txt.Bold);
        tx += bw + 14;

        // 4 Nav Tabs
        tx = DrawTab(dc, 10, tx, ty, th, I18n.T("tab.decks"),  ActiveTab == StudyTab.Decks);
        tx = DrawTab(dc, 11, tx, ty, th, I18n.T("tab.study"),  ActiveTab == StudyTab.Study);
        tx = DrawTab(dc, 12, tx, ty, th, I18n.T("tab.manage"), ActiveTab == StudyTab.Manage);
        tx = DrawTab(dc, 13, tx, ty, th, I18n.T("tab.stats"),  ActiveTab == StudyTab.Stats);

        // Right controls: Lang ID/EN + Theme Dark/Light
        int rx = b.Right - 14;
        rx = DrawRightBtn(dc, 20, rx, ty, th, p.Dark ? I18n.T("theme.light") : I18n.T("theme.dark"), false);
        rx = DrawRightBtn(dc, 21, rx, ty, th, I18n.IsEn ? "EN" : "ID", true);

        int pad = 26;
        int w = Math.Min(b.Width - pad * 2, 920);
        int x = b.X + (b.Width - w) / 2;
        int y = b.Y + TopBarH + 18;
        int availH = b.Bottom - y - 16;

        switch (ActiveTab)
        {
            case StudyTab.Decks:  RenderDecks(dc, x, y, w, availH, p); break;
            case StudyTab.Study:  RenderStudy(dc, x, y, w, availH, p); break;
            case StudyTab.Manage: RenderManage(dc, x, y, w, availH, p); break;
            case StudyTab.Stats:  RenderStats(dc, x, y, w, availH, p); break;
        }

        if (!string.IsNullOrEmpty(_app.ToastText))
        {
            int tw = Txt.Width(_app.ToastText, 12, Txt.Bold) + 28;
            var tr = new Rect(b.X + (b.Width - tw) / 2, b.Bottom - 40, tw, 28);
            dc.FillRoundRect(tr, 14, p.Raised);
            dc.StrokeRoundRect(tr, 14, p.Gold, 1);
            Txt.DrawCenter(dc, tr, _app.ToastText, p.Gold, 12, Txt.Bold);
        }
    }

    void RenderDecks(DrawingContext dc, int x, int y, int w, int h, StudyPalette p)
    {
        var st = _app.Store;
        int totalDue = st.TotalDue(_app.Today);
        int streak = st.StreakDays(_app.Today);
        int revToday = st.ReviewsOn(_app.Today);

        // Hero Banner (Double-Bezel)
        int heroH = 128;
        var heroOuter = new Rect(x, y, w, heroH);
        dc.FillRoundRect(heroOuter, 18, p.Line);
        var hero = heroOuter.Inflate(-1);
        dc.FillGradient(hero, 17, p.HeroTop, p.HeroBot);
        dc.StrokeRoundRect(heroOuter, 18, p.Accent, 1);

        int hx = hero.X + 24, hy = hero.Y + 18;
        string eb = I18n.T("hero.eyebrow");
        int ebw = Txt.Width(eb, 10, Txt.Bold) + 18;
        dc.BlendRoundRect(new Rect(hx, hy, ebw, 20), 10, p.Gold, 48);
        Txt.Draw(dc, hx + 9, hy + 4, eb, p.Gold, 10, Txt.Bold);

        Txt.Draw(dc, hx, hy + 28, totalDue > 0 ? I18n.T("hero.title") : I18n.T("hero.done"), 0xFFFFFF, 21, Txt.Bold);
        Txt.Draw(dc, hx, hy + 62,
            $"{I18n.T("hero.due")}: {totalDue}   ·   {I18n.T("hero.reviewed")}: {revToday}   ·   {I18n.T("hero.retention")}: {st.RetentionPct:0}%",
            0xC8DDE6, 13);

        // Streak badge right
        var streakR = new Rect(hero.Right - 146, hero.Y + 26, 124, 74);
        dc.BlendRoundRect(streakR, 14, 0xFFFFFF, 20);
        dc.StrokeRoundRect(streakR, 14, p.Gold, 1);
        Txt.DrawCenter(dc, new Rect(streakR.X, streakR.Y + 10, streakR.Width, 34), $"{streak}", p.Gold, 28, Txt.Bold);
        Txt.DrawCenter(dc, new Rect(streakR.X, streakR.Y + 46, streakR.Width, 20), $"{I18n.T("hero.streak")} ({I18n.T("hero.days")})", 0xEAF3F8, 11, Txt.Bold);

        y += heroH + 18;

        // 2-Column Deck Cards Grid
        int cols = w >= 660 ? 2 : 1;
        int gap = 14;
        int cw = (w - gap * (cols - 1)) / cols;
        int ch = 142;

        for (int i = 0; i < st.Decks.Count; i++)
        {
            var d = st.Decks[i];
            int cx = x + (i % cols) * (cw + gap);
            int cy = y + (i / cols) * (ch + gap);
            if (cy + ch > y + h + 20) break;

            var outer = new Rect(cx, cy, cw, ch);
            bool hov = _hoverId == 100 + i;
            dc.FillRoundRect(outer, 16, hov ? d.AccentColor : p.Line);
            var card = outer.Inflate(-1);
            dc.FillRoundRect(card, 15, p.Card);

            // Top accent bar
            dc.FillRoundRect(new Rect(card.X + 16, card.Y + 14, 34, 5), 3, d.AccentColor);

            int due = d.DueCount(_app.Today);
            string duePill = $"{due} {I18n.T("deck.due")}";
            int dpw = Txt.Width(duePill, 11, Txt.Bold) + 18;
            var dpR = new Rect(card.Right - dpw - 14, card.Y + 12, dpw, 22);
            dc.FillRoundRect(dpR, 11, due > 0 ? p.AccentSoft : p.Bg);
            Txt.DrawCenter(dc, dpR, duePill, due > 0 ? p.Accent : p.Muted, 11, Txt.Bold);

            Txt.Draw(dc, card.X + 16, card.Y + 28, Txt.Fit(d.Name, card.Width - 130, 16, Txt.Bold), p.Ink, 16, Txt.Bold);
            Txt.Draw(dc, card.X + 16, card.Y + 52, Txt.Fit(d.Desc, card.Width - 32, 12), p.Muted, 12);

            // Progress bar
            int pct = d.Cards.Count == 0 ? 0 : d.MasteredCount * 100 / d.Cards.Count;
            var pbBg = new Rect(card.X + 16, card.Y + 80, card.Width - 32, 7);
            dc.FillRoundRect(pbBg, 4, p.Bg);
            if (pct > 0) dc.FillRoundRect(new Rect(pbBg.X, pbBg.Y, Math.Max(8, pbBg.Width * pct / 100), pbBg.Height), 4, d.AccentColor);

            Txt.Draw(dc, card.X + 16, card.Y + 98, $"{d.Cards.Count} {I18n.T("deck.cards")}  ·  {d.MasteredCount} {I18n.T("deck.mastered")} ({pct}%)", p.Muted, 11);

            // Study Now CTA pill
            string cta = I18n.T("deck.study");
            int ctaw = Txt.Width(cta, 12, Txt.Bold) + 26;
            var ctaR = new Rect(card.Right - ctaw - 14, card.Bottom - 38, ctaw, 28);
            _hits.Add((100 + i, outer, i.ToString()));
            dc.FillRoundRect(ctaR, 14, p.Accent);
            Txt.DrawCenter(dc, ctaR, cta, p.OnAccent, 12, Txt.Bold);
        }
    }

    void RenderStudy(DrawingContext dc, int x, int y, int w, int h, StudyPalette p)
    {
        var deck = ActiveDeck;
        var card = CurrentCard;

        // Top session strip: deck title, progress counter, Flip / Quiz toggle
        Txt.Draw(dc, x, y + 6, deck.Name, p.Ink, 17, Txt.Bold);
        string prog = _sessionTotal > 0 ? $"{Math.Min(_sessionDone + 1, _sessionTotal)} / {_sessionTotal}" : "0 / 0";
        Txt.Draw(dc, x + Txt.Width(deck.Name, 17, Txt.Bold) + 14, y + 10, prog, p.Gold, 13, Txt.Bold);

        // Mode toggles right
        int rx = x + w;
        rx = DrawRightBtn(dc, 202, rx, y, 30, I18n.T("study.quiz_mode"), QuizMode);
        rx = DrawRightBtn(dc, 201, rx, y, 30, I18n.T("study.flip_mode"), !QuizMode);

        // Session progress bar
        int barY = y + 38;
        dc.FillRoundRect(new Rect(x, barY, w, 6), 3, p.Surface);
        if (_sessionTotal > 0 && _sessionDone > 0)
            dc.FillRoundRect(new Rect(x, barY, w * _sessionDone / _sessionTotal, 6), 3, p.Accent);

        int cardY = barY + 18;
        int cardH = Math.Min(h - 140, 340);
        var cardOuter = new Rect(x + 24, cardY, w - 48, cardH);
        dc.FillRoundRect(cardOuter, 20, p.Line);
        var inner = cardOuter.Inflate(-1);
        dc.FillRoundRect(inner, 19, p.Card);

        if (card == null)
        {
            Txt.DrawCenter(dc, new Rect(inner.X + 20, inner.Y + 80, inner.Width - 40, 40), I18n.T("study.empty"), p.Ink, 15, Txt.Bold);
            string pr = I18n.T("study.practice");
            int prw = Txt.Width(pr, 13, Txt.Bold) + 32;
            var prR = new Rect(inner.X + (inner.Width - prw) / 2, inner.Y + 150, prw, 38);
            _hits.Add((210, prR, "practice"));
            dc.FillRoundRect(prR, 19, p.Accent);
            Txt.DrawCenter(dc, prR, pr, p.OnAccent, 13, Txt.Bold);
            return;
        }

        // Tag & EF pill
        string tagStr = $"{card.Tag.ToUpperInvariant()}  ·  EF {card.EaseFactor:0.00}";
        int tgw = Txt.Width(tagStr, 11, Txt.Bold) + 18;
        dc.FillRoundRect(new Rect(inner.X + 22, inner.Y + 18, tgw, 24), 12, p.AccentSoft);
        Txt.DrawCenter(dc, new Rect(inner.X + 22, inner.Y + 18, tgw, 24), tagStr, p.Accent, 11, Txt.Bold);

        // Hint button
        if (!string.IsNullOrEmpty(card.Note) && !Revealed)
        {
            int hw = Txt.Width(I18n.T("study.hint"), 11, Txt.Bold) + 18;
            var hR = new Rect(inner.Right - hw - 22, inner.Y + 18, hw, 24);
            _hits.Add((211, hR, "hint"));
            dc.FillRoundRect(hR, 12, ShowHint ? p.Gold : p.Bg);
            Txt.DrawCenter(dc, hR, I18n.T("study.hint"), ShowHint ? p.OnAccent : p.Muted, 11, Txt.Bold);
        }

        // Front Prompt
        Txt.DrawCenter(dc, new Rect(inner.X, inner.Y + 54, inner.Width, 18), I18n.T("study.front"), p.Muted, 11, Txt.Bold);
        var fLines = Txt.Wrap(card.Front, inner.Width - 64, 24, Txt.Bold, 2);
        int fy = inner.Y + (Revealed ? 80 : 108);
        foreach (var fl in fLines)
        {
            Txt.DrawCenter(dc, new Rect(inner.X + 24, fy, inner.Width - 48, 30), fl, p.Ink, 24, Txt.Bold);
            fy += 32;
        }

        if (ShowHint && !Revealed && !string.IsNullOrEmpty(card.Note))
            Txt.DrawCenter(dc, new Rect(inner.X + 32, fy + 10, inner.Width - 64, 24), Txt.Fit(card.Note, inner.Width - 64, 13), p.Gold, 13);

        if (Revealed)
        {
            int divY = fy + 14;
            dc.Line(inner.X + 48, divY, inner.Right - 48, divY, p.Line);

            if (LastQuizCorrect.HasValue)
            {
                string msg = LastQuizCorrect.Value ? I18n.T("study.match_ok") : I18n.T("study.match_no");
                Txt.DrawCenter(dc, new Rect(inner.X + 24, divY + 10, inner.Width - 48, 22), msg, LastQuizCorrect.Value ? p.Good : p.Warn, 12, Txt.Bold);
                divY += 24;
            }

            Txt.DrawCenter(dc, new Rect(inner.X, divY + 10, inner.Width, 18), I18n.T("study.back"), p.Accent, 11, Txt.Bold);
            var bLines = Txt.Wrap(card.Back, inner.Width - 64, 19, Txt.Bold, 2);
            int by2 = divY + 34;
            foreach (var bl in bLines)
            {
                Txt.DrawCenter(dc, new Rect(inner.X + 24, by2, inner.Width - 48, 26), bl, p.Accent, 19, Txt.Bold);
                by2 += 26;
            }
            if (!string.IsNullOrEmpty(card.Note))
                Txt.DrawCenter(dc, new Rect(inner.X + 32, by2 + 8, inner.Width - 64, 24), Txt.Fit(card.Note, inner.Width - 64, 13), p.Muted, 13);

            // 4 SM-2 Rating Buttons below card
            int actY = cardOuter.Bottom + 18;
            int btnGap = 12;
            int btnW = (cardOuter.Width - btnGap * 3) / 4;
            int btnH = 54;
            (ReviewGrade G, string Key, int Col)[] ratings =
            {
                (ReviewGrade.Again, "rate.again", p.Danger),
                (ReviewGrade.Hard,  "rate.hard",  p.Warn),
                (ReviewGrade.Good,  "rate.good",  p.Good),
                (ReviewGrade.Easy,  "rate.easy",  p.Blue),
            };
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(cardOuter.X + i * (btnW + btnGap), actY, btnW, btnH);
                _hits.Add((220 + (int)ratings[i].G, r, ((int)ratings[i].G).ToString()));
                var prev = SrsStore.PreviewSm2(card, ratings[i].G);
                bool hov = _hoverId == 220 + (int)ratings[i].G;
                dc.FillRoundRect(r, 12, hov ? ratings[i].Col : p.Surface);
                dc.StrokeRoundRect(r, 12, ratings[i].Col, 1);
                Txt.DrawCenter(dc, new Rect(r.X, r.Y + 8, r.Width, 20), I18n.T(ratings[i].Key), hov ? p.OnAccent : ratings[i].Col, 13, Txt.Bold);
                Txt.DrawCenter(dc, new Rect(r.X, r.Y + 30, r.Width, 16), SrsStore.FormatInterval(prev.NextDays), hov ? p.OnAccent : p.Muted, 11);
            }
        }
        else
        {
            if (QuizMode)
            {
                // Check Answer button next to _quizBox
                var chkR = new Rect(x + w - 170, Bounds.Y + TopBarH + 292, 122, 36);
                _hits.Add((213, chkR, "check"));
                dc.FillRoundRect(chkR, 10, p.Accent);
                Txt.DrawCenter(dc, chkR, I18n.T("study.check"), p.OnAccent, 13, Txt.Bold);
            }
            else
            {
                string shLbl = I18n.T("study.show_answer");
                int sw = Txt.Width(shLbl, 14, Txt.Bold) + 44;
                var shR = new Rect(cardOuter.X + (cardOuter.Width - sw) / 2, cardOuter.Bottom + 20, sw, 46);
                _hits.Add((212, shR, "reveal"));
                dc.FillRoundRect(shR, 23, p.Accent);
                Txt.DrawCenter(dc, shR, shLbl, p.OnAccent, 14, Txt.Bold);
            }
        }
    }

    void RenderManage(DrawingContext dc, int x, int y, int w, int h, StudyPalette p)
    {
        var st = _app.Store;
        var deck = ActiveDeck;

        Txt.Draw(dc, x, y + 4, I18n.T("manage.title"), p.Ink, 18, Txt.Bold);
        // Deck selector pills
        int dx = x, dy = y + 34;
        for (int i = 0; i < st.Decks.Count; i++)
        {
            string dn = st.Decks[i].Name;
            int dw = Txt.Width(dn, 11, Txt.Bold) + 18;
            var r = new Rect(dx, dy, dw, 26);
            _hits.Add((300 + i, r, i.ToString()));
            bool act = i == SelectedDeckIndex;
            dc.FillRoundRect(r, 13, act ? p.Accent : p.Surface);
            dc.StrokeRoundRect(r, 13, act ? p.Accent : p.Line, 1);
            Txt.DrawCenter(dc, r, dn, act ? p.OnAccent : p.Muted, 11, Txt.Bold);
            dx += dw + 6;
        }

        int listY = dy + 38;
        int leftW = Math.Min(360, w / 2 - 20);
        int panelH = Math.Max(220, h - 80);

        // Left: card list
        var listOuter = new Rect(x, listY, leftW, panelH);
        dc.FillRoundRect(listOuter, 14, p.Line);
        var listIn = listOuter.Inflate(-1);
        dc.FillRoundRect(listIn, 13, p.Surface);

        int ry = listIn.Y + 10;
        int rowH = 38;
        int maxRows = (listIn.Height - 20) / rowH;
        for (int i = 0; i < deck.Cards.Count && i < maxRows; i++)
        {
            var c = deck.Cards[i];
            var rr = new Rect(listIn.X + 8, ry, listIn.Width - 16, rowH - 4);
            _hits.Add((350 + i, rr, i.ToString()));
            bool sel = i == SelectedCardIndex;
            dc.FillRoundRect(rr, 8, sel ? p.AccentSoft : p.Bg);
            Txt.Draw(dc, rr.X + 10, rr.Y + 4, Txt.Fit(c.Front, rr.Width - 60, 12, Txt.Bold), sel ? p.Accent : p.Ink, 12, Txt.Bold);
            Txt.Draw(dc, rr.X + 10, rr.Y + 19, Txt.Fit(c.Back, rr.Width - 60, 11), p.Muted, 11);
            string iv = SrsStore.FormatInterval(c.IntervalDays);
            Txt.Draw(dc, rr.Right - Txt.Width(iv, 10) - 8, rr.Y + 10, iv, p.Gold, 10, Txt.Bold);
            ry += rowH;
        }

        // Right: card editor
        int rx = x + leftW + 14;
        int rw = w - leftW - 14;
        var edOuter = new Rect(rx, listY, rw, panelH);
        dc.FillRoundRect(edOuter, 14, p.Line);
        var edIn = edOuter.Inflate(-1);
        dc.FillRoundRect(edIn, 13, p.Surface);

        Txt.Draw(dc, edIn.X + 16, edIn.Y + 10, I18n.T("study.front"), p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, edIn.X + 16, edIn.Y + 72, I18n.T("study.back"), p.Muted, 11, Txt.Bold);
        Txt.Draw(dc, edIn.X + 16, edIn.Y + 134, I18n.T("study.hint"), p.Muted, 11, Txt.Bold);

        int btnY = edIn.Y + 210;
        int bx = edIn.X + 16;
        bx = DrawActionBtn(dc, 320, bx, btnY, I18n.T("manage.add"), p.Accent, p.OnAccent);
        bx = DrawActionBtn(dc, 321, bx, btnY, I18n.T("manage.del"), p.Bg, p.Danger, p.Danger);
        DrawActionBtn(dc, 322, bx, btnY, I18n.T("manage.csv"), p.Bg, p.Ink, p.Line);
    }

    void RenderStats(DrawingContext dc, int x, int y, int w, int h, StudyPalette p)
    {
        var st = _app.Store;
        Txt.Draw(dc, x, y, I18n.T("stats.title"), p.Ink, 18, Txt.Bold);
        y += 32;

        // 4 KPI Cards
        int gap = 12;
        int kw = (w - gap * 3) / 4;
        int kh = 76;
        (string Val, string Lbl, int Col)[] kpis =
        {
            (st.TotalCards.ToString(), I18n.T("stats.total"), p.Ink),
            (st.ReviewsOn(_app.Today).ToString(), I18n.T("hero.reviewed"), p.Accent),
            ($"{st.RetentionPct:0}%", I18n.T("hero.retention"), p.Blue),
            ($"{st.StreakDays(_app.Today)} {I18n.T("hero.days")}", I18n.T("hero.streak"), p.Gold),
        };
        for (int i = 0; i < 4; i++)
        {
            var r = new Rect(x + i * (kw + gap), y, kw, kh);
            dc.FillRoundRect(r, 14, p.Line);
            var inn = r.Inflate(-1);
            dc.FillRoundRect(inn, 13, p.Surface);
            Txt.Draw(dc, inn.X + 16, inn.Y + 12, kpis[i].Val, kpis[i].Col, 22, Txt.Bold);
            Txt.Draw(dc, inn.X + 16, inn.Y + 46, kpis[i].Lbl, p.Muted, 11);
        }
        y += kh + 16;

        // Bottom 2 Chart Panels: Heatmap left, Mastery Donut right
        int ch = Math.Max(200, h - 134);
        int leftW = (w - gap) * 56 / 100;
        int rightW = w - gap - leftW;

        var hmOuter = new Rect(x, y, leftW, ch);
        dc.FillRoundRect(hmOuter, 14, p.Line);
        var hmIn = hmOuter.Inflate(-1);
        dc.FillRoundRect(hmIn, 13, p.Surface);
        Txt.Draw(dc, hmIn.X + 16, hmIn.Y + 12, I18n.T("stats.heatmap"), p.Ink, 14, Txt.Bold);
        var hmBmp = StatsArt.RenderHeatmap(st, _app.Today, hmIn.Width - 20, hmIn.Height - 44, p);
        if (hmBmp != null) dc.DrawImage(hmBmp, hmIn.X + 10, hmIn.Y + 36);

        var dnOuter = new Rect(x + leftW + gap, y, rightW, ch);
        dc.FillRoundRect(dnOuter, 14, p.Line);
        var dnIn = dnOuter.Inflate(-1);
        dc.FillRoundRect(dnIn, 13, p.Surface);
        Txt.Draw(dc, dnIn.X + 16, dnIn.Y + 12, I18n.T("stats.maturity"), p.Ink, 14, Txt.Bold);
        var dnBmp = StatsArt.RenderMasteryDonut(st, dnIn.Width - 20, dnIn.Height - 44, p);
        if (dnBmp != null) dc.DrawImage(dnBmp, dnIn.X + 10, dnIn.Y + 36);
    }

    int DrawTab(DrawingContext dc, int id, int x, int y, int h, string label, bool active)
    {
        var p = _app.P;
        int w = Txt.Width(label, 12, Txt.Bold) + 22;
        var r = new Rect(x, y, w, h);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 8, active ? p.Accent : (_hoverId == id ? p.Raised : p.Bg));
        Txt.DrawCenter(dc, r, label, active ? p.OnAccent : p.Ink, 12, Txt.Bold);
        return x + w + 6;
    }

    int DrawRightBtn(DrawingContext dc, int id, int rightX, int y, int h, string label, bool active)
    {
        var p = _app.P;
        int w = Txt.Width(label, 11, Txt.Bold) + 20;
        var r = new Rect(rightX - w, y, w, h);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 8, active ? p.AccentSoft : (_hoverId == id ? p.Raised : p.Bg));
        dc.StrokeRoundRect(r, 8, active ? p.Accent : p.Line, 1);
        Txt.DrawCenter(dc, r, label, active ? p.Accent : p.Ink, 11, Txt.Bold);
        return rightX - w - 6;
    }

    int DrawActionBtn(DrawingContext dc, int id, int x, int y, string label, int bg, int fg, int stroke = -1)
    {
        int w = Txt.Width(label, 12, Txt.Bold) + 24;
        var r = new Rect(x, y, w, 34);
        _hits.Add((id, r, ""));
        dc.FillRoundRect(r, 9, bg);
        if (stroke >= 0) dc.StrokeRoundRect(r, 9, stroke, 1);
        Txt.DrawCenter(dc, r, label, fg, 12, Txt.Bold);
        return x + w + 8;
    }

    public void RateCurrent(ReviewGrade grade)
    {
        var card = CurrentCard;
        if (card == null) return;
        _app.Store.GradeCard(card, grade, _app.Today);
        _queue.RemoveAt(0);
        if (grade == ReviewGrade.Again)
            _queue.Insert(Math.Min(2, _queue.Count), card);
        else
            _sessionDone++;
        Revealed = false;
        ShowHint = false;
        LastQuizCorrect = null;
        _quizBox.Text = "";
        UpdateChildVisibility();
        InvalidateMeasure();
        _app.W.UpdateLayout();
        InvalidateVisual();
    }

    public void RevealAnswer()
    {
        if (CurrentCard == null) return;
        if (QuizMode && !Revealed)
            LastQuizCorrect = SrsStore.CheckTypedAnswer(_quizBox.Text, CurrentCard.Back);
        Revealed = true;
        UpdateChildVisibility();
        InvalidateMeasure();
        _app.W.UpdateLayout();
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerEventArgs e)
    {
        base.OnPointerPressed(e);
        foreach (var h in _hits)
        {
            if (!h.R.Contains(e.X, e.Y)) continue;
            HandleClick(h.Id);
            e.Handled = true;
            return;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int nh = -1;
        foreach (var h in _hits) if (h.R.Contains(e.X, e.Y)) { nh = h.Id; break; }
        if (nh != _hoverId) { _hoverId = nh; InvalidateVisual(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (ActiveTab == StudyTab.Study && CurrentCard != null)
        {
            if (!Revealed && (e.Key == Keys.Space || e.Key == Keys.Enter)) { RevealAnswer(); e.Handled = true; }
            else if (Revealed && e.Key == '1') { RateCurrent(ReviewGrade.Again); e.Handled = true; }
            else if (Revealed && e.Key == '2') { RateCurrent(ReviewGrade.Hard); e.Handled = true; }
            else if (Revealed && e.Key == '3') { RateCurrent(ReviewGrade.Good); e.Handled = true; }
            else if (Revealed && e.Key == '4') { RateCurrent(ReviewGrade.Easy); e.Handled = true; }
            else if (e.Key == 'h' || e.Key == 'H') { ShowHint = !ShowHint; InvalidateVisual(); e.Handled = true; }
        }
    }

    void HandleClick(int id)
    {
        if (id >= 100 && id < 150) { StartDeck(id - 100); return; }
        if (id >= 300 && id < 320) { SelectedDeckIndex = id - 300; SelectedCardIndex = 0; InvalidateVisual(); return; }
        if (id >= 350 && id < 450) { SelectedCardIndex = id - 350; InvalidateVisual(); return; }
        if (id >= 221 && id <= 224) { RateCurrent((ReviewGrade)(id - 220)); return; }

        switch (id)
        {
            case 10: SwitchTab(StudyTab.Decks); break;
            case 11: SwitchTab(StudyTab.Study); break;
            case 12: SwitchTab(StudyTab.Manage); break;
            case 13: SwitchTab(StudyTab.Stats); break;
            case 20: _app.SetTheme(!_app.Dark); break;
            case 21: _app.ToggleLang(); break;
            case 201: QuizMode = false; Revealed = false; LastQuizCorrect = null; UpdateChildVisibility(); InvalidateMeasure(); _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 202: QuizMode = true;  Revealed = false; LastQuizCorrect = null; UpdateChildVisibility(); InvalidateMeasure(); _app.W.UpdateLayout(); InvalidateVisual(); break;
            case 210: StartDeck(SelectedDeckIndex, practiceAll: true); break;
            case 211: ShowHint = !ShowHint; InvalidateVisual(); break;
            case 212: case 213: RevealAnswer(); break;
            case 320:
                if (!string.IsNullOrWhiteSpace(_frontBox.Text) && !string.IsNullOrWhiteSpace(_backBox.Text))
                {
                    ActiveDeck.Cards.Add(new Flashcard
                    {
                        Id = $"{ActiveDeck.Id}_{ActiveDeck.Cards.Count + 1}",
                        Front = _frontBox.Text.Trim(), Back = _backBox.Text.Trim(), Note = _noteBox.Text.Trim(), Tag = "Custom", DueDate = _app.Today
                    });
                    _frontBox.Text = ""; _backBox.Text = ""; _noteBox.Text = "";
                    _app.Store.Save();
                    _app.ShowToast(I18n.T("toast.added"));
                }
                break;
            case 321:
                if (SelectedCardIndex >= 0 && SelectedCardIndex < ActiveDeck.Cards.Count && ActiveDeck.Cards.Count > 1)
                {
                    ActiveDeck.Cards.RemoveAt(SelectedCardIndex);
                    SelectedCardIndex = Math.Max(0, SelectedCardIndex - 1);
                    _app.Store.Save();
                    _app.ShowToast(I18n.T("toast.deleted"));
                }
                break;
            case 322:
                string csv = _app.Store.ExportDeckCsv(ActiveDeck);
                _app.ShowToast(I18n.T("toast.csv") + " " + csv);
                break;
        }
    }
}
