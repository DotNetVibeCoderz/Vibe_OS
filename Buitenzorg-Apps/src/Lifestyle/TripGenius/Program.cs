using Assist;
using Buitenzorg.App;
using TripGenius;

internal sealed class TripApp : Desk
{
    static int Main(string[] args) => new TripApp().Start(args);
    protected override string Title => "TripGenius";

    int cityIdx;
    int days = 3;
    int travelers = 2;
    int tier = 1; // 0=Hemat, 1=Seimbang, 2=Nyaman

    Destination Current => Itinerary.Presets[cityIdx];

    string TierLabel() => tier switch
    {
        0 => T("Hemat", "Budget"),
        1 => T("Seimbang", "Balanced"),
        _ => T("Nyaman", "Comfort")
    };

    void ExportPlan()
    {
        string md = Itinerary.ExportMarkdown(Current, days, travelers, tier, English);
        string file = "/disk/DOCS/TRIP" + Guid.NewGuid().ToString("N")[..5] + ".MD";
        if (Files.Size(file) >= 0 || !Files.WriteAllText(file, md)) throw new IOException();
        Notice = file;
    }

    void AskAi()
    {
        var b = Itinerary.EstimateBudget(Current, days, travelers, tier);
        string prompt = AI.Local
            ? $"Travel itinerary for {Current.City} {days} days"
            : $"Create an efficient {days}-day halal-friendly itinerary for {travelers} travelers in {Current.City} ({TierLabel()} style, budget around {Itinerary.FormatRp(b.TotalRp)}). Cluster nearby attractions per day, include local halal food and transit tips. Reply in {T("Indonesian", "English")}.";
        ReadAll(AI.Local ? "GGUF" : "TripGenius AI", AI.Ask(prompt, 460));
    }

    protected override void Draw()
    {
        var d = Current;
        var b = Itinerary.EstimateBudget(d, days, travelers, tier);

        // Left panel: Destination & budget parameters
        Block(20, 77, 345, 448, P.Panel);
        Text(40, 96, T("Destinasi & Anggaran", "Destination & Budget"), P.Ink, 18, true);

        int y = 134;
        for (int i = 0; i < Itinerary.Presets.Length; i++)
        {
            int idx = i;
            Button(40, y, 305, Itinerary.Presets[i].City, () => cityIdx = idx, i == cityIdx, 32);
            y += 38;
        }

        Button(40, 294, 148, $"{T("Hari", "Days")}: {days} (+)", () => days = days >= 5 ? 1 : days + 1);
        Button(197, 294, 148, $"{T("Orang", "Pax")}: {travelers} (+)", () => travelers = travelers >= 6 ? 1 : travelers + 1);
        Button(40, 336, 305, T("Gaya: ", "Style: ") + TierLabel(), () => tier = (tier + 1) % 3);

        // Budget Summary Card
        Block(40, 380, 305, 70, P.Surface);
        Text(54, 388, $"{T("Total Estimasi", "Total Est.")}: {Itinerary.FormatRp(b.TotalRp)}", P.Accent, 15, true);
        Text(54, 410, $"{Itinerary.FormatRp(b.TotalRp / travelers)}/{T("org", "pax")} · Hotel {Itinerary.FormatRp(b.HotelRp)}", P.Gold, 12);
        Text(54, 428, $"Food {Itinerary.FormatRp(b.FoodRp)} · Trans {Itinerary.FormatRp(b.TransportRp)}", P.Ink2, 11);

        Button(40, 460, 148, T("Simpan .MD", "Save .MD"), ExportPlan);
        Button(197, 460, 148, AI.Local ? "Local GGUF" : T("Tanya AI", "Ask AI"), AskAi, true);

        // Right panel: Clustered daily itinerary + packing list
        Block(380, 77, 520, 448, P.Panel);
        Text(402, 96, $"{d.City} — {days} {T("Hari", "Days")} · {T("Rute Terklaster", "Clustered Route")}", P.Ink, 17, true);

        int ry = 134;
        for (int i = 0; i < Math.Min(3, days); i++)
        {
            var dp = d.Days[i % d.Days.Length];
            Block(402, ry, 476, 98, P.Surface);
            Text(416, ry + 8, $"{T("Hari", "Day")} {i + 1}: {(English ? dp.AreaEn : dp.AreaId)}", P.Cyan, 14, true);
            Text(416, ry + 30, $"{T("Pagi", "AM")}: {(English ? dp.MorningEn : dp.MorningId)}", P.Ink, 12);
            Text(416, ry + 50, $"{T("Sore", "PM")}: {(English ? dp.AfternoonEn : dp.AfternoonId)}", P.Ink2, 12);
            Text(416, ry + 70, $"{T("Kuliner", "Food")}: {(English ? dp.FoodEn : dp.FoodId)}", P.Gold, 12, true);
            ry += 106;
        }

        Text(402, 456, T("Perlengkapan: ", "Packing: ") + (English ? d.PackingEn : d.PackingId), P.Ink2, 12);
        Button(402, 480, 476, T("Pratinjau Itinerary Lengkap & Rincian Biaya", "Preview Full Itinerary & Cost Breakdown"), () =>
            ReadAll(d.City, Itinerary.ExportMarkdown(d, days, travelers, tier, English)), false, 32);
    }

    protected override void Verify()
    {
        Check(Itinerary.Presets.Length == 4, "destinations");
        var bLow = Itinerary.EstimateBudget(Itinerary.Presets[0], 3, 2, 0);
        var bHigh = Itinerary.EstimateBudget(Itinerary.Presets[0], 3, 2, 2);
        Check(bHigh.TotalRp > bLow.TotalRp && bLow.BufferRp > 0, "budget tiers");
        string md = Itinerary.ExportMarkdown(Itinerary.Presets[1], 3, 2, 1, false);
        Check(md.Contains("Yogyakarta") && md.Contains("Hari 3"), "itinerary markdown");
        bool bad = false;
        try { Itinerary.EstimateBudget(Itinerary.Presets[0], 0, 2, 1); } catch (FormatException) { bad = true; }
        Check(bad, "reject zero days");
        Check(AI.Ask("Trip", 6).Length > 0, "local ai");
    }
}
