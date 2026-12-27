# Kontak — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```sh
bz install kontak
run kontak
```

### Fitur Utama
1. **Navigasi Grup (Panel Kiri)**: Saring daftar kontak menurut *Semua*, *Favorit*, *Kerja*, *Keluarga*, atau *Komunitas*.
2. **Pencarian Instan**: Ketik nama, perusahaan, kota, atau email di kolom pencarian untuk menyaring daftar secara langsung.
3. **Tambah Kontak Cepat**: Klik tombol **+ Baru** (atau jalankan `run kontak --add`) untuk membuka formulir tambah kontak, lalu simpan ke buku alamat lokal.
4. **Favorit & Simpan**: Klik ikon bintang pada profil untuk menandai favorit. Klik **Simpan .KTK** untuk menulis ke `/data/CONTACTS.KTK`.
5. **Ekspor vCard 3.0 (.VCF)**: Klik **Ekspor .VCF** untuk mengekspor seluruh kontak dalam standar RFC 2426 vCard 3.0 ke `/data/CONTACTS.VCF`.
6. **Bahasa & Tema**: Klik tombol **ID / EN** untuk berganti bahasa secara langsung, dan tombol **Terang / Gelap** untuk mengganti tema.

### Opsi Baris Perintah (CLI)
| Argumen | Keterangan |
|---|---|
| `--lang id\|en` | Pilih bahasa antarmuka awal |
| `--theme dark\|light` | Pilih tema Gelap atau Terang |
| `--add` | Buka langsung mode Tambah Kontak |
| `--size W H` | Atur ukuran jendela awal (mis. `--size 1020 620`) |
| `--selftest` | Jalankan rangkaian uji mandiri otomatis |

---

## English

### Install & Launch
```sh
bz install kontak
run kontak
```

### Core Features
1. **Group Sidebar (Left Pane)**: Filter contacts by *All*, *Favorites*, *Work*, *Family*, or *Community*.
2. **Instant Search**: Type a name, organization, city, or email in the search bar to filter the directory live.
3. **Quick-Add Contact**: Click **+ New** (or launch `run kontak --add`) to enter a new contact and save it immediately.
4. **Favorites & Local Save**: Toggle star status on any contact and click **Save .KTK** to persist `/data/CONTACTS.KTK`.
5. **vCard 3.0 Export (.VCF)**: Click **Export .VCF** to export all contacts in standard RFC 2426 vCard 3.0 format to `/data/CONTACTS.VCF`.
6. **Language & Theme**: Use **ID / EN** and **Light / Dark** buttons in the top bar for live switching.
