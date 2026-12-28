using System.Text;

namespace TriviaArenaAI;

internal sealed record TriviaQuestion(
    string TopicId, string TopicEn, int Level,
    string QuestionId, string QuestionEn,
    string[] OptionsId, string[] OptionsEn, int CorrectIdx,
    string FactId, string FactEn);

internal static class TriviaBank
{
    internal static readonly TriviaQuestion[] Questions =
    {
        new("Sains", "Science", 1,
            "Planet manakah di Tata Surya yang memiliki cincin paling mencolok dan densitas lebih rendah dari air?",
            "Which Solar System planet has the most prominent rings and a density lower than water?",
            new[] { "Jupiter", "Saturnus", "Uranus", "Neptunus" },
            new[] { "Jupiter", "Saturn", "Uranus", "Neptune" }, 1,
            "Densitas rata-rata Saturnus hanya ~0,687 g/cm³ karena tersusun mayoritas hidrogen dan helium.",
            "Saturn's mean density is only ~0.687 g/cm³ as it is composed mostly of hydrogen and helium."),
        new("Nusantara", "Archipelago", 1,
            "Kebun Raya Bogor yang didirikan pada tahun 1817 merupakan salah satu kebun botani tertua di Asia. Apa nama kunonya?",
            "Founded in 1817, Bogor Botanical Gardens is among Asia's oldest. What was its historical name?",
            new[] { "Sunda Kelapa", "Buitenzorg", "Jayakarta", "Pajajaran" },
            new[] { "Sunda Kelapa", "Buitenzorg", "Jayakarta", "Pajajaran" }, 1,
            "Buitenzorg berarti 'tanpa kekhawatiran' — nama historis kota Bogor yang juga menginspirasi Buitenzorg OS.",
            "Buitenzorg means 'free of care' — Bogor's historic name that inspired Buitenzorg OS."),
        new("Teknologi", "Tech & AI", 2,
            "Dalam arsitektur Buitenzorg OS, bahasa pemrograman apa yang menjalankan kernel ring-0?",
            "In Buitenzorg OS architecture, which programming language powers the ring-0 kernel?",
            new[] { "Java", "Rust", "PHP", "Ruby" },
            new[] { "Java", "Rust", "PHP", "Ruby" }, 1,
            "Kernel Rust memberikan keamanan memori tanpa garbage collector, dipadukan dengan aplikasi C# .NET 10 di ring-3.",
            "A Rust kernel delivers memory safety without GC overhead, paired with managed C# .NET 10 apps in userland."),
        new("Sains", "Science", 2,
            "Berapakah kecepatan cahaya di ruang hampa (dibulatkan ke kilometer per detik)?",
            "What is the speed of light in a vacuum (rounded to kilometers per second)?",
            new[] { "150.000 km/dtk", "299.792 km/dtk", "420.000 km/dtk", "1.080.000 km/dtk" },
            new[] { "150,000 km/s", "299,792 km/s", "420,000 km/s", "1,080,000 km/s" }, 1,
            "Cahaya Matahari menempuh jarak ~149,6 juta km menuju Bumi dalam waktu sekitar 8 menit 20 detik.",
            "Sunlight crosses ~149.6 million km to reach Earth in roughly 8 minutes and 20 seconds."),
        new("Nusantara", "Archipelago", 2,
            "Garis batas biogeografi yang memisahkan fauna Asia (barat) dan Australasia (timur) di Indonesia disebut?",
            "What is the biogeographical boundary dividing Asian and Australasian fauna across Indonesia?",
            new[] { "Garis Khatulistiwa", "Garis Wallace", "Garis Meridian", "Garis Ekuinoks" },
            new[] { "Equator Line", "Wallace Line", "Meridian Line", "Equinox Line" }, 1,
            "Alfred Russel Wallace memetakan batas ini antara Bali–Lombok dan Kalimantan–Sulawesi pada abad ke-19.",
            "Alfred Russel Wallace mapped this boundary between Bali–Lombok and Borneo–Sulawesi in the 19th century."),
        new("Teknologi", "Tech & AI", 3,
            "Algoritma apa yang digunakan dalam pencarian cepat terurut dengan kompleksitas waktu O(log n)?",
            "Which algorithm searches a sorted array in O(log n) worst-case time complexity?",
            new[] { "Bubble Sort", "Linear Scan", "Binary Search", "Depth-First Search" },
            new[] { "Bubble Sort", "Linear Scan", "Binary Search", "Depth-First Search" }, 2,
            "Binary Search membelah ruang pencarian menjadi dua tiap langkah: 1 juta elemen hanya butuh maksimal 20 perbandingan!",
            "Binary Search halves the search space each step: 1 million elements take at most 20 comparisons!"),
        new("Seni & Dunia", "Arts & World", 2,
            "Alat musik tradisional Sunda dari bambu yang diakui UNESCO sebagai Warisan Budaya Takbenda adalah?",
            "Which Sundanese bamboo musical instrument is recognized by UNESCO as Intangible Cultural Heritage?",
            new[] { "Angklung", "Sasando", "Tifa", "Kolintang" },
            new[] { "Angklung", "Sasando", "Tifa", "Kolintang" }, 0,
            "Setiap tabung Angklung bergetar menghasilkan satu nada tertentu sehingga dimainkan secara kolaboratif.",
            "Each bamboo Angklung produces a single resonant pitch, making ensemble performance deeply collaborative."),
        new("Sains", "Science", 3,
            "Unsur kimia apakah yang memiliki nomor atom 79 dan simbol Au dari bahasa Latin 'Aurum'?",
            "Which chemical element has atomic number 79 and symbol Au from Latin 'Aurum'?",
            new[] { "Perak (Ag)", "Tembaga (Cu)", "Emas (Au)", "Platina (Pt)" },
            new[] { "Silver (Ag)", "Copper (Cu)", "Gold (Au)", "Platinum (Pt)" }, 2,
            "Emas bersifat sangat lentur dan tahan korosi sehingga juga dipakai pada konektor mikroelektronika presisi.",
            "Gold is exceptionally malleable and corrosion-resistant, making it prized for precision electronic contacts."),
    };

    internal static string FormatRecap(int players, int[] scores, int rounds, string customTopic, bool en)
    {
        var sb = new StringBuilder();
        sb.AppendLine(en ? "TRIVIAARENAAI — MATCH SCOREBOARD RECAP" : "TRIVIAARENAAI — REKAP SKOR ARENA KUIS");
        sb.AppendLine(new string('=', 50));
        sb.AppendLine($"{(en ? "Players" : "Pemain")}: {players} | {(en ? "Rounds" : "Ronde")}: {rounds} | {(en ? "Custom Topic" : "Topik Kustom")}: {(string.IsNullOrWhiteSpace(customTopic) ? "-" : customTopic)}");
        for (int i = 0; i < players; i++)
            sb.AppendLine($"  P{i + 1}: {scores[i]} pts");
        return sb.ToString();
    }
}
