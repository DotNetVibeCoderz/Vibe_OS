using Assist;
using Buitenzorg.App;
using TriviaArenaAI;

internal sealed class TriviaApp : Desk
{
    static int Main(string[] args) => new TriviaApp().Start(args);
    protected override string Title => "TriviaArenaAI";

    int playerCount = 2;
    int activePlayer;
    readonly int[] scores = new int[4];
    int qIdx;
    int roundsPlayed;
    int streak;
    int? pickedOpt;
    string customTopic = "Sejarah Nusantara & Sains Modern";

    TriviaQuestion Current => TriviaBank.Questions[qIdx];

    void Answer(int opt)
    {
        if (pickedOpt != null) return;
        pickedOpt = opt;
        roundsPlayed++;
        if (opt == Current.CorrectIdx)
        {
            streak++;
            int pts = 100 + Current.Level * 25 + Math.Min(50, (streak - 1) * 15);
            scores[activePlayer] += pts;
            Notice = T($"BENAR! P{activePlayer + 1} +{pts} poin (Streak {streak}x)", $"CORRECT! P{activePlayer + 1} +{pts} pts (Streak {streak}x)");
        }
        else
        {
            streak = 0;
            Notice = T($"Kurang tepat! Jawaban benar: {(English ? Current.OptionsEn[Current.CorrectIdx] : Current.OptionsId[Current.CorrectIdx])}",
                $"Not quite! Correct answer: {Current.OptionsEn[Current.CorrectIdx]}");
        }
    }

    void NextQuestion()
    {
        pickedOpt = null;
        activePlayer = (activePlayer + 1) % playerCount;
        qIdx = (qIdx + 1) % TriviaBank.Questions.Length;
    }

    void ExportRecap()
    {
        string txt = TriviaBank.FormatRecap(playerCount, scores, roundsPlayed, customTopic, English);
        string file = "/disk/DOCS/TRIV" + Guid.NewGuid().ToString("N")[..4] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, txt)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "Trivia quiz question about " + customTopic[..Math.Min(55, customTopic.Length)]
            : $"Generate 2 challenging multiple-choice trivia questions (A/B/C/D) about '{customTopic}' with the correct answer and a 1-sentence fun fact for each. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "Trivia Host AI", AI.Ask(prompt, 440));
    }

    protected override void Draw()
    {
        var q = Current;
        string diff = q.Level == 1 ? T("Mudah", "Easy") : q.Level == 2 ? T("Sedang", "Medium") : T("Sulit", "Hard");

        // Left panel: Players, Scoreboard & Custom AI Topic
        Block(20, 77, 330, 448, P.Panel);
        Text(40, 96, T("Papan Skor Arena", "Arena Scoreboard"), P.Ink, 18, true);
        Button(40, 132, 290, $"{T("Jumlah Pemain", "Players")}: {playerCount}  ({T("Giliran", "Turn")}: P{activePlayer + 1})", () =>
        {
            playerCount = playerCount >= 4 ? 1 : playerCount + 1;
            activePlayer %= playerCount;
        });

        int sy = 178;
        for (int i = 0; i < playerCount; i++)
        {
            bool turn = i == activePlayer;
            Block(40, sy, 290, 36, turn ? P.AccentSoft : P.Surface);
            Text(56, sy + 9, $"{T("Pemain", "Player")} {i + 1}" + (turn ? "  <<" : ""), turn ? P.Accent : P.Ink, 14, true);
            Text(252, sy + 9, $"{scores[i]} pts", P.Gold, 14, true);
            sy += 42;
        }

        Text(40, 356, T("Topik Kuis AI Kustom:", "Custom AI Quiz Topic:"), P.Cyan, 12, true);
        Button(40, 378, 290, customTopic.Length > 28 ? customTopic[..28] + ".." : customTopic, () =>
            Edit("Astronomi / Sejarah / Coding", customTopic, s => { if (s.Length < 2) throw new FormatException(); customTopic = s; }, false, 90), false, 32);
        Button(40, 418, 290, T("Simpan Rekap Skor (.TXT)", "Save Score Recap (.TXT)"), ExportRecap, false, 32);
        Button(40, 460, 290, AI.Local ? "Local GGUF" : T("Buat Soal Baru via AI", "Generate AI Questions"), AskAi, true);

        // Right panel: Active Trivia Round + 4 Choices + Fun Fact
        Block(365, 77, 535, 448, P.Panel);
        Text(388, 96, $"{T("Ronde", "Round")} {qIdx + 1}/{TriviaBank.Questions.Length}  ·  {(English ? q.TopicEn : q.TopicId)}  ·  {diff}", P.Gold, 15, true);
        Text(786, 98, $"Streak: {streak}x", P.Cyan, 13, true);

        Block(388, 128, 488, 92, P.Surface);
        Lines(404, 142, English ? q.QuestionEn : q.QuestionId, 52, 3, P.Ink, 15);

        string[] opts = English ? q.OptionsEn : q.OptionsId;
        string[] keys = { "A", "B", "C", "D" };
        int oy = 232;
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            bool highlight = pickedOpt != null && (i == q.CorrectIdx || i == pickedOpt.Value);
            Button(388, oy, 488, $"{keys[i]}.  {opts[i]}", () => Answer(idx), highlight && i == q.CorrectIdx, 36);
            oy += 42;
        }

        if (pickedOpt != null)
        {
            Block(388, 404, 488, 56, P.Surface);
            Lines(402, 412, T("Fakta: ", "Fact: ") + (English ? q.FactEn : q.FactId), 56, 2, P.Accent, 12);
        }
        else
        {
            Text(388, 418, T($"Giliran Pemain {activePlayer + 1} memilih jawaban A–D...", $"Player {activePlayer + 1}'s turn — choose A–D..."), P.Ink2, 13);
        }

        Button(388, 468, 488, T("Soal Berikutnya >>", "Next Question >>"), NextQuestion, pickedOpt != null, 36);
    }

    protected override void Verify()
    {
        Check(TriviaBank.Questions.Length == 8, "8 trivia questions");
        Answer(Current.CorrectIdx);
        Check(scores[0] >= 100 && streak == 1, "scoring & streak");
        NextQuestion();
        Check(activePlayer == 1 && qIdx == 1 && pickedOpt == null, "turn rotation");
        string recap = TriviaBank.FormatRecap(2, scores, roundsPlayed, customTopic, true);
        Check(recap.Contains("P1:") && recap.Contains("P2:"), "recap export");
        Check(AI.Ask("Trivia", 6).Length > 0, "local ai");
    }
}
