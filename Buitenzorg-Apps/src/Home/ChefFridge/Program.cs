using Assist;
using Buitenzorg.App;
using ChefFridge;

internal sealed class FridgeApp : Desk
{
    static int Main(string[] args) => new FridgeApp().Start(args);
    protected override string Title => "ChefFridge";

    string pantry = "telur, ayam, bayam, tahu, nasi, tomat, bawang";
    int diet; // 0=Halal/All, 1=Vegetarian, 2=Low-Sugar, 3=Nut-Free
    int servings = 2;
    int selected;

    List<MatchResult> Matches => Kitchen.Match(pantry, diet);

    string DietLabel() => diet switch
    {
        1 => "Vegetarian",
        2 => T("Rendah Gula", "Low Sugar"),
        3 => T("Bebas Kacang", "Nut-Free"),
        _ => T("Halal (Semua)", "Halal (All)")
    };

    void ExportPlan()
    {
        var list = Matches;
        string content = Kitchen.BuildShoppingAndPlan(list, servings, English);
        string file = "/disk/DOCS/CHEF" + Guid.NewGuid().ToString("N")[..5] + ".TXT";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, content)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        string prompt = AI.Local
            ? "Simple recipe using " + pantry[..Math.Min(70, pantry.Length)]
            : $"Create a healthy {DietLabel()} recipe for {servings} servings using fridge items: {pantry}. Include prep time, nutrition estimate, and step-by-step instructions. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "AI Chef", AI.Ask(prompt, 420));
    }

    protected override void Draw()
    {
        var list = Matches;
        if (selected >= list.Count) selected = 0;

        // Left panel: Fridge inventory + dietary controls
        Block(20, 77, 355, 448, P.Panel);
        Text(40, 96, T("Isi Kulkas & Filter", "Fridge & Diet Filter"), P.Ink, 18, true);
        Button(40, 134, 315, T("Edit Bahan Kulkas", "Edit Fridge Items"), () =>
            Edit("telur, ayam, bayam, tahu, nasi", pantry, s => { if (s.Length < 2) throw new FormatException(); pantry = s; selected = 0; }, false, 300));
        Lines(42, 178, pantry, 36, 3, P.Ink2, 13);

        Button(40, 246, 315, T("Diet: ", "Diet: ") + DietLabel(), () => { diet = (diet + 1) % 4; selected = 0; });
        Button(40, 290, 152, T("Porsi -", "Servings -"), () => servings = Math.Max(1, servings - 1));
        Button(203, 290, 152, $"{T("Porsi", "Servings")}: {servings} (+)", () => servings = Math.Min(8, servings + 1));

        Text(40, 342, T("Daftar Belanja & Menu 7 Hari", "7-Day Plan & Shopping List"), P.Cyan, 13, true);
        Button(40, 368, 315, T("Lihat Rencana 7 Hari", "Preview 7-Day Plan"), () =>
            ReadAll(T("Rencana Menu 7 Hari", "7-Day Meal Plan"), Kitchen.BuildShoppingAndPlan(list, servings, English)));
        Button(40, 414, 315, T("Ekspor Daftar Belanja (.TXT)", "Export Shopping List (.TXT)"), ExportPlan);
        Button(40, 460, 315, AI.Local ? "Local GGUF" : T("Tanya AI Chef", "Ask AI Chef"), AskAi, true);

        // Right panel: Ranked recipes & selected nutrition detail
        Block(390, 77, 510, 448, P.Panel);
        Text(412, 96, T($"Resep Cocok ({list.Count})", $"Matched Recipes ({list.Count})"), P.Ink, 18, true);
        int y = 134;
        for (int i = 0; i < Math.Min(4, list.Count); i++)
        {
            var m = list[i];
            string nm = English ? m.Recipe.NameEn : m.Recipe.NameId;
            Button(412, y, 466, $"{nm}  ·  {m.Percent}%  ({m.Recipe.Minutes}m · {m.Recipe.Kcal} kcal)", () => selected = i, i == selected, 34);
            y += 40;
        }

        if (list.Count > 0)
        {
            var cur = list[selected];
            var r = cur.Recipe;
            Block(412, 304, 466, 206, P.Surface);
            Text(428, 316, (English ? r.NameEn : r.NameId) + $" ({cur.Percent}%)", P.Accent, 15, true);
            Text(428, 340, $"{r.Kcal * servings} kcal  ·  P {r.ProteinG * servings}g  ·  C {r.CarbsG * servings}g  ·  F {r.FatG * servings}g  ({servings}x)", P.Gold, 12, true);
            string miss = cur.Missing.Length == 0
                ? T("Semua bahan tersedia di kulkas!", "All ingredients ready in fridge!")
                : T("Kurang: ", "Missing: ") + string.Join(", ", cur.Missing);
            Text(428, 362, miss, cur.Missing.Length == 0 ? P.Accent : P.Cyan, 12);
            Lines(428, 386, English ? r.StepsEn : r.StepsId, 52, 4, P.Ink, 13);
        }
    }

    protected override void Verify()
    {
        var all = Kitchen.Match("telur, bayam, tahu, bawang, tomat", 0);
        Check(all.Count == 8, "catalog size");
        Check(all[0].Recipe.NameId.Contains("Omelet") && all[0].Percent == 100, "exact match ranking");
        var veg = Kitchen.Match("telur, bayam, tahu, bawang, tomat", 1);
        Check(veg.All(x => x.Recipe.Vegetarian), "vegetarian filter");
        var nutFree = Kitchen.Match("tahu, telur, kacang", 3);
        Check(nutFree.All(x => x.Recipe.NutFree), "nut-free allergy filter");
        var enAlias = Kitchen.Match("egg, spinach, tofu, garlic, tomato", 0);
        Check(enAlias[0].Percent == 100, "english ingredient alias");
        string plan = Kitchen.BuildShoppingAndPlan(all, 2, false);
        Check(plan.Contains("Sen:") && plan.Contains("Min:"), "7-day plan");
        Check(AI.Ask("Recipe", 6).Length > 0, "local ai");
    }
}
