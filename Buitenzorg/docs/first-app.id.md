# Membuat App Pertama

App Buitenzorg ditulis dalam **C#** dan dikompilasi ke ELF native ring-3 dengan
**bflat** (`--stdlib:zero`). Sebuah app menggambar UI-nya sendiri memakai library
bawaan dan mem-blit hasilnya ke sebuah window lewat satu syscall — model
compositor ala WPF/Avalonia. Panduan ini menunjukkan dua jalur — **scaffold via
SDK** (paling cepat memulai) dan **menambah app ke image** (cara suite bawaan
dibangun) — lalu **katalog contoh** memakai library bawaan.

Prasyarat: Anda sudah bisa build & boot OS (lihat [Getting Started](getting-started.id.md)).

[English](first-app.md) · **Bahasa Indonesia** · ← [Indeks dokumentasi](README.id.md)

---

## Jalur A — Scaffold dengan SDK `bz`

```powershell
dotnet run --project sdk\bz -- new console-csharp my-app
dotnet run --project my-app                    # jalan di PC, dengan data sistem contoh
dotnet run --project sdk\bz -- pack my-app      # -> my-app.bzpkg, sebuah pemasang
```

Salin `my-app.bzpkg` ke perangkat (stik USB, unduhan, `bz deploy my-app`) lalu buka
di **Berkas**: Pemasang menampilkan isinya dan memasangnya. Aplikasinya ada di
**Start > Terpasang**, dan dihapus dari sana juga. Lihat [Paket](packages.id.md).

Caranya sama untuk semua bahasa: `console-csharp`, `utilities-csharp`,
`game-csharp` (.NET), `js-app`, `ts-app`, `python-app`, `web-app`, dan
`desktop-` atau `console-` dengan `c`, `zig`, atau `rust`. `bz help` menampilkan
semuanya.

## Jalur B — Menambah app native ke image OS

Semua app bawaan (kalkulator, 2048, jam, piano, store) memakai pola ini. App ada
di `userland/hello-csharp/*.cs` dan ditautkan dengan library bawaan.

### 1. Tulis app-nya — `userland/hello-csharp/myapp.cs`

```csharp
using System;
using Buitenzorg.Drawing;
using Buitenzorg.UI;

class MyApp
{
    static void Main()
    {
        Console.WriteLine("MyApp: memulai...");         // → serial log
        Font font = Font.Default();
        UIHost host = new UIHost("MyApp", 300, 200);     // buat window 300x200

        StackPanel root = new StackPanel();
        root.Padding = 12; root.Spacing = 8;
        root.Background = new Color(0xFF1C2028);

        root.Add(new TextBlock("HALO DUNIA", font));
        Button b = new Button("KLIK", font); b.Width = 120; b.Height = 30;
        root.Add(b);

        host.Root = root;
        host.Layout();                                   // hitung tata letak
        host.Render(new Color(0xFF141820));              // gambar ke Bitmap
        host.Present();                                  // blit ke window

        Console.WriteLine("MILESTONE: MYAPP OK");        // marker (opsional)
    }
}
```

### 2. Daftarkan di build & di kernel

- **`scripts/build-hello-csharp.ps1`** (dan `.sh`): tambahkan program ke daftar,
  mis. `@{src=@("myapp.cs","bzui.cs","bzgfx.cs"); elf="myapp.elf"}`.
- **`kernel/bzimage/build.rs`**: tambahkan `("myapp.elf","myapp.elf")` agar ELF
  ter-embed di image.
- **`kernel/bzkernel/src/app.rs`** (`app_file`): petakan nama → file 8.3, mis.
  `"myapp" => Some("MYAPP.ELF")` (nama ≤ 8 karakter, huruf besar).

### 3. Jalankan

- Dari shell OS setelah boot: `run myapp`
- Atau panggil `app::run_named("myapp")` di sebuah demo `kernel_main` agar jalan
  saat boot (dan marker `MILESTONE:`-nya bisa dicek smoke test).

Build ulang + boot: `scripts\build-hello-csharp.ps1`, lalu
`cargo run --release -p bzimage -- --run`.

## Library bawaan

Tautkan file `.cs` library yang relevan saat build (lihat langkah 2 di atas).

### `Buitenzorg.Drawing` (`bzgfx.cs`) — grafik 2D

Renderer software sisi-klien (gaya System.Drawing). `Bitmap` (buffer ARGB) +
`Graphics`: `FillRectangle` / `FillRoundedRectangle` (sudut anti-alias),
`FillRoundedGradientV`, `DrawShadow` (drop shadow), `DrawLine` (tebal),
`DrawCircle` / `FillCircleAA`, `FillEllipse`, `FillPolygon`, `FillGradientV/H`,
`DrawImage` / `DrawImageScaled`, transform 2D (`Matrix`, `RotateTransform` +
`SinFx` / `CosFx`), `GraphicsPath`, clipping (`SetClip`), `FillHatch`, BMP 24-bit
(`Bmp.Save/Load`), JPEG baseline (`Jpeg.Load`), dan `Font` 8×8 (`DrawString`,
`DrawChars`, `MeasureString`).

```csharp
Bitmap bmp = new Bitmap(200, 120);
Graphics g = new Graphics(bmp);
g.FillGradientV(0, 0, 200, 120, Color.FromRgb(40,60,90), Color.FromRgb(10,15,25));
g.FillRoundedGradientV(20, 20, 120, 40, 8, Color.FromRgb(96,150,220), Color.FromRgb(48,88,150));
g.DrawString(Font.Default(), "HALO", Color.White, 30, 30);
```

### `Buitenzorg.UI` (`bzui.cs`) — toolkit retained-mode (butuh `bzgfx.cs`)

Visual tree `UIElement` + pass layout `Measure/Arrange`. Layout: `StackPanel`,
`Grid` (fixed/star), `Canvas`, `Border`. Kontrol: `TextBlock`, `Button`,
`CheckBox`, `ProgressBar`, `Slider`, `RadioButton` (+`RadioGroup`), `ListBox`,
`TextBox`, `Menu`, `ComboBox`, `TabControl`, `TreeView`, `ScrollViewer`,
`DataGrid`. `UIHost` adalah compositor: `Layout()` / `Render()` / `Present()` +
`Mouse(x,y,down)` untuk routing event (hover/klik/drag) & popup.

```csharp
Grid grid = new Grid();
grid.AddColumn(-1); grid.AddColumn(-1);   // dua kolom "star"
grid.AddRow(-1);
Button b = new Button("OK", font); b.GridRow = 0; b.GridCol = 0;
grid.Add(b);
```

> **Klik tombol** tidak punya event. `Button` mengekspos `int Clicks` (naik tiap
> klik) dan `int Tag`; reaksi dengan memanggil `host.Mouse(...)` lalu cek apakah
> `Clicks` bertambah. Lihat `calc.cs` untuk pola lengkapnya.

### `Buitenzorg.Audio` (`bzaudio.cs`) — audio (butuh driver AC'97 di kernel)

`Mixer`: `GetInfo`, `SetVolume(0..100)`, `Mute`, `Beep(freqHz, ms)`,
`Play(short[] pcm, count)`. `Tone.Square(...)` membangkitkan gelombang.

```csharp
Mixer.SetVolume(70);
Mixer.Beep(440, 200);           // A4 selama 200 ms
```

### `Buitenzorg.Bcl` (`bzbcl.cs`) — koleksi / teks / encoding gaya .NET

`BzList<T>`, `BzStack<T>`, `BzQueue<T>`, `BzIntMap<V>`, `BzStrMap<V>`,
`BzIntSet`, `BzRefList<T>`, `BzSort`, operator gaya LINQ
(`Where/Select/Sum/Count/Any/All/Max/Min/First/Last/Take/Skip/...`),
`BzStringBuilder`, `BzMath`, `BzRandom`, `BzConvert`, `BzStr`, `BzHex`,
`BzBitConverter`, `BzBase64`.

### `Buitenzorg.Bcl` bagian 2 (`bzbcl2.cs`) — namespace .NET lainnya

Tambahkan **`bzbcl.cs` dan `bzbcl2.cs`** ke daftar sumber app untuk memakai ini.

| Namespace .NET | Tipe | Contoh |
|---|---|---|
| `System.IO` | `BzPath`, `BzFile`, `BzDir`, `BzMemoryStream` | `BzFile.ReadAllChars("/disk/A.TXT", 4096, out t)` · `BzFile.WriteAllChars("/ram/N.TXT", t, n)` |
| `System.Text` | `BzEncoding` | `BzEncoding.Utf8GetBytes(chars, n, bytes)` |
| `System.Text.RegularExpressions` | `BzRegex` | `new BzRegex("^[0-9]+$").IsMatch("123")` |
| `System.Globalization` | `BzCulture`, `BzDateTime` | `BzCulture.FormatGrouped(1234567, buf)` · `BzDateTime.Now()` |
| `System.Diagnostics` | `BzStopwatch`, `BzProcess`, `BzDebug` | `BzProcess.GetProcesses(64)` · `BzProcess.Kill(pid)` |
| `System.Management` | `BzSystemInfo` | `BzSystemInfo.Query().UptimeSeconds` |
| `System.Net(.Sockets)` | `BzIPAddress`, `BzSocket`, `BzNetInfo` | `sock.SendTo(ip, 7000, "halo")` (UDP, loopback) |
| `System.Net.Http` | `BzHttp` | `BzHttp.BuildGet(host, path, buf)` — *lapisan pesan saja, TCP belum ada* |
| `System.Threading.Tasks` | `BzTask`, `BzMutex` | `BzTask.Run(&Worker, arg)` — body-nya **function pointer**, bukan delegate |
| `System.Timers` | `BzTimer` | `timer.Start(); if (timer.Poll()) { ... }` (di-poll dari loop app) |
| `GC` | `BzGC` | `BzGC.Collect()` · `BzGC.CollectionCount()` · `BzGC.LiveBytes()` (kolektor mark-sweep; dilewati selama thread lain berjalan) |
| `Pkg` | `BzPkg` | `BzPkg.List(32)` · `BzPkg.Install(pkg)` |

Pemakaian nyata ada di suite app: `clock.cs` (BzDateTime),
`taskmgr.cs` / `widget.cs` (BzProcess/BzSystemInfo), `store.cs` (BzPkg),
`filemgr.cs` (BzDir), `imgview.cs` / `editor.cs` (BzFile/BzPath).

## Ide contoh app (semua bisa dibuat sekarang)

| App | Library utama | Pola |
|---|---|---|
| **Kalkulator** | UI (Grid + Button) | `calc.cs` — dispatch klik via `Button.Tag` ke engine |
| **Game (2048 / Snake / puzzle)** | Drawing + UI | papan `UIElement` custom + logika di value-array |
| **Jam** | Drawing (Matrix/AA) | jarum via `SinFx/CosFx`, digital via `DrawChars` |
| **Piano / musik** | UI + Audio | tuts → `Mixer.Beep(freq)` |
| **App Store** | UI (DataGrid) + syscall PKG | katalog dari `PKG_LIST`, install via `PKG_SET` |
| **Text editor** | UI (`TextBox`/`Menu`) | area teks + menu (butuh input keyboard) |
| **Image viewer** | Drawing + Bcl | `BzFile.ReadAllBytes` → `Bmp.Load`/`Jpeg.Load` + `DrawImageScaled` |
| **Dashboard sistem** | UI + Bcl | `BzSystemInfo`/`BzProcess` → `DataGrid`/`ProgressBar` |

Lihat kode nyata di `userland/hello-csharp/` (`calc.cs`, `game2048.cs`,
`clock.cs`, `piano.cs`, `store.cs`) untuk contoh lengkap.

| | | |
|---|---|---|
| ![Kalkulator](img/desktop-calc.png) | ![Jam](img/desktop-clock.png) | ![2048](img/desktop-2048.png) |
| ![Piano](img/desktop-piano.png) | ![App Store](img/desktop-store.png) | ![Image Viewer](img/desktop-imgview.png) |

## ⚠️ Batasan zerolib (penulis app wajib baca)

App freestanding memakai zerolib, dengan kolektor mark-sweep dan dispatcher
exception di shim startup ([csharp-userland.id.md](csharp-userland.id.md)). Yang **tidak** berfungsi:

- **`static readonly string` yang diisi literal** membuat compiler crash (ILC
  tak bisa menyusun string versi zerolib) → pakai `const string` atau lokal.
- **`new string(...)` / `ToString()` / concat string dinamis** → bangun teks ke
  `char[]` / `stackalloc` lalu `Graphics.DrawChars`.
- **`string == string`** butuh `op_Equality` (tak ada) → banding by-reference
  atau char demi char.
- **Pemeriksaan zerolib sendiri tidak melempar exception**: dereferensi null,
  indeks array di luar batas, pembagian dengan nol, cast gagal, atau store
  array yang salah menghentikan program dengan baris `Unhandled exception: ...`
  alih-alih exception yang bisa ditangkap. `throw` / `try` / `catch` /
  `finally` / `when` / `using` berfungsi.
- **Tidak ada koleksi selama thread lain berjalan**: selama thread dari
  `bz_thread_create` / `BzTask` hidup, heap hanya tumbuh.
- **Tidak ada `System.Func`/`List<T>`/LINQ dari CoreLib** — pakai `bzbcl3.cs`.
- **Variance** interface generik (`IEnumerable<Derived>` sebagai
  `IEnumerable<Base>`) dan default interface method belum didukung.

Yang **berfungsi**: `new`, array nilai (`int[]`, `short[]`), objek heap, generic,
virtual dispatch, `stackalloc`, dan — sejak shim menginisialisasi GC statics
(2026-11-06) — **field `static` referensi, konversi method-group → delegate, dan
lambda** (dengan atau tanpa variabel yang ditangkap); dan — sejak shim
mengimplementasikan pemeriksaan tipe runtime (2026-11-06) — **cast, `is`/`as`,
pattern matching, `switch` tipe, pemanggilan method lewat interface, dan array
berisi referensi** (`object[]`, `Base[]` berisi `Derived`, `IFoo[]`, `string[]`
sebagai `object[]`). `bzbcl3.cs` menambahkan `System.Func/Action/Predicate/
Comparison`, `BzInterlocked`, `BzTimeSpan`, `BzGuid` (v4 acak dari kernel) dan
LINQ atas `BzList<T>` sebagai extension method (`Where`, `Select`, `OrderBy`
stabil + `ThenBy`, `GroupBy`, `Distinct`, `Sum`/`MinBy`/`MaxBy`, `Zip`,
`Aggregate`, ...). Detail lengkap di `CLAUDE.md`.

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin oleh Kang Fadhil.*
