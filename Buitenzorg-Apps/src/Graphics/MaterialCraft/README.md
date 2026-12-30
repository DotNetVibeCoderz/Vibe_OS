# MaterialCraft for Buitenzorg OS (`v0.5.1`)

**Perancang material prosedural: sambungkan node, lihat hasilnya di model 3D, lalu ekspor semua petanya, native di Buitenzorg OS.**
Port dari **[storytold/materialcraft](https://github.com/storytold/materialcraft)** (`v0.5.1`, `MIT OR Apache-2.0`). Mesin graf, node, pustaka material, dan pembaca `.sbs`-nya adalah crate asli upstream; antarmukanya ditulis khusus untuk Buitenzorg OS.

![MaterialCraft](docs/screenshot/01-bricks-dark-id.png)

## Fitur Utama
- **30 material siap pakai**: bata, beton, kain, logam, ubin, kayu, kardus, dan lainnya, semuanya graf prosedural yang bisa diubah.
- **Graf node** dengan gambar kecil di setiap kartu: seret kartu, tarik kabel dari titik kanan ke titik kiri, lepas kabel di ujungnya.
- **Pustaka lebih dari 500 node** menurut kategori: pembuat tekstur, derau, filter, dan node dasar.
- **Pratinjau 3D** delapan bentuk dan enam pencahayaan dengan relief dari peta tinggi; putar dengan mouse.
- **Pengolahan di latar belakang**: jendela tetap responsif, node yang selesai langsung muncul, dan perubahan baru menghentikan pengolahan lama.
- **Peta keluaran** warna dasar, normal, kekasaran, logam, tinggi, dan bayangan celah pada 128, 256, 512, atau 1024 piksel.
- **Acak ulang**: satu klik memberi variasi baru dari material yang sama.
- **Berkas**: proyek `.mcraft`, paket `.sbs`, dan `.mcmat` dibuka; semua peta dan gambar 3D diekspor sebagai PNG.
- **Undo/Redo**, penjelajah berkas untuk `/disk/DOCS`, **Ribbon 5 tab** (`craft-bz-ui`), tata letak Ponsel/Tablet/PC/TV, **ID/EN**, tema **Gelap/Terang**.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install materialcraft
run materialcraft
run materialcraft --selftest
```
**Butuh Buitenzorg OS versi 2026-12-30 atau lebih baru.** Paket ini lebih besar dari 16 MiB (batas OS 64 MiB); sistem yang lebih lama menampung seluruh paket di heap kernel dan bisa berhenti karena kernel panic saat memasangnya. Perbarui sistem dulu.

Panduan lengkap: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
# Uji di PC host
cargo run --release --manifest-path src/Graphics/MaterialCraft/Cargo.toml -- --selftest

# Cross-build ELF statis Buitenzorg OS (x86_64)
python src/Graphics/MaterialCraft/scripts/build-buitenzorg.py
```

## Lisensi & Atribusi
- Mesin upstream: `storytold/materialcraft` dan `storytold/craft-libs` (`MIT OR Apache-2.0`). Teks lisensi dan pemberitahuannya ada di `licenses/` (revisi `02bde1c`).
- Pustaka material dan node (`assets/sbs/`) berasal dari upstream. Tekstur `scratched_metal` dan `scratch_damage` (CC0) diperkecil menjadi 1024 piksel supaya paketnya lebih kecil.
- `patches/materialcraft-render` adalah separuh CPU dari crate render upstream, dan `patches/materialcraft-formats` adalah sumber upstream yang membaca pustaka di atas.
- `patches/stacker` adalah pengganti kosong tanpa kode C; tumpukan utas pengolah sudah cukup besar.
- Font antarmuka: `Inter` dan `JetBrains Mono` (`SIL OFL 1.1`).
