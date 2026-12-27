# Referensi Desain & Sistem Merek — Buitenzorg OS

[English](README.md) · **Bahasa Indonesia** · ← Kembali ke [Dokumentasi](../README.id.md)

![Logo Wordmark Buitenzorg OS](logo/buitenzorg-wordmark-dark.svg)

Direktori ini adalah panduan desain visual resmi **Buitenzorg OS** (bahasa desain *Kebun Raya Bogor*) oleh **Gravicode Studios**. Gunakan referensi ini saat merancang aplikasi `Buitenzorg.UI`, dokumentasi, materi pemasaran, presentasi slide, maupun halaman web proyek.

---

## 1. Esensi Merek

- **Nama**: *Buitenzorg* — nama historis **Bogor** (*zonder zorg*, "tanpa cemas").
- **Metafora Visual**: **Presisi Botani**. Teduhnya kanopi hutan hujan dipadukan kejelasan ruang gambar teknik: tinta krem hangat, aksen zamrud daun, sorotan kuning kunyit untuk pencapaian, dan bingkai terstruktur.
- **Empat Prinsip Utama**:
  1. **Tenang & Terbaca**: Tanpa warna neon mencolok atau gradasi bising.
  2. **Kedalaman Double-Bezel**: Panel utama menanam kartu bagian dalam dengan garis pantulan halus `1px` di dalam bingkai kanopi luar.
  3. **Presisi Tabular**: Angka pada jam, kalkulator, pemantau sistem, dan benchmark selalu rata kolom (`tabular-nums` / monospace).
  4. **Bahasa Langsung**: Tombol dan pesan menyebut aksi secara aktif dan jelas (*"Simpan"*, *"Pasang di sini"*, *"Tidak ada berkas yang hilang"*).

---

## 2. Sistem Logo

Seluruh berkas vektor resmi berada di [`logo/`](logo/):

| Aset | Berkas | Kegunaan |
|---|---|---|
| **Mark Utama** | [`logo/buitenzorg-mark.svg`](logo/buitenzorg-mark.svg) | Ikon peluncur, splash boot, avatar media sosial, stiker |
| **Wordmark Gelap** | [`logo/buitenzorg-wordmark-dark.svg`](logo/buitenzorg-wordmark-dark.svg) | Slide gelap, header GitHub mode gelap, spanduk desktop |
| **Wordmark Terang** | [`logo/buitenzorg-wordmark-light.svg`](logo/buitenzorg-wordmark-light.svg) | Dokumen cetak, kertas putih, halaman mode terang |
| **Mark Monokrom** | [`logo/buitenzorg-mono.svg`](logo/buitenzorg-mono.svg) | Cetak satu warna, ukiran, watermark |
| **Favicon** | [`logo/buitenzorg-favicon.svg`](logo/buitenzorg-favicon.svg) | Tab peramban 16–32 px dan lencana kecil |

### Aturan Ruang Kosong & Ukuran Minimum
- **Ruang kosong (*clearspace*)**: Minimal **0,5× tinggi mark** di keempat sisi.
- **Ukuran minimum**: Mark ≥ **24 px** (digital) / **8 mm** (cetak); Wordmark lengkap ≥ **160 px**.
- **Larangan**: Jangan menarik rasio secara tidak proporsional, memutar mark, meletakkan wordmark gelap langsung di atas latar terang tanpa panelnya, atau mengganti warna di luar palet Kebun.

---

## 3. Token Warna

Token siap-pakai tersedia di [`tokens.css`](tokens.css) dan [`tokens.json`](tokens.json) (format standar W3C Design Tokens).

### Kebun Gelap (Tema Bawaan OS)

| Token | Hex | Kontras vs Kanvas | Fungsi |
|---|---|---|---|
| `--bz-bg-night` | `#0B1611` | — | Menu boot, latar layar penuh |
| `--bz-bg-canvas` | `#0E1D17` | 1.0:1 | Latar utama jendela |
| `--bz-bg-canopy` | `#15291F` | — | Bilah sisi, panel navigasi, bingkai bezel luar |
| `--bz-bg-surface` | `#1B3328` | — | Kartu, baris daftar, kolom isian |
| `--bz-bg-surface-2` | `#223F32` | — | Status hover & item aktif |
| `--bz-ink-primary` | `#F3EBD6` | **14.2:1 (AAA)** | Judul dan teks utama |
| `--bz-ink-secondary` | `#C9D8CD` | **10.1:1 (AAA)** | Deskripsi sekunder |
| `--bz-ink-muted` | `#8EA99A` | **5.7:1 (AA)** | Keterangan, stempel waktu |
| `--bz-accent-emerald` | `#5FAE86` | **6.4:1 (AA)** | Tombol utama & aksen aktif |
| `--bz-accent-emerald-bright` | `#7CC4A4` | **8.4:1 (AAA)** | Hover, cincin fokus, indikator progres |
| `--bz-accent-turmeric` | `#F2C25B` | **10.8:1 (AAA)** | Tonggak capaian, lencana, bintang |
| `--bz-status-danger` | `#C8553D` | — | Aksi destruktif (hapus berkas/partisi) |

### Kebun Terang (*Kertas Kebun*)
Kanvas `#F7F4EC`, Kanopi `#EDE7D8`, Permukaan `#FFFFFF`, Tinta Utama `#14261C` (**14.8:1 AAA**), Aksen Zamrud `#266B4C`, Kunyit `#B97D10`, Merah Bata `#B8422B`.

---

## 4. Skala Tipografi

- **Display / Judul**: **Josefin Sans** (`assets/fonts/JosefinSans.ttf`) — bobot 600–700, tracking `+0.04em`.
- **UI & Isi**: **Plus Jakarta Sans** (cadangan `Inter` / sans sistem) — 15 px, line-height `1.55`.
- **Kode & Angka**: **JetBrains Mono** — selalu aktifkan `tabular-nums` pada angka yang berubah real-time.

---

## 5. Grid, Spasi, Ikon & Gerak

- **Grid Spasi**: Kelipatan **4 px** (`4, 8, 12, 16, 20, 24, 32, 48, 64`).
- **Radius Sudut**: `6 px` tombol/input, `10 px` jendela/kartu, `14–20 px` bingkai Double-Bezel, `22%` squircle untuk ikon aplikasi.
- **Ikon Aplikasi**: Kanvas master `128×128 px` (tampil `44×44 px` di desktop, `24×24 px` di menu Mulai). Jaga siluet inti di dalam area aman `88×88 px` menggunakan [`templates/app-icon-template.svg`](templates/app-icon-template.svg).
- **Kurva Animasi**: `cubic-bezier(0.32, 0.72, 0, 1)` — `140 ms` respons mikro, `260 ms` transisi panel, `520–900 ms` transisi slide pemasang.

---

## 6. Template Siap Pakai

| Template | Berkas | Fitur |
|---|---|---|
| **Dek Slide Presentasi** | [`templates/slide-deck-template.html`](templates/slide-deck-template.html) | Slide 16:9 interaktif dengan navigasi panah (`←`/`→`), sakelar tema Gelap/Terang, Cover, Agenda, Grid Fitur, Grafik Benchmark, Arsitektur, Penutup, serta siap cetak PDF 16:9. |
| **Dokumen Teknis (HTML/PDF)** | [`templates/document-template.html`](templates/document-template.html) | Template proposal/spesifikasi A4 siap cetak dengan kop merek, tabel metrik, kotak catatan, dan `@page` CSS. |
| **Dokumen Teknis (Markdown)** | [`templates/document-template.md`](templates/document-template.md) | Struktur baku dokumen RFC, rilis, dan spesifikasi di `docs/`. |
| **Template Master Ikon** | [`templates/app-icon-template.svg`](templates/app-icon-template.svg) | Grid squircle 128×128 dengan garis bantu area aman. |
