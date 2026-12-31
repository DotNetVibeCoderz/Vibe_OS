# Laporan Pengujian — FigCraft v0.21.0 (`Buitenzorg OS`)

- **Tanggal**: 2026-12-30
- **Upstream**: `storytold/figcraft` v0.21.0 (`rev cb77b119`, `Apache-2.0 OR MIT`)
- **Binary ELF**: `FIGCRAFT.ELF` (`10,308,512` bytes · `9.83 MiB`, static non-PIE `ET_EXEC x86_64`)
- **Package**: `packages/Graphics/FigCraft/figcraft.bzpkg` (`10,401,616` bytes · `9.92 MiB`)
- **SHA-256**: `fcb7f893f89ba4f74e6930ddaf6f8451d63e3bb9aec952af65f0000bca97f3f2`

## 1. Host PC Self-Test (`13/13 PASSED`)
```text
$ cargo run --release --manifest-path src/Graphics/FigCraft/Cargo.toml -- --selftest
=== FigCraft v0.21.0 Self-Test (storytold/figcraft + craft-bz-ui) ===
  [PASS] 01. figcraft-text font database: 3 faces: Inter / JetBrains Mono
  [PASS] 02. figcraft-doc scene graph: 3 frames, 155 nodes
  [PASS] 03. Auto Layout horizontal, gap 12: [(12.0, -84.0), (12.0, -84.0), (12.0, -84.0)]
  [PASS] 04. figcraft-render CPU canvas: 57.4% of the canvas painted
  [PASS] 05. Auto Layout to vertical, gap 20: [(-78.0, 20.0), (-78.0, 20.0), (-78.0, 20.0)]
  [PASS] 06. Boolean Subtract/Union logo: body painted=true, hole painted=false
  [PASS] 07. Insert 6 shapes & recolor: +8 nodes, fill Some("10B981")
  [PASS] 08. figcraft-svg export: 356985 bytes
  [PASS] 09. figcraft-pdf export: 210620 bytes
  [PASS] 10. PNG frame export: 65762 bytes
  [PASS] 11. Light EN + Phone 430x660 + drawer: Phone chrome OK
  [PASS] 12. Responsive TV 10-Foot 1440x820 mode: TV 10ft chrome OK
  [PASS] 13. Mouse drag, Auto Layout order, undo: (305, 384) -> (345, 409), undone=true, reordered=true
=== Result: 13/13 passed ===
MILESTONE: FIGCRAFT OK
```

## 2. Live Buitenzorg OS QEMU Verification (`13/13 PASSED`)
- `bz install figcraft` -> `RC=0` (`terpasang: figcraft v0.21.0`)
- `run figcraft --selftest` -> `13/13`, `MILESTONE: FIGCRAFT OK`
- 5 live QEMU screenshots ditangkap & diverifikasi visual:
  1. `docs/screenshot/01-design-canvas-dark-id.png` — tiga frame dengan garis alur prototipe, inspektur, dan panel lapisan (Dark ID, Tab Beranda)
  2. `docs/screenshot/02-autolayout-light-id.png` — daftar transaksi Auto Layout terpilih (Light ID, Tab Tata Letak)
  3. `docs/screenshot/03-components-boolean-dark-en.png` — pustaka komponen dengan bentuk baru dan grup Boolean (Dark EN, Tab Insert)
  4. `docs/screenshot/04-dashboard-light-en.png` — fokus dasbor analitik (Light EN, Tab View)
  5. `docs/screenshot/05-mobile-responsive-id.png` — tata letak ponsel `430×660` (Dark ID)

## 3. Uji Mouse di Buitenzorg OS
Klik dan seret sungguhan lewat perangkat `virtio-tablet` QEMU, dinilai dari perubahan gambar layar:

| Aksi | Hasil |
|---|---|
| Seret objek di kanvas | lulus: 1.63% isi jendela berubah |
| Klik tombol tema | lulus: 71.5% isi jendela berubah |
| Perbesar jendela | lulus: jendela memenuhi layar dan seluruh isinya digambar ulang |
| Tutup jendela | lulus: proses berakhir |

## Dibangun ulang 2026-12-31
Paket v0.21.0 dibangun ulang tanpa path komputer pembuatnya (`--remap-path-prefix`, lihat `src/Common/craft-bz-app/scripts/build_paths.py`). Kode aplikasinya sama; pustaka jendela bersama memakai versi Wave 15. Diuji lagi di Buitenzorg OS (QEMU, x86_64): `--selftest` 13/13 lulus; klik, perbesar, dan tutup jendela dengan mouse lulus.
