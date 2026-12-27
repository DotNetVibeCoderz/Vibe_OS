# UnsurKimia — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```sh
bz install unsurkimia
run unsurkimia
```

### Fitur Utama
1. **Tab Tabel Periodik**:
   - Menampilkan 50 unsur kunci IUPAC dengan pewarnaan 9 golongan (Alkali, Alkali Tanah, Logam Transisi, Pasca-Transisi, Metaloid, Nonlogam, Halogen, Gas Mulia, Aktinida).
   - Gunakan tombol saringan (**Semua**, **Nonlogam**, **Alkali**, **Transisi**, **Halogen**, **Gas Mulia**) untuk menyorot keluarga unsur tertentu.
   - Klik ubin unsur mana saja untuk menampilkan **Model Atom Bohr (Skia)** beserta elektron valensi, massa atom, keelektronegatifan, titik leleh/didih (`K` & `°C`), konfigurasi elektron, dan kegunaan sehari-hari.
2. **Tab Massa Molar**:
   - Ketik rumus kimia apa saja termasuk tanda kurung bersarang (mis. `H2O`, `C6H12O6`, `Ca(OH)2`, `Fe2(SO4)3`) atau klik salah satu dari 7 senyawa populer.
   - Lihat **Massa Molar Total (`g/mol`)**, total atom, diagram batang komposisi persentase massa, dan klik baris unsur mana saja untuk langsung meninjau atomnya di Tabel Periodik!
3. **Ekspor Laporan CSV**: Klik **Ekspor CSV** untuk menyimpan data unsur aktif dan hasil perhitungan massa molar ke `/data/unsurkimia-report.csv`.

### Opsi CLI
`--tab table|molar`, `--element <Z|Simbol>`, `--formula <rumus>`, `--lang id|en`, `--theme dark|light`, `--size W H`, `--selftest`.

---

## English

### Install & Launch
```sh
bz install unsurkimia
run unsurkimia
```

### Core Features
1. **Periodic Table Tab**:
   - Browse 50 curated IUPAC elements across 9 color-coded families with interactive family highlight filters.
   - Click any element tile to inspect its anti-aliased **Skia Bohr Electron Shell Model**, atomic mass, electronegativity, melting & boiling points (`K` & `°C`), electron configuration, and real-world uses.
2. **Molar Mass Calculator Tab**:
   - Enter any chemical formula — including nested parentheses such as `Ca(OH)2` or `Fe2(SO4)3` — or pick from 7 compound presets.
   - Inspect exact molar mass (`g/mol`), total atom count, visual mass-percentage bar chart, and click any constituent element row to jump straight to its Bohr inspector.
3. **CSV Export**: Click **Export CSV** to write `/data/unsurkimia-report.csv`.
