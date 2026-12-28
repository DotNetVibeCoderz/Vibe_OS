# PerambanServo — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```bash
bz install perambanservo
run perambanservo
```

### Navigasi & Halaman Bawaan (`servo://`)
- **Bilah Tab & Chrome**: Klik `+` untuk membuka tab baru, klik tab untuk berpindah, klik `<-` / `->` / `R` untuk riwayat & muat ulang, klik `DevTools` untuk membuka/menutup **DevTools Inspector** (menampilkan jumlah simpul DOM, patch JS, waktu frame, dan log konsol Boa ES2025).
- **5 Halaman Pameran Bawaan** (juga tersedia di bilah markah):
  1. `servo://beranda` — Portal utama CSS Grid bento & emblem kompas SVG.
  2. `servo://css-grid` — Uji langsung **CSS Grid 2D**, **Flexbox**, `:nth-child()`, gradien, dan selektor CSS4 **`:has(.active-tag)`**.
  3. `servo://js-lab` — Eksekusi live `<script>` **JavaScript ES2025** di Boa VM (`Fibonacci(20) = 6765`, saringan 25 bilangan prima `<= 100`, `JSON.stringify`, mutasi DOM & konsol).
  4. `servo://svg-vello` — Galeri vektor **SVG** (*Borobudur Stupa*, grafik batang, emblem orbital) dirender oleh `usvg` + `vello_cpu`.
  5. `servo://acid` — Matriks komparasi standar web modern vs NetSurf.
- **Situs Web Live**: Buka URL `https://...`, `http://...`, atau `file:///disk/...` melalui argumen `--url`.
- **Pintasan Papan Ketik**: Panah `Atas`/`Bawah` & `PgUp`/`PgDn` untuk menggulir, `T` (tema Gelap/Terang), `L` (bahasa ID/EN), `D` (DevTools).

---

## English

### Install & Launch
```bash
bz install perambanservo
run perambanservo --lang en --url servo://js-lab --devtools --theme dark --size 1020 620
```

### Controls & CLI Options
- **Built-in Showcase URLs**: `servo://beranda`, `servo://css-grid`, `servo://js-lab`, `servo://svg-vello`, `servo://acid`.
- **Live Web & Local Files**: Pass `--url https://example.com` or `--url file:///disk/page.html`.
- **Keyboard Shortcuts**: `Up`/`Down`/`PgUp`/`PgDn` scroll, `T` toggle Dark/Light theme, `L` toggle EN/ID language, `D` toggle DevTools Inspector.
- **CLI Flags**: `--url <URL>`, `--lang id|en`, `--theme dark|light`, `--devtools`, `--size W H`, `--selftest`.
