# Avalonia di Buitenzorg OS

Buitenzorg menjalankan **aplikasi Avalonia 11 yang asli**: paket NuGet
(`Avalonia`, `Avalonia.Headless`, `Avalonia.Skia`, `Avalonia.Themes.Fluent`,
versi 11.3.2) tanpa diubah, di atas RustCLR. Tema Fluent, layout, styling,
teks (di-shape oleh HarfBuzzSharp) dan render (Avalonia.Skia) berjalan seperti
di Windows atau Linux; hanya platform di bawahnya yang milik Buitenzorg.

![Aplikasi Avalonia 11 di RustCLR](img/avalonia-demo.png)

![Aplikasi yang sama langsung di desktop Buitenzorg (QEMU x86)](img/avalonia-desktop.png)

## Susunannya

| Bagian | Di PC (.NET) | Di Buitenzorg (RustCLR) |
| --- | --- | --- |
| Avalonia.Base / Controls / Themes.Fluent / Headless / Skia | assembly NuGet | assembly yang sama, di `/disk/AVALONIA` |
| SkiaSharp | libSkiaSharp | RustBCL.Skia (tiny-skia, pipeline raster Skia dalam Rust) |
| HarfBuzzSharp | libHarfBuzzSharp | HarfBuzzSharp milik RustBCL (cmap, advance, pasangan `kern`) |
| Platform | Avalonia.Headless | Avalonia.Headless + **Buitenzorg.Avalonia** |

`Buitenzorg.Avalonia` (`/disk/BZAVALON.DLL`) adalah perekat platformnya. Ia
merender jendela Avalonia ke framebuffer headless dan menampilkan setiap
frame baru di jendela Buitenzorg, serta mengalirkan event jendela itu kembali:
gerak / tekan / lepas pointer, roda, tombol (Enter, Tab, Backspace, Esc, panah,
Home/End, PageUp/PageDown, F1-F12, Ctrl+huruf), teks ketikan, ubah ukuran dan
tutup. Frame dikirim hanya bila Avalonia benar-benar menggambar yang baru,
jadi jendela yang diam tidak terus menyusun ulang desktop.

FAT di `/disk` memakai nama 8.3 dan semua assembly Avalonia diawali delapan
huruf yang sama, jadi assembly disimpan dengan nama tetap (`AVBASE.DLL`,
`AVCONTRL.DLL`, `AVFLUENT.DLL`, ...) dan `/disk/ASMMAP.TXT` memetakan nama
assembly ke berkas; clrhost membacanya saat memuat referensi. Lisensi MIT
Avalonia ada di `/disk/AVALONIA/LICENSE.TXT`.

## Menulis aplikasi

UI lewat kode (tanpa berkas `.axaml`), dengan `ProjectReference` ke
`userland/clr-apps/Buitenzorg.Avalonia` yang membawa paket-paketnya:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Buitenzorg.Avalonia;

public sealed class App : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }
}

public static class Program
{
    public static int Main(string[] args)
    {
        AppBuilder.Configure<App>().UseBuitenzorg().SetupWithoutStarting();
        return BuitenzorgHost.Run(new MainWindow());   // sampai jendela ditutup
    }
}
```

`BuitenzorgHost.Run` membuka jendela Buitenzorg seukuran jendela Avalonia
(`Width`/`Height`) dan berulang sampai jendela ditutup. Pada boot self-test
(sesi non-interaktif) ia merender satu frame lalu kembali.

**Pengujian.** `BuitenzorgHost.Attach(window)` memberi host tanpa jendela OS
yang metode inputnya menggerakkan kontrol sungguhan: `Click(control)`,
`Click(x, y)`, `PointerDown/Move/Up`, `Wheel`, `Key(char)`, `Type(string)`,
`Resize`, `Render()`, `PixelAt(x, y)`. Self-test yang sama berjalan di .NET
(`dotnet App.dll --selftest`), di `rustnet run App.dll -- --selftest` pada PC,
dan di perangkat.

**Template.** Buitenzorg Studio: *C# -> Avalonia: daftar belanja*
(`cs-avalonia`, dibangun build server, yang menambahkan paket Avalonia bila
sumbernya menyebut Avalonia). MagicAppGen: `managed-avalonia`
(`MagicAppGen --scaffold managed-avalonia DIR Nama`).

**Contoh.** `run mavalon` (Managed Apps -> *Avalonia*): daftar tugas,
penghitung, kotak centang, slider yang menggerakkan progress bar, ComboBox
(drop-down-nya popup) dan tooltip, dengan self-test 18 cek
(`MILESTONE: AVALONIA OK`); `--snap BERKAS --popup` menyimpan frame dengan
drop-down terbuka.

![Drop-down ComboBox Avalonia di perangkat (QEMU x86)](img/avalonia-popup.png)

## Yang perlu dibenahi di runtime

Menjalankan Avalonia tanpa diubah menemukan sederet bug RustCLR yang akan
mengenai pustaka .NET besar mana pun; semuanya diperbaiki di RustCLR
(Vibe_Runtime) dengan cek Conformance (`AvaloniaChecks.cs`): overload di
assembly yang sedang dimuat, slot vtable untuk override `M(T)` di samping
`M(Box<T>)`, antarmuka generik yang diimplementasikan dua kali, cast ke
antarmuka generik dari kelas dasar, nilai nol struct generik / struct
bersarang / static struct, `throw;` setelah `lock` di dalam `catch`, memori
mentah (`Unsafe.Read/WriteUnaligned`, akses struct lewat pointer,
`Marshal.Copy`), `Clear` di dalam clip, dan celah BCL (`IConvertible`,
thread data slot, `FileStream`, `ArraySegment<T>`, `DictionaryEntry`, ...).

## Batasan (jujur)

- Popup (drop-down ComboBox, menu, flyout, tooltip) digambar di **overlay
  layer** jendela, jadi tidak bisa melewati tepi jendela. `UseBuitenzorg()`
  memasang `Popup.ShouldUseOverlayLayer` untuk semua popup lewat style
  aplikasi; popup yang mengatur properti itu sendiri memakai nilainya
  sendiri, dan jendela popup terpisah tidak ditampilkan.
- Satu jendela tingkat atas per `BuitenzorgHost`; belum ada IME, clipboard,
  drag-and-drop atau dialog berkas.
- Diinterpretasi dan boros memori: self-test contoh butuh ~90 detik di
  emulasi TCG QEMU dengan puncak ~500 MB heap managed, jadi beri perangkat
  RAM 1 GB. Jaga tampilan tetap sederhana.
- TextBox yang fokus mengedipkan caret, jadi frame dikirim dua kali sedetik.
- HarfBuzzSharp hanya untuk aksara sederhana (Latin, Yunani, Sirilik, ...):
  tanpa GSUB/GPOS (penyambungan Arab, Indik, posisi tanda).
