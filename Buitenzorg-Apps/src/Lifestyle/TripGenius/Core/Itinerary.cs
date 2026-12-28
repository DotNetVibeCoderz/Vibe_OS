using System.Text;

namespace TripGenius;

internal sealed record DayPlan(string AreaId, string AreaEn, string MorningId, string MorningEn, string AfternoonId, string AfternoonEn, string FoodId, string FoodEn);
internal sealed record Destination(string City, int HotelPerNightRp, int FoodPerDayRp, int TransportPerDayRp, int TicketPerDayRp, DayPlan[] Days, string PackingId, string PackingEn);
internal sealed record BudgetBreakdown(long HotelRp, long FoodRp, long TransportRp, long TicketsRp, long BufferRp)
{
    internal long TotalRp => HotelRp + FoodRp + TransportRp + TicketsRp + BufferRp;
}

internal static class Itinerary
{
    internal static readonly Destination[] Presets =
    {
        new("Bogor & Puncak", 550_000, 180_000, 140_000, 120_000, new[]
        {
            new DayPlan("Bogor Tengah (Botani)", "Central Bogor (Botanical)",
                "Kebun Raya Bogor & Museum Zoologi", "Bogor Botanical Gardens & Zoology Museum",
                "Istana Bogor & Taman Sempur sore", "Bogor Palace Walk & Sempur Park",
                "Soto Mie Bogor & Asinan Gedung Dalam (Halal)", "Bogor Soto Mie & Gedung Dalam Asinan (Halal)"),
            new DayPlan("Puncak & Cisarua", "Puncak Highlands",
                "Kebun Teh Gunung Mas & Tea Walk", "Gunung Mas Tea Plantation Walk",
                "Taman Safari / Curug Cilember", "Cilember Waterfall & Nature Trail",
                "Sate Maranggi & Jagung Bakar Puncak (Halal)", "Sate Maranggi & Grilled Corn (Halal)"),
            new DayPlan("Sentul & Kuliner Suryakencana", "Sentul & Suryakencana",
                "Trekking Curug Leuwi Hejo Sentul", "Sentul Leuwi Hejo Waterfall Trek",
                "Belanja oleh-oleh Lapis Talas & Kopi Bogor", "Taro Layer Cake & Bogor Coffee Souvenirs",
                "Doclang & Toge Goreng Suryakencana (Halal)", "Doclang & Toge Goreng Local Eats (Halal)"),
        }, "Payung/jas hujan, jaket tipis, sepatu trekking, powerbank", "Umbrella/raincoat, light jacket, walking shoes, power bank"),

        new("Yogyakarta", 480_000, 150_000, 120_000, 130_000, new[]
        {
            new DayPlan("Kraton & Malioboro", "Royal Palace & Malioboro",
                "Kraton Yogyakarta & Taman Sari", "Yogyakarta Palace & Taman Sari Water Castle",
                "Pasar Beringharjo & Jalan Malioboro", "Beringharjo Batik Market & Malioboro",
                "Gudeg Yu Djum & Kopi Joss Tugu (Halal)", "Gudeg Yu Djum & Charcoal Coffee (Halal)"),
            new DayPlan("Prambanan & Tebing Breksi", "Prambanan & Breksi Cliff",
                "Candi Prambanan & Candi Ratu Boko", "Prambanan Temple & Ratu Boko Hill",
                "Sunset di Tebing Breksi & Obelix Hills", "Sunset at Breksi Cliff & Obelix Hills",
                "Sate Klathak Pak Pong Bantul (Halal)", "Sate Klathak Grilled Lamb (Halal)"),
            new DayPlan("Kaliurang & Merapi", "Kaliurang & Mt. Merapi",
                "Lava Tour Jeep Merapi & Museum Ullen Sentalu", "Merapi Lava Jeep Tour & Ullen Sentalu Museum",
                "Oleh-oleh Bakpia Pathok & Batik", "Bakpia Pathok & Batik Souvenirs",
                "Jadah Tempe Mbah Carik Kaliurang (Halal)", "Jadah Tempe Kaliurang (Halal)"),
        }, "Topi, tabir surya, sandal jalan, baju katun adem", "Sun hat, sunscreen, comfy sandals, breathable cotton"),

        new("Bali (Halal Friendly)", 720_000, 220_000, 180_000, 160_000, new[]
        {
            new DayPlan("Ubud & Kintamani", "Ubud & Kintamani",
                "Terasering Sawah Tegallalang & Pasar Seni Ubud", "Tegallalang Rice Terraces & Ubud Art Market",
                "Panorama Danau & Gunung Batur Kintamani", "Mt. Batur & Lake Panorama Viewpoint",
                "Ayam Betutu Gilimanuk Halal & Kopi Kintamani", "Halal Ayam Betutu & Kintamani Coffee"),
            new DayPlan("Uluwatu & Jimbaran", "Uluwatu & Jimbaran",
                "Pantai Melasti & Tebing Pura Uluwatu", "Melasti Beach & Uluwatu Clifftop",
                "Tari Kecak Senja di Uluwatu", "Sunset Kecak Fire Dance",
                "Seafood Bakar Halal Pantai Jimbaran", "Halal Grilled Seafood on Jimbaran Beach"),
            new DayPlan("Sanur & Nusa Dua", "Sanur & Nusa Dua",
                "Sunrise Pantai Sanur & Puja Mandala", "Sanur Sunrise Walk & Puja Mandala",
                "Waterblow Nusa Dua & Oleh-oleh Krisna", "Nusa Dua Waterblow & Souvenir Market",
                "Nasi Ayam Kedewatan Ibu Mangku Halal", "Halal Nasi Ayam Kedewatan"),
        }, "Kacamata hitam, sunblock SPF50, pakaian renang, adapter", "Sunglasses, SPF50 sunscreen, swimwear, travel adapter"),

        new("Bandung", 520_000, 170_000, 130_000, 110_000, new[]
        {
            new DayPlan("Kota Tua & Braga", "Heritage & Braga",
                "Gedung Sate, Museum Geologi & Jalan Braga", "Gedung Sate, Geology Museum & Braga Street",
                "Alun-Alun Bandung & Cihampelas Walk", "Bandung Square & Cihampelas Walk",
                "Batagor Kingsley & Mie Kocok Kebon Jukut (Halal)", "Kingsley Batagor & Beef Noodle Soup (Halal)"),
            new DayPlan("Lembang & Tangkuban Perahu", "Lembang Highlands",
                "Kawah Ratu Tangkuban Perahu & Orchid Forest", "Tangkuban Perahu Crater & Orchid Forest",
                "Floating Market & Farmhouse Lembang", "Floating Market & Lembang Farmhouse",
                "Sate Kelinci / Nasi Liwet Sunda (Halal)", "Sundanese Nasi Liwet Platter (Halal)"),
            new DayPlan("Ciwidey Selatan", "South Ciwidey",
                "Kawah Putih & Ranca Upas", "White Crater Lake & Ranca Upas",
                "Belanja Kartika Sari & Factory Outlet Riau", "Kartika Sari Pastries & Riau Outlets",
                "Surabi Enhaii & Bandrek Hangat (Halal)", "Traditional Surabi & Spiced Ginger Drink (Halal)"),
        }, "Jaket hangat Lembang, sepatu jalan, jas hujan lipat", "Warm Lembang jacket, walking shoes, compact poncho"),
    };

    internal static BudgetBreakdown EstimateBudget(Destination d, int days, int travelers, int tier)
    {
        if (days is < 1 or > 14 || travelers is < 1 or > 12) throw new FormatException();
        double mult = tier switch { 0 => 0.72, 1 => 1.0, _ => 1.55 };
        int rooms = (travelers + 1) / 2;
        long hotel = (long)Math.Round(d.HotelPerNightRp * mult * Math.Max(1, days - 1) * rooms);
        long food = (long)Math.Round(d.FoodPerDayRp * mult * days * travelers);
        long trans = (long)Math.Round(d.TransportPerDayRp * mult * days * Math.Max(1, (travelers + 3) / 4));
        long tickets = (long)d.TicketPerDayRp * days * travelers;
        long buffer = (hotel + food + trans + tickets) / 10;
        return new BudgetBreakdown(hotel, food, trans, tickets, buffer);
    }

    internal static string FormatRp(long rp) => rp >= 1_000_000 ? $"Rp {rp / 1_000_000.0:F2} Jt" : $"Rp {rp / 1_000.0:F0} rb";

    internal static string ExportMarkdown(Destination d, int days, int travelers, int tier, bool en)
    {
        var b = EstimateBudget(d, days, travelers, tier);
        var sb = new StringBuilder();
        sb.AppendLine($"# TripGenius — {d.City} ({days} {(en ? "Days" : "Hari")}, {travelers} {(en ? "Travelers" : "Orang")})");
        sb.AppendLine($"- Total Budget: **{FormatRp(b.TotalRp)}** ({FormatRp(b.TotalRp / Math.Max(1, travelers))}/{(en ? "person" : "orang")})");
        sb.AppendLine($"- Split: Hotel {FormatRp(b.HotelRp)} | Food {FormatRp(b.FoodRp)} | Transport {FormatRp(b.TransportRp)} | Tickets {FormatRp(b.TicketsRp)} | 10% Buffer {FormatRp(b.BufferRp)}");
        sb.AppendLine($"- Packing: {(en ? d.PackingEn : d.PackingId)}");
        sb.AppendLine();
        for (int i = 0; i < days; i++)
        {
            var dp = d.Days[i % d.Days.Length];
            sb.AppendLine($"## {(en ? "Day" : "Hari")} {i + 1}: {(en ? dp.AreaEn : dp.AreaId)}");
            sb.AppendLine($"- {(en ? "Morning" : "Pagi")}: {(en ? dp.MorningEn : dp.MorningId)}");
            sb.AppendLine($"- {(en ? "Afternoon" : "Sore")}: {(en ? dp.AfternoonEn : dp.AfternoonId)}");
            sb.AppendLine($"- {(en ? "Culinary" : "Kuliner")}: {(en ? dp.FoodEn : dp.FoodId)}\n");
        }
        return sb.ToString();
    }
}
