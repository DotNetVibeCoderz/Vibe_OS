# Terminal

*[English](terminal.md)*

Buitenzorg punya satu mesin terminal di kernel. Jendela **Terminal** di desktop,
aplikasi **Konsol**, dan aplikasi apa pun yang memakai `TerminalView` menampilkan
terminal dari mesin itu, jadi sebuah program berperilaku sama di semuanya.

Yang dipahami sama dengan xterm dan Windows Terminal: warna 24-bit, huruf tebal /
miring / bergaris bawah / bergelombang / dicoret, huruf selebar dua sel dan emoji
berwarna, garis kotak dan balok tanpa celah, tautan, layar kedua untuk program
layar penuh, wilayah gulir, laporan mouse, tempel yang aman, keluaran serempak,
dan gambar Sixel. [Spectre.Console](https://spectreconsole.net), PrettyConsole
dan RazorConsole berjalan tanpa diubah.

![Tabel Spectre.Console di Terminal](img/terminal-spectre.png)

## Memakainya

| | |
|---|---|
| Tab baru | `Ctrl+T`, `Ctrl+Shift+T`, tombol `+` |
| Tab berikut / sebelumnya | `Ctrl+Tab` / `Ctrl+Shift+Tab` |
| Tutup tab | `Ctrl+Shift+W`, tombol ×, `exit`, `Ctrl+D` di baris kosong |
| Pilih teks | seret; klik ganda = kata, klik tiga kali = baris; `Shift`+klik memperluas |
| Salin | `Ctrl+C` (kalau ada pilihan), `Ctrl+Shift+C`, `Ctrl+Insert`, klik kanan pada pilihan |
| Tempel | `Ctrl+V`, `Shift+Insert`, klik kanan tanpa pilihan |
| Lihat ke belakang | roda mouse, dua jari, `PageUp` / `PageDown`, `Ctrl+Home` / `Ctrl+End` |
| Ukuran huruf | `Ctrl` `+` / `-` / `0`, `Ctrl`+roda, cubit |
| Buka tautan | `Ctrl`+klik |
| Hentikan program | `Ctrl+C`; tiga kali cepat untuk yang mengabaikannya |
| Pindahkan ke latar | `Ctrl+Z`; lalu `jobs`, `fg`, `kill %1`; `program &` memulainya di sana |

Saat ukuran jendela berubah, teksnya ditata ulang, termasuk riwayatnya: baris
panjang dipotong di tempat yang baru dan tidak ada yang hilang. Program diberi
tahu (`Console.WindowWidth`, `ioctl(TIOCGWINSZ)`).

## Tampilannya

`terminal` menjelaskan dirinya sendiri; tombol setengah bulan di samping tab
berganti skema; Konsol punya panel berisi semuanya (`Ctrl+,`).

```
terminal tema                     daftar skema warna
terminal tema Dracula             pakai satu ('otomatis' mengikuti tema desktop)
terminal warna latar #0B1020      ubah satu warna: hasilnya skema Anda sendiri, "Racikan"
terminal huruf 16                 ukuran huruf
terminal baris 115                tinggi baris dalam persen
terminal jarak 12                 jarak tepi
terminal kursor blok              batang, blok, garis; kedip atau diam
terminal transparan 15            tembus pandang 0 sampai 70 persen
terminal impor /disk/X.JSON       skema Windows Terminal, atau seluruh berkas pengaturannya
terminal awal                     seperti semula
```

![Konsol dan panel skema warnanya](img/terminal-konsol.png)

Bawaan: Kebun, Kebun Siang, Senja, Teratai, Fosfor (buatan kami) serta Campbell,
One Half Dark / Light, Solarized Dark / Light, Tango Dark / Light, Vintage,
Dracula, Gruvbox, Nord. Nilai warna kelompok kedua berasal dari proyeknya
masing-masing, berlisensi MIT kecuali disebut lain: Windows Terminal dari Microsoft
(Campbell, Vintage, dan versinya untuk tiga berikut), Son A. Pham (One Half),
Ethan Schoonover (Solarized), Tango Desktop Project (domain publik), Zeno Rocha
dan kontributor Dracula Theme, Pavel Pertsev (Gruvbox), Sven Greb / Arctic Ice
Studio (Nord).

Pengaturan ada di `/disk/TERMINAL.CFG`, skema Anda di `/disk/THEMES/*.SKM`:

```
name=Laut Malam
background=#0B1020
foreground=#D7E0F0
cursor=#7FD1FF
selection=#24406B
black=#10182C
red=#F2777A
...
bright white=#FFFFFF
```

Emojinya Twemoji (`/disk/FONTS/EMOJI.TTF`, CC BY 4.0).

## Program

**C# (RustCLR).** `System.Console` bekerja seperti di Linux: warna, kursor,
`ReadKey`, `ReadLine`, `CancelKeyPress`, `KeyAvailable`, pengalihan. Contohnya ada
di Pasar, sumbernya di `marketplace/src/`: **Etalase Spectre**, **Etalase
Pretty**, **Etalase Razor**. Di perangkat, `csc` juga bisa membangun proyek
dengan paket-paket ini (`docs/csharp-compiler.md`). `bz new terminal-csharp app-saya`
membuat proyek Spectre.Console yang jalan di PC dan di perangkat.

**C.** `stdin` adalah terminal: `fgets`, `scanf`, `getchar`; `termios.h`
(`tcgetattr` / `tcsetattr`, `cfmakeraw`) untuk tombol satu per satu; `isatty`;
`ioctl(1, TIOCGWINSZ, &ws)` untuk ukurannya.

**Zig.** `bz.readLine(&buf)`, `bz.terminalSize()`.

**Bahasa apa pun.** Syscall 86, `TTY_OP` ([docs/abi.id.md](abi.id.md)).

**Pipa dan berkas.** `sort < nama.txt`, `program | grep x > hasil.txt`,
`X=$(program)`: program seperti ini tidak melihat terminal, dan yang bertanya
(`Console.IsOutputRedirected`, `isatty`) tidak menulis warna.

Program konsol yang dibuka dari menu Mulai tampil di Konsol. Paket menyatakannya
dengan `"type": "console"` di `app.manifest`.

## Terminal di dalam aplikasi

```csharp
using Buitenzorg.App;
using Buitenzorg.UI;

var terminal = Terminal.Open(640, 400)!;       // perlu izin "system"
var view = new TerminalView { Terminal = terminal };
window.Content = view;                         // ukuran, tombol, mouse, sentuh: beres
terminal.Run("ls /disk");
```

`Terminal` juga punya `Text`, `Selection`, `Folder`, `Title`, `Flags`,
`LastStatus`, `Copy()`, `Paste()`; `TerminalStyle` membaca dan mengubah tampilan
terminal. `Dispose` mengakhiri apa pun yang berjalan di dalamnya.

## Batasnya

- Sesi SSH belum punya terminal jenis ini: satu baris sekali
  kirim, tanpa program layar penuh.
- Program bflat (C# native) bisa menulis ke terminal tetapi belum bisa membaca
  darinya.
- Huruf yang bergabung (Arab, aksara India, ligatur) digambar satu per satu;
  teks kanan-ke-kiri tidak dibalik urutannya.
