using Assist;
using Buitenzorg.App;
using FitCoachAI;

internal sealed class FitApp : Desk
{
    static int Main(string[] args) => new FitApp().Start(args);
    protected override string Title => "FitCoachAI";

    double weightKg = 70.0, heightCm = 170.0;
    int age = 28;
    int goal; // 0=Fat Loss, 1=Muscle, 2=Fitness
    int equip = 1; // 0=Bodyweight, 1=Dumbbell, 2=Gym
    int loggedSessions = 2;

    string GoalLabel() => goal switch
    {
        0 => T("Turun Berat (-400)", "Fat Loss (-400)"),
        1 => T("Bangun Otot (+280)", "Build Muscle (+280)"),
        _ => T("Bugar & Stabil", "Maintain Fitness")
    };

    string EquipLabel() => equip switch
    {
        0 => T("Tanpa Alat", "Bodyweight"),
        1 => "Dumbbell",
        _ => "Full Gym"
    };

    void ExportPlan()
    {
        string md = FitnessEngine.ExportMarkdown(weightKg, heightCm, age, goal, equip, loggedSessions, English);
        string file = "/disk/DOCS/FIT" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var m = FitnessEngine.Calculate(weightKg, heightCm, age, goal);
        string prompt = AI.Local
            ? $"Workout tip for {GoalLabel()} {EquipLabel()}"
            : $"Create a safe 1-day meal & {EquipLabel()} workout coaching tip for a {age}y adult ({weightKg}kg, {heightCm}cm, target {m.TargetKcal} kcal, {m.ProteinG}g protein, goal: {GoalLabel()}). Reply concisely in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "FitCoach AI", AI.Ask(prompt, 420));
    }

    protected override void Draw()
    {
        var m = FitnessEngine.Calculate(weightKg, heightCm, age, goal);
        var days = FitnessEngine.BuildRoutine(equip, goal);

        // Left panel: Biometrics & Goal controls
        Block(20, 77, 355, 448, P.Panel);
        Text(40, 96, T("Profil & Target Nutrisi", "Profile & Nutrition Targets"), P.Ink, 18, true);

        Button(40, 134, 152, $"BB: {weightKg:F0} kg", () => Edit("30 - 220", weightKg.ToString("F0"), s => { double v = double.Parse(s); FitnessEngine.Calculate(v, heightCm, age, goal); weightKg = v; }));
        Button(203, 134, 152, $"TB: {heightCm:F0} cm", () => Edit("120 - 230", heightCm.ToString("F0"), s => { double v = double.Parse(s); FitnessEngine.Calculate(weightKg, v, age, goal); heightCm = v; }));
        Button(40, 178, 315, T("Target: ", "Goal: ") + GoalLabel(), () => goal = (goal + 1) % 3);
        Button(40, 222, 315, T("Alat: ", "Equipment: ") + EquipLabel(), () => equip = (equip + 1) % 3);

        // Nutrition summary card
        Block(40, 268, 315, 118, P.Surface);
        Text(56, 280, $"TARGET: {m.TargetKcal} kcal / {T("hari", "day")}", P.Accent, 16, true);
        Text(56, 306, $"BMI {m.Bmi:F1}  ·  BMR {m.Bmr}  ·  TDEE {m.Tdee}", P.Ink2, 12);
        Text(56, 330, $"Protein: {m.ProteinG}g  ·  {T("Karbo", "Carbs")}: {m.CarbsG}g  ·  {T("Lemak", "Fat")}: {m.FatG}g", P.Gold, 13, true);
        // Progress bar
        Text(56, 354, $"{T("Sesi Minggu Ini", "Weekly Sessions")}: {loggedSessions} / 4", P.Cyan, 12, true);
        Block(225, 357, 114, 10, P.Line);
        Block(225, 357, Math.Clamp(114 * loggedSessions / 4, 4, 114), 10, P.Accent);

        Button(40, 404, 152, T("Catat Sesi +1", "Log Session +1"), () => loggedSessions = (loggedSessions + 1) % 5);
        Button(203, 404, 152, T("Ekspor .MD", "Export .MD"), ExportPlan);
        Button(40, 460, 315, AI.Local ? "Local GGUF" : T("Tanya AI FitCoach", "Ask AI FitCoach"), AskAi, true);

        // Right panel: 4-day adaptive workout program
        Block(390, 77, 510, 448, P.Panel);
        Text(412, 96, T("Program Latihan 4 Hari (", "4-Day Adaptive Program (") + EquipLabel() + ")", P.Ink, 17, true);
        int y = 136;
        for (int i = 0; i < days.Length; i++)
        {
            var d = days[i];
            bool done = i < loggedSessions;
            Block(412, y, 466, 82, P.Surface);
            Text(428, y + 10, $"{(English ? d.DayEn : d.DayId)} — {(English ? d.FocusEn : d.FocusId)}", done ? P.Accent : P.Cyan, 14, true);
            if (done) Text(812, y + 10, T("SELESAI", "DONE"), P.Accent, 11, true);
            Lines(428, y + 34, English ? d.MovesEn : d.MovesId, 52, 2, P.Ink, 13);
            y += 92;
        }
    }

    protected override void Verify()
    {
        var cut = FitnessEngine.Calculate(70, 170, 28, 0);
        var bulk = FitnessEngine.Calculate(70, 170, 28, 1);
        Check(cut.TargetKcal < cut.Tdee && bulk.TargetKcal > bulk.Tdee, "calorie target logic");
        Check(cut.ProteinG >= 100 && cut.CarbsG >= 60 && cut.FatG >= 30, "macro split");
        Check(Math.Abs(cut.Bmi - 24.22) < 0.2, "bmi math");
        Check(FitnessEngine.BuildRoutine(0, 0).Length == 4 && FitnessEngine.BuildRoutine(2, 1).Length == 4, "4-day routines");
        string md = FitnessEngine.ExportMarkdown(70, 170, 28, 0, 1, 2, true);
        Check(md.Contains("FitCoachAI") && md.Contains("Day 4"), "markdown export");
        Check(AI.Ask("Fit", 6).Length > 0, "local ai");
    }
}
