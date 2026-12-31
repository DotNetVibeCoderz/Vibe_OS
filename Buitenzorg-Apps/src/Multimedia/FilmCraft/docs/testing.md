# Laporan Pengujian — FilmCraft v0.21.1 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/filmcraft` v0.21.1 (`rev d38888bb`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `FILMCRAFT.ELF` (`8,738,080` bytes · `8.33 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Multimedia/FilmCraft/filmcraft.bzpkg` (`8,817,379` bytes · `8.41 MiB`)
- **SHA-256**: `db2fd3f77486af7e7f48617f8d307d82167dd2a9d52b4bcc0e21f64672deaf89`

## 1. Host PC Self-Test (`15/15 PASSED`)
```text
$ cargo run --release --manifest-path src/Multimedia/FilmCraft/Cargo.toml -- --selftest
=== FilmCraft v0.21.1 Self-Test (storytold/filmcraft + craft-bz-ui) ===
  [PASS] 01. filmcraft-project sequence: (4, 2, 4, 4) clips, 3 transitions, 24.00 s
  [PASS] 02. filmcraft-render frame, title, subtitle: 256x144, subtitle adds 1.24, title 4.61
  [PASS] 03. Cross dissolve & dip to black: 37.7 + 32.4 of 62.8, dip luma 0.0
  [PASS] 04. Lumetri exposure & monochrome look: luma 71 -> 95, chroma 48 -> 0
  [PASS] 05. Razor + undo/redo: 10 -> 13 -> undo 10 -> redo 13
  [PASS] 06. Delete & ripple delete: gap=true, Ok(()), film 5.00 s shorter, titles 2 -> 1
  [PASS] 07. Trim & 200% speed: trim -2.00 s, film 22.00 s, picture and sound [2.5, 2.5] s
  [PASS] 08. 48 kHz mix & mute: rms 0.0222, muted 0.0000
  [PASS] 09. filmcraft-scopes: 3 traces, 36864 vector points, 36864 histogram samples
  [PASS] 10. PNG & animated GIF export: 33257 bytes / 28368 bytes
  [PASS] 11. Motion-JPEG MOV with sound & WAV export: 191290 bytes / 96044 bytes
  [PASS] 12. Project save & open: 141 KB, Ok(()), picture differs by 0.000
  [PASS] 13. Mouse: move, trim, slider, undo: start 0.75 -> 2.75 s, length 4.00 -> 2.92 s, exposure 1.50
  [PASS] 14. Phone 430x660 & TV 1440x820: 90% / 90% painted, 1 frame = 41 ms
  [PASS] 15. Playing on fast and slow computers: preview detail 1/1 and 1/8, sound waits 0.0 s and 21.4 s, missing 0 and 0 times
=== Result: 15/15 passed ===
MILESTONE: FILMCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`15/15 PASSED`)
- `bz install filmcraft` -> `RC=0` (`terpasang: filmcraft v0.21.1`)
- `run filmcraft --selftest` -> `15/15`, `MILESTONE: FILMCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-edit-dark-id.png` — ruang Sunting dengan monitor dan linimasa (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-color-light-id.png` — ruang Warna dengan look dan scope (Light ID, Tab Warna)
  3. `docs/screenshot/03-title-dark-en.png` — judul film terpilih (Dark EN, Tab Insert)
  4. `docs/screenshot/04-timeline-light-en.png` — linimasa diperbesar 200% (Light EN, Tab View)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 12.12% isi jendela berubah |
| Klik tombol tema | lulus: 75.2% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## 4. Uji Pemutaran di Buitenzorg OS
`run filmcraft --play` memutar film contoh (24 detik) sampai habis, dan QEMU merekam apa yang diterima kartu suaranya. Rekaman lalu dibandingkan dengan suara film itu sendiri.

| Kartu suara | Jeda di atas 5 ms | Antrean suara habis | Kecocokan dengan suara film |
|---|---|---|---|
| AC'97 | 0 | 0 kali | korelasi 1,00000 |
| Intel HD Audio | 0 | 0 kali | korelasi 0,99989 |

- Emulator tanpa akselerasi jauh lebih lambat daripada komputer biasa: 68–74 gambar tampil selama 21,5 detik (sekitar 3 gambar per detik), sedangkan suaranya tetap utuh. Di komputer yang cukup cepat gambar mengikuti 24 gambar per detik.
- Hasil AC'97 ini memakai Buitenzorg OS dengan perbaikan suara 2026-12-30. Sebelum app dan OS diperbaiki, uji yang sama mencatat 19 jeda di AC'97 dan 4 di HD Audio. Pada sistem yang lebih lama, jeda pendek masih bisa terdengar di kartu AC'97.

## Dibangun ulang 2026-12-31
Paket v0.21.1 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 15/15 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
