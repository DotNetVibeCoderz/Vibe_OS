using System.Text;

namespace StoryForge;

internal sealed record StoryChoice(string LabelId, string LabelEn, int NextScene, int HpDelta, int EnergyDelta, int GoldDelta, string? GrantItem);
internal sealed record StoryScene(string TitleId, string TitleEn, string BodyId, string BodyEn, StoryChoice[] Choices);
internal sealed record WorldSetting(string NameId, string NameEn, string HeroClass, StoryScene[] Scenes);

internal static class ChronicleEngine
{
    internal static readonly WorldSetting[] Worlds =
    {
        new("Rimba Pusaka Nusantara", "Nusantara Relic Forest", "Penjelajah / Ranger", new[]
        {
            new StoryScene("Gerbang Candi Berkabut", "Misty Temple Gate",
                "Kabut biru menyelimuti tangga batu Candi Pajajaran di tengah rimba hujan. Lentera kuninganmu menyorot ukiran Kujang kuno dan dua lorong rahasia: satu menuju aula prasasti, satu lagi ke mata air bercahaya.",
                "Blue mist clings to the mossy stone stairs of Pajajaran Temple. Your brass lantern reveals an ancient Kujang relief and two passages: one leading to the inscription hall, another to a luminous spring.",
                new[]
                {
                    new StoryChoice("Teliti Prasasti Kuno (+Item: Peta Kujang)", "Inspect Inscription (+Item: Kujang Map)", 1, 0, -10, 15, "Peta Kujang"),
                    new StoryChoice("Minum di Mata Air Bercahaya (+15 HP)", "Drink from Luminous Spring (+15 HP)", 2, 15, 10, 0, "Air Pusaka"),
                }),
            new StoryScene("Aula Prasasti Emas", "Hall of Golden Inscriptions",
                "Di tengah aula berdiri peti batu terkunci mekanisme bintang. Peta Kujang membantumu memutar piringan berukir matahari tanpa memicu jebakan anak panah!",
                "In the center stands a stone coffer sealed by a star dial. Your Kujang Map helps align the solar rings cleanly without triggering the dart trap!",
                new[]
                {
                    new StoryChoice("Buka Peti Kristal (+50 Koin & Kristal)", "Open Crystal Coffer (+50 Gold & Crystal)", 2, 0, -10, 50, "Kristal Zamrud"),
                    new StoryChoice("Kembali ke Gerbang Utama", "Return to Temple Gate", 0, 0, 5, 0, null),
                }),
            new StoryScene("Puncak Altar Rimba", "Forest Altar Summit",
                "Sinar fajar menembus kanopi raksasa saat gerbang pusaka terbuka lebar. Penjaga hutan mengangguk hormat dan menawarimu jalan pulang atau ekspedisi ke puncak gunung.",
                "Dawn rays pierce the giant canopy as the sanctuary gate opens. The forest guardian nods in respect, offering safe passage home or a new mountain expedition.",
                new[]
                {
                    new StoryChoice("Mulai Babak Baru di Gerbang Candi", "Begin New Chapter at Temple Gate", 0, 10, 15, 20, null),
                    new StoryChoice("Berdagang di Pos Rimba (+25 Koin)", "Trade at Ranger Outpost (+25 Gold)", 1, 5, 10, 25, "Ramuan Jahe"),
                }),
        }),
        new("Misteri Kota Hujan 1928", "Rain City Mystery 1928", "Detektif / Sleuth", new[]
        {
            new StoryScene("Stasiun Kereta Berkabut", "Foggy Train Station",
                "Hujan deras mengguyur peron Stasiun Buitenzorg pukul 21.00. Sebuah telegram tersobek ditemukan di bangku tunggu menyebut jam saku perak yang hilang dari arsip kebun raya.",
                "Heavy rain pours over Buitenzorg Station at 9 PM. A torn telegram on the bench mentions a missing silver pocket watch from the botanical archives.",
                new[]
                {
                    new StoryChoice("Periksa Telegram Sobek (+Bukti: Kode 412)", "Inspect Torn Telegram (+Clue: Code 412)", 1, 0, -5, 10, "Kode 412"),
                    new StoryChoice("Wawancara Kepala Stasiun", "Question Stationmaster", 2, 0, -10, 15, "Tiket Malam"),
                }),
            new StoryScene("Perpustakaan Arsip Tua", "Old Botanical Archive",
                "Kode 412 membuka laci arsip botani tempat sebuah buku catatan berkode Morse tersembunyi di balik katalog anggrek langka.",
                "Code 412 unlocks the botanical drawer revealing a Morse-coded ledger hidden behind the rare orchid catalog.",
                new[]
                {
                    new StoryChoice("Pecahkan Sandi & Temukan Jam Perak (+40 Koin)", "Crack Cipher & Recover Watch (+40 Gold)", 2, 0, -10, 40, "Jam Perak"),
                    new StoryChoice("Kembali ke Stasiun", "Return to Station", 0, 5, 10, 0, null),
                }),
            new StoryScene("Konfrontasi di Kafe Sudut", "Corner Cafe Showdown",
                "Di balik uap kopi tubruk, sang kolektor misterius akhirnya mengakui bahwa ia hanya ingin melindungi jam pusaka itu dari pencuri internasional. Kasus terpecahkan!",
                "Through the steam of hot coffee, the mysterious collector confesses he hid the heirloom watch to protect it from international thieves. Case solved!",
                new[]
                {
                    new StoryChoice("Buka Kasus Baru di Stasiun", "Open Next Case at Station", 0, 10, 15, 25, null),
                    new StoryChoice("Arsipkan Bukti ke Kantor", "File Evidence at Office", 1, 0, 10, 10, null),
                }),
        }),
        new("Stasiun Orbit Garuda", "Garuda Orbital Station", "Komandan / Pilot", new[]
        {
            new StoryScene("Dek Pengamatan Orbit LEO", "LEO Observation Deck",
                "Alarm kuning berkedip pelan di sektor panel surya Timur. Sensor mendeteksi serpihan mikrometeorit dan sinyal suar misterius dari satelit kuno yang melintas 2 km di depan.",
                "Amber alerts blink gently along the East solar array. Sensors detect micrometeoroid debris and a curious beacon ping from a derelict satellite 2 km ahead.",
                new[]
                {
                    new StoryChoice("Kirim Drone Perbaikan (+Item: Sel Energi)", "Deploy Repair Drone (+Item: Power Cell)", 1, 0, -10, 30, "Sel Energi"),
                    new StoryChoice("Dekode Sinyal Suar Satelit", "Decode Satellite Beacon", 2, 0, -15, 20, "Log Telemetri"),
                }),
            new StoryScene("Ruang Reaktor Surya", "Solar Reactor Bay",
                "Drone perbaikan berhasil menambal saluran pendingin dan memulihkan efisiensi panel surya hingga 98%. Kapten memuji sigapnya tim teknismu!",
                "The repair drone seals the coolant line cleanly and restores solar efficiency to 98%. The Captain commends your engineering crew!",
                new[]
                {
                    new StoryChoice("Lanjut Selidiki Satelit Kuno", "Investigate Derelict Satellite", 2, 10, 10, 35, "Chip Bintang"),
                    new StoryChoice("Kembali ke Dek Orbit", "Return to Observation Deck", 0, 5, 15, 0, null),
                }),
            new StoryScene("Anjungan Komando Garuda", "Garuda Command Bridge",
                "Sinyal tersebut ternyata kapsul waktu digital dari misi antariksa perdana! Seluruh kru merayakan keberhasilan misi penyelamatan di atas lengkung biru bumi.",
                "The beacon turns out to be a digital time capsule from the inaugural space mission! The crew celebrates above Earth's glowing blue horizon.",
                new[]
                {
                    new StoryChoice("Mulai Patroli Orbit Berikutnya", "Start Next Orbital Shift", 0, 10, 20, 25, null),
                    new StoryChoice("Audit Reaktor Surya", "Audit Solar Reactor", 1, 0, 10, 15, null),
                }),
        }),
    };

    internal static string ExportChronicle(WorldSetting w, int hp, int energy, int gold, List<string> inv, List<string> log, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# StoryForge — {(en ? w.NameEn : w.NameId)}");
        sb.AppendLine($"- Hero: {w.HeroClass} | HP {hp}/100 | Energy {energy}/100 | Gold {gold}");
        sb.AppendLine($"- Inventory: {(inv.Count == 0 ? "-" : string.Join(", ", inv))}");
        sb.AppendLine();
        sb.AppendLine(en ? "## Adventure Log" : "## Kronik Petualangan");
        foreach (var l in log) sb.AppendLine("- " + l);
        return sb.ToString();
    }
}
