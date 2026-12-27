// Every sentence of the installer, in Indonesian and English.

using Buitenzorg.App;

namespace MTanam;

public static class Words
{
    public static bool English;
    static string T(string id, string en) => English ? en : id;
    static string Size(long bytes) => Disks.SizeText(bytes, English ? '.' : ',');

    // ---- partitions
    public static string Free => T("kosong", "free");
    public static string Partition => T("Partisi", "Partition");
    public static string Reserved => T("Cadangan", "Reserved");
    public static string Recovery => T("Pemulihan", "Recovery");
    public static string Extended => T("Perluasan", "Extended");

    // ---- why not
    public static string TooSmall(long need) => T("Tempatnya kurang: Buitenzorg butuh " + Size(need) + ".", "Not enough room: Buitenzorg needs " + Size(need) + ".");
    public static string NoRoom(long need) => T(
        "Tidak ada ruang kosong " + Size(need) + ". Kecilkan partisi dari sistem yang ada (di Windows: Manajemen Disk), lalu kembali ke sini.",
        "There is no free space of " + Size(need) + ". Shrink a partition from the system that is there (in Windows: Disk Management), then come back.");
    public static string FourOnly => T("Tabel disk ini (MBR) hanya muat empat partisi, dan sudah penuh. Hapus satu, atau pakai seluruh disk.", "This disk's table (MBR) holds four partitions and is full. Delete one, or use the whole disk.");
    public static string Running => T("Buitenzorg sedang berjalan dari partisi ini.", "Buitenzorg is running from this partition.");
    public static string ExtendedFirst => T("Hapus dulu partisi di dalamnya.", "Delete the partitions inside it first.");
    public static string NoTarget => T("Pilih tempat untuk Buitenzorg: ketuk ruang kosong atau satu partisi di gambar disk.", "Choose a place for Buitenzorg: tap free space or a partition in the picture of the disk.");
    public static string NeedsBios => T("Komputer ini memakai BIOS dan disknya GPT: perlu partisi kecil \"Boot BIOS\". Pasang Buitenzorg ke ruang kosong, partisi itu dibuat sekaligus.", "This computer has a BIOS and the disk is GPT: it needs a small partition \"Boot BIOS\". Put Buitenzorg into free space and it is made along with it.");
    public static string NoDisk => T("Tidak ada disk yang bisa dipakai. Pemasang mengenal disk SATA (AHCI), NVMe, IDE, dan virtio; di pengaturan BIOS, ubah mode RAID/RST ke AHCI.", "There is no disk to install to. The installer knows SATA (AHCI), NVMe, IDE and virtio disks; in the BIOS settings change RAID/RST mode to AHCI.");

    // ---- what happens
    public static string Erases(string disk, string what) => what.Length > 0
        ? T("Menghapus semua isi " + disk + ", termasuk " + what, "Erases everything on " + disk + ", including " + what)
        : T("Menghapus semua isi " + disk, "Erases everything on " + disk);
    public static string EmptyDisk(string disk) => T("Menyiapkan disk kosong " + disk, "Prepares the empty disk " + disk);
    public static string Deletes(string name, long size) => T("Menghapus " + name + " (" + Size(size) + ") dan semua berkas di dalamnya", "Deletes " + name + " (" + Size(size) + ") and every file on it");
    public static string Formats(string name, long size) => T("Mengosongkan " + name + " (" + Size(size) + ")", "Empties " + name + " (" + Size(size) + ")");
    public static string Makes(string name, long size) => T("Membuat partisi " + name + " (" + Size(size) + ")", "Makes the partition " + name + " (" + Size(size) + ")");
    public static string Installs(long size, string disk) => T("Memasang Buitenzorg OS di partisi " + Size(size) + " pada " + disk, "Installs Buitenzorg OS on a partition of " + Size(size) + " on " + disk);
    public static string Keeps(string what) => T(what + " tetap ada dan muncul di menu boot", what + " stays and is in the boot menu");

    // ---- the journey
    public static string[] Steps => English ? new[] { "Language", "Disk", "Account", "Review", "Install" } : new[] { "Bahasa", "Disk", "Akun", "Periksa", "Pasang" };
    public static string Next => T("Lanjut", "Continue");
    public static string Back => T("Kembali", "Back");
    public static string Try => T("Coba dulu tanpa memasang", "Try it first, without installing");

    public static string Welcome => T("Selamat datang\ndi Buitenzorg", "Welcome\nto Buitenzorg");
    public static string WelcomeText => T(
        "Pemasangan butuh beberapa menit. Sampai Anda menekan Pasang di langkah keempat, tidak ada yang berubah di komputer ini.",
        "Installing takes a few minutes. Until you press Install in the fourth step, nothing on this computer changes.");

    public static string DiskTitle => T("Di mana Buitenzorg akan tinggal?", "Where will Buitenzorg live?");
    public static string WhichDisk => T("Disk", "Disk");
    public static string Beside(string os) => os.Length > 0 ? T("Berdampingan dengan " + os, "Beside " + os) : T("Di ruang kosong", "In the free space");
    public static string BesideText(long size) => T("Memakai ruang kosong " + Size(size) + ". Yang lain tidak disentuh; saat komputer menyala Anda memilih sistemnya.", "Uses the free " + Size(size) + ". Nothing else is touched; you choose the system when the computer starts.");
    public static string Whole => T("Pakai seluruh disk", "Use the whole disk");
    public static string WholeText(string what) => what.Length > 0
        ? T(what + " dan semua berkas di disk ini dihapus.", what + " and every file on this disk are erased.")
        : T("Semua yang ada di disk ini dihapus.", "Everything on this disk is erased.");
    public static string WholeEmpty => T("Disk ini kosong.", "This disk is empty.");
    public static string ByHand => T("Atur sendiri", "Arrange it myself");
    public static string ByHandText => T("Buat, hapus, atau kosongkan partisi, lalu pilih tempatnya.", "Make, delete or empty partitions, then choose the place.");
    public static string AsItWillBe => T("Disk sesudah dipasang", "The disk afterwards");
    public static string AsItIs => T("Disk sekarang", "The disk now");
    public static string InstallHere => T("Pasang di sini", "Install here");
    public static string InstallInstead => T("Ganti dengan Buitenzorg", "Replace with Buitenzorg");
    public static string NewData => T("Buat partisi data", "Make a data partition");
    public static string Delete => T("Hapus", "Delete");
    public static string Empty => T("Kosongkan", "Empty it");
    public static string KeepContents => T("Jangan kosongkan", "Do not empty it");
    public static string Undo => T("Batalkan semua perubahan", "Undo all changes");
    public static string SizeOf => T("Ukuran", "Size");
    public static string DataName => T("Data", "Data");

    public static string AccountTitle => T("Buat akun Anda", "Make your account");
    public static string AccountText => T("Akun ini pengelola komputer: dipakai saat masuk dari jauh dan saat mengubah pengguna.", "This account administers the computer: for signing in from afar and for changing users.");
    public static string UserName => T("Nama akun", "Account name");
    public static string UserHint => T("huruf kecil dan angka, misalnya melati", "small letters and digits, for example melati");
    public static string Password => T("Kata sandi", "Password");
    public static string Again => T("Ulangi kata sandi", "Password again");
    public static string Zone => T("Zona waktu", "Time zone");
    public static string ThemeLabel => T("Tema desktop", "Desktop theme");
    public static string BadUser => T("Nama akun: 1-16 huruf kecil atau angka, diawali huruf.", "Account name: 1-16 small letters or digits, beginning with a letter.");
    public static string BadPassword => T("Kata sandi sedikitnya 4 huruf.", "The password needs at least 4 characters.");
    public static string NotSame => T("Kedua kata sandi belum sama.", "The two passwords are not the same yet.");

    public static (string Key, string Label)[] Themes => new[]
    {
        ("kebun", T("Kebun Bogor (bawaan)", "Kebun Bogor (default)")),
        ("dark", T("Malam (gelap)", "Dark")),
        ("light", T("Terang", "Light")),
        ("sun", T("Matahari (hangat)", "Sun (warm)")),
        ("clean", T("Bersih (minimalis)", "Clean (minimal)")),
        ("bento", T("Bento (kartu)", "Bento (cards)")),
        ("material", T("Material", "Material")),
        ("beos", T("BeOS (klasik)", "BeOS (classic)")),
    };

    public static string FirmwareBadge(bool uefi) => uefi
        ? T("Mode UEFI · Multi-boot didukung", "UEFI mode · Multi-boot supported")
        : T("Mode BIOS · Multi-boot didukung", "BIOS mode · Multi-boot supported");
    public static string DetectedOs(string list) => T("Sistem terdeteksi: " + list, "Detected systems: " + list);

    public static string ReviewTitle => T("Periksa sekali lagi", "Look once more");
    public static string ReviewText(bool lost) => lost
        ? T("Yang bertanda merah tidak bisa dikembalikan.", "What is marked red cannot be brought back.")
        : T("Tidak ada berkas yang hilang.", "No file is lost.");
    public static string AccountLine(string user, string zone) => T("Akun " + user + ", zona waktu " + zone, "Account " + user + ", time zone " + zone);
    public static string ThemeLine(string label) => T("Tema desktop: " + label, "Desktop theme: " + label);
    public static string LoaderOption => T("Pasang pemuat boot (Limine multi-boot)", "Install boot loader (Limine multi-boot)");
    public static string LoaderHint => T("Disarankan agar komputer langsung menampilkan Buitenzorg dan OS lain saat menyala.", "Recommended so your computer shows Buitenzorg and other operating systems at startup.");
    public static string Go(bool lost) => lost ? T("Hapus dan pasang", "Erase and install") : T("Pasang", "Install");
    public static string PauseSlides => T("Jeda", "Pause");
    public static string PlaySlides => T("Lanjut", "Play");

    public static string Doing(string step) => step switch
    {
        "partisi" => T("Menyiapkan partisi", "Preparing the partitions"),
        "format" => T("Menyiapkan sistem berkas", "Making the file system"),
        "salin" => T("Menyalin sistem", "Copying the system"),
        "atur" => T("Menyimpan akun dan pengaturan", "Saving the account and settings"),
        "boot" => T("Memasang pemuat boot", "Installing the boot loader"),
        "periksa" => T("Memeriksa hasilnya", "Checking the result"),
        _ => T("Bersiap", "Getting ready"),
    };

    public static string DoneTitle => T("Buitenzorg siap", "Buitenzorg is ready");
    public static string DoneText => T("Cabut stik atau CD pemasangnya, lalu mulai ulang. Buitenzorg menyala dari disk.", "Take out the stick or CD, then restart. Buitenzorg starts from the disk.");
    public static string Restart => T("Mulai ulang", "Restart");
    public static string StayLive => T("Tetap di sini", "Stay here");
    public static string FailTitle => T("Pemasangan berhenti", "The installation stopped");
    public static string FailText => T("Disk mungkin sudah berubah sebagian. Kembali untuk memilih tempat lain atau mencoba lagi.", "The disk may be partly changed. Go back to choose another place or to try again.");
    public static string ToDisks => T("Kembali ke pilihan disk", "Back to the disks");

    /// <summary>The pictures shown while it installs: (picture, title, sentence).</summary>
    public static (string Picture, string Title, string Text)[] Slides => new[]
    {
        ("JENDELA", T("Desktop yang ikut selera", "A desktop to your taste"), T("Sebelas tema, empat ruang kerja, jendela yang menata diri, dan wallpaper yang bisa Anda minta lewat kata-kata.", "Eleven themes, four workspaces, windows that arrange themselves, and a wallpaper you can ask for in words.")),
        ("LAYAR", T("Menjelajah dengan Peramban", "Set sail with the browser"), T("Peramban bawaan yang ringan, dengan tab, penanda, dan unduhan. Aksara Arab, Jepang, dan Nusantara tampil benar.", "A light browser with tabs, bookmarks and downloads. Arabic, Japanese and the scripts of the archipelago read as they should.")),
        ("KUNANG", T("Kecerdasan yang tinggal di rumah", "Intelligence that stays home"), T("Model bahasa dan gambar berjalan di komputer ini. Yang Anda tulis tidak ke mana-mana.", "Language and picture models run on this computer. What you write goes nowhere.")),
        ("TENUN", T("Banyak bahasa, satu tenunan", "Many languages, one cloth"), T("C#, JavaScript, TypeScript, Python, C, Zig, Rust, dan Blood, dengan Studio, terminal, dan debugger.", "C#, JavaScript, TypeScript, Python, C, Zig, Rust and Blood, with Studio, a terminal and a debugger.")),
        ("KARYA", T("Aplikasi siap pakai sejak hari pertama", "Production apps ready from day one"), T("Kalkulator ilmiah, Jam Dunia, Catatan Markdown, Editor Gambar 16 filter, pemutar Musik & Video, pembaca PDF/EPUB, dan 8 game NES bawaan.", "Scientific calculator, World Clock, Markdown Notes, 16-filter Image Studio, Music & Video players, PDF/EPUB reader and 8 built-in NES games.")),
        ("GAMELAN", T("Musik, video, dan gambar", "Music, video and pictures"), T("Pemutar dengan visualisasi spektrum dan equalizer, pemutar video dengan playlist, piano, perekam suara, dan radio dunia.", "Music player with live spectrum visualizers and equalizer, playlist video player, piano, voice recorder and world radio.")),
        ("LAYANG", T("Waktunya bermain", "Time to play"), T("Dari Ular multi-level dan Ranjau multi-ukuran sampai dunia 3D dan 8 kartrid NES orisinal.", "From multi-level Snake and multi-size Minesweeper to 3D worlds and 8 original NES cartridges.")),
        ("KACA", T("Setiap aplikasi di rumah kacanya", "Every app under its own glass"), T("Aplikasi hanya membuka yang Anda izinkan. Yang belum Anda percaya bisa berjalan dalam wadah.", "An app opens only what you allow. One you do not trust yet can run in a container.")),
        ("KOMPAS", T("Hidup berdampingan dengan OS lain", "Side by side with other systems"), T("Menu boot Limine otomatis mendeteksi Windows dan Linux di disk Anda, mendukung BIOS maupun UEFI dari satu media.", "The Limine boot menu automatically detects Windows and Linux on your disks, supporting both BIOS and UEFI from one medium.")),
        ("POHON", T("Dari jam tangan sampai TV", "From a watch to a television"), T("Sistem yang sama untuk PC, tablet, ponsel, TV, dan Raspberry Pi.", "The same system for PCs, tablets, phones, televisions and the Raspberry Pi.")),
    };
}
