# Panduan Pengguna — LembarKerja

## Pintasan Keyboard
| Pintasan | Aksi |
|---|---|
| `Panah` / `Shift+Panah` | Pindah sel aktif / perluas rentang pilihan |
| `Tab` / `Shift+Tab` | Geser sel ke kanan / kiri |
| `Enter` | Konfirmasi & pindah ke baris bawah |
| `F2` | Fokus langsung ke bilah formula (`fx`) |
| `Delete` / `Backspace` | Kosongkan isi sel aktif |
| `Ctrl+C` / `Ctrl+V` | Salin / tempel isi mentah (termasuk formula) |
| `Ctrl+Z` | Urungkan (*Undo*) perubahan sel terakhir |
| `Ctrl+S` | Simpan buku kerja ke `.BZS` |
| `Roda Tetikus` | Gulir baris ke atas / bawah |

## Contoh Formula yang Didukung
- Aritmetika & referensi absolut: `=B2*C2`, `=C2/$C$9`, `=(B2+C2)/2`, `=2^8`
- Agregasi rentang: `=SUM(B2:B8)`, `=AVERAGE(E2:E7)`, `=MEDIAN(B2:B8)`, `=MIN(C2:C8)`, `=MAX(C2:C8)`, `=COUNT(B2:B8)`, `=PRODUCT(B2:B4)`
- Logika & kondisi: `=IF(D9>=0,"Surplus","Defisit")`, `=AND(B2>0,C2>0)`, `=OR(A1="Ya",B1>5)`
- Pencarian tabel: `=VLOOKUP("Beta",A1:B10,2)`
- Matematika & teks: `=ROUND(B2*0.3+C2*0.7,1)`, `=SQRT(16)`, `=ABS(-42)`, `=UPPER("bogor")`, `=CONCAT(A2," - ",B2)`

## Argumen Baris Perintah (CLI)
```sh
run lembarkerja --template budget --chart bar --theme dark --lang id
run lembarkerja --template grades --chart line --theme dark --lang en
run lembarkerja --selftest
```
