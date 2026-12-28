using System.Text;

namespace ChefFridge;

internal sealed record Recipe(
    string NameId, string NameEn, string[] Ingredients, int Minutes,
    int Kcal, int ProteinG, int CarbsG, int FatG,
    bool Vegetarian, bool LowSugar, bool NutFree,
    string StepsId, string StepsEn);

internal sealed record MatchResult(Recipe Recipe, int Matched, int Total, string[] Missing)
{
    internal int Percent => Total > 0 ? Matched * 100 / Total : 0;
}

internal static class Kitchen
{
    internal static readonly Recipe[] Catalog =
    {
        new("Nasi Goreng Kampung", "Village Fried Rice",
            new[] { "nasi", "telur", "bawang", "kecap", "cabai", "ayam" }, 15, 480, 22, 58, 16,
            false, false, true,
            "1. Tumis bawang & cabai harum. 2. Orak-arik telur & ayam suwir. 3. Masukkan nasi & kecap manis, aduk api besar 4 menit.",
            "1. Saute garlic & chili until fragrant. 2. Scramble egg & shredded chicken. 3. Toss rice & sweet soy on high heat for 4 min."),
        new("Omelet Bayam Tahu", "Spinach Tofu Omelette",
            new[] { "telur", "bayam", "tahu", "bawang", "tomat" }, 12, 310, 24, 10, 19,
            true, true, true,
            "1. Kocok telur dengan garam & merica. 2. Tumis bawang, bayam & tahu potong dadu 2 menit. 3. Tuang telur, masak hingga matang keemasan.",
            "1. Whisk eggs with salt & pepper. 2. Saute garlic, spinach & diced tofu 2 min. 3. Pour eggs and cook until golden."),
        new("Soto Ayam Bening", "Clear Chicken Soto",
            new[] { "ayam", "bawang", "kunyit", "jahe", "tomat", "bihun" }, 35, 360, 32, 30, 11,
            false, true, true,
            "1. Rebus ayam dengan jahe & serai 25 menit. 2. Tumis bumbu halus bawang-kunyit, masukkan ke kuah. 3. Sajikan dengan bihun, tomat & jeruk nipis.",
            "1. Simmer chicken with ginger & lemongrass 25 min. 2. Stir-fry garlic-turmeric paste into broth. 3. Serve with vermicelli, tomato & lime."),
        new("Tumis Tempe Kangkung", "Stir-Fried Tempeh & Water Spinach",
            new[] { "tempe", "kangkung", "bawang", "cabai", "tomat" }, 14, 290, 18, 22, 14,
            true, true, true,
            "1. Goreng setengah matang tempe dadu. 2. Tumis bawang, cabai & tomat. 3. Masukkan kangkung & tempe, bumbui, masak 3 menit agar tetap renyah.",
            "1. Pan-sear diced tempeh. 2. Stir-fry garlic, chili & tomato. 3. Toss water spinach & tempeh on high heat for 3 min."),
        new("Capcay Kuah Sehat", "Healthy Mixed Veggie Stir-Fry",
            new[] { "wortel", "bayam", "tahu", "ayam", "bawang", "tomat" }, 18, 270, 20, 24, 9,
            false, true, true,
            "1. Tumis bawang putih & potongan ayam. 2. Masukkan wortel & 150 mL air, didihkan 5 menit. 3. Tambahkan tahu, bayam & tomat, kentalkan sedikit.",
            "1. Saute garlic & sliced chicken. 2. Add carrots & 150 mL water, simmer 5 min. 3. Add tofu, spinach & tomato, season to taste."),
        new("Tahu Telur Kacang", "Tofu Egg with Peanut Sauce",
            new[] { "tahu", "telur", "kacang", "bawang", "kecap", "tauge" }, 20, 440, 25, 28, 26,
            true, false, false,
            "1. Kocok telur dengan tahu dadu, dadar renyah. 2. Ulek kacang sangrai, bawang & kecap dengan air hangat. 3. Siram saus kacang & tabur tauge.",
            "1. Mix diced tofu into beaten eggs, pan-fry crisp. 2. Blend roasted peanuts, garlic & sweet soy. 3. Drizzle sauce & top with sprouts."),
        new("Sup Ayam Jahe", "Ginger Chicken Recovery Soup",
            new[] { "ayam", "jahe", "wortel", "bawang", "tomat" }, 30, 320, 30, 18, 12,
            false, true, true,
            "1. Tumis bawang putih & irisan jahe segar. 2. Masukkan potongan ayam & air 700 mL, didihkan. 3. Masukkan wortel & tomat hingga empuk.",
            "1. Saute garlic & fresh ginger slices. 2. Add chicken & 700 mL water, simmer. 3. Add carrots & tomato until tender."),
        new("Nasi Tim Tahu Bayam", "Steamed Tofu Spinach Rice Bowl",
            new[] { "nasi", "tahu", "bayam", "bawang", "jahe" }, 20, 340, 16, 52, 7,
            true, true, true,
            "1. Tumis bawang, jahe, tahu & bayam cincang dengan sedikit kaldu. 2. Campur bersama nasi hangat, kukus 10 menit hingga pulen.",
            "1. Saute garlic, ginger, diced tofu & chopped spinach in light stock. 2. Fold with rice and steam 10 min until fluffy."),
    };

    static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["egg"] = "telur", ["eggs"] = "telur", ["chicken"] = "ayam", ["spinach"] = "bayam",
        ["tofu"] = "tahu", ["rice"] = "nasi", ["tomato"] = "tomat", ["garlic"] = "bawang",
        ["onion"] = "bawang", ["tempeh"] = "tempe", ["carrot"] = "wortel", ["ginger"] = "jahe",
        ["chili"] = "cabai", ["soy"] = "kecap", ["peanut"] = "kacang", ["peanuts"] = "kacang",
    };

    internal static HashSet<string> ParsePantry(string raw)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string tok in raw.Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string s = tok.Trim().ToLowerInvariant();
            if (s.Length == 0 || s.Length > 32) continue;
            set.Add(Aliases.TryGetValue(s, out var norm) ? norm : s);
        }
        return set;
    }

    internal static List<MatchResult> Match(string pantryRaw, int dietMode)
    {
        var have = ParsePantry(pantryRaw);
        var list = new List<MatchResult>();
        foreach (var r in Catalog)
        {
            if (dietMode == 1 && !r.Vegetarian) continue;
            if (dietMode == 2 && !r.LowSugar) continue;
            if (dietMode == 3 && !r.NutFree) continue;
            int hits = 0;
            var missing = new List<string>();
            foreach (string ing in r.Ingredients)
            {
                if (have.Contains(ing)) hits++;
                else missing.Add(ing);
            }
            list.Add(new MatchResult(r, hits, r.Ingredients.Length, missing.ToArray()));
        }
        list.Sort((a, b) =>
        {
            int cmp = b.Percent.CompareTo(a.Percent);
            return cmp != 0 ? cmp : a.Missing.Length.CompareTo(b.Missing.Length);
        });
        return list;
    }

    internal static string BuildShoppingAndPlan(List<MatchResult> ranked, int servings, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? $"CHEFFRIDGE — 7-DAY MEAL & SHOPPING LIST ({servings} servings)" : $"CHEFFRIDGE — RENCANA MENU 7 HARI & BELANJA ({servings} porsi)");
        sb.AppendLine(new string('=', 56));
        string[] days = en
            ? new[] { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" }
            : new[] { "Sen", "Sel", "Rab", "Kam", "Jum", "Sab", "Min" };
        var buy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int d = 0; d < 7 && ranked.Count > 0; d++)
        {
            var m = ranked[d % ranked.Count];
            sb.AppendLine($"{days[d]}: {(en ? m.Recipe.NameEn : m.Recipe.NameId)} ({m.Recipe.Kcal * servings} kcal, {m.Percent}% pantry)");
            foreach (var miss in m.Missing) buy.Add(miss);
        }
        sb.AppendLine();
        sb.AppendLine(en ? "MISSING INGREDIENTS TO BUY:" : "DAFTAR BAHAN BELANJA:");
        if (buy.Count == 0) sb.AppendLine(en ? "- None! Pantry covers all items." : "- Tidak ada! Semua bahan tersedia di kulkas.");
        else foreach (var item in buy.OrderBy(x => x)) sb.AppendLine($"- {item} (x{servings})");
        return sb.ToString();
    }
}
