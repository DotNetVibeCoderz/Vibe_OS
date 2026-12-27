# Laporan Pengujian & Verifikasi — KamusNusantara (`v1.0.0`)

**KamusNusantara** dilengkapi **20 cek `--selftest`** otomatis yang memvalidasi 40 entri luring lintas 4 kategori (KBBI, EN↔ID, Teknologi, Sains), pencarian tepat/terjemahan, koreksi salah ketik **Fuzzy Levenshtein** (`Nusantaro → Nusantara`), persistensi Markah, Kata Hari Ini deterministik, dwibahasa **ID ↔ EN**, serta render seluruh tab & tema Gelap/Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install kamusnusantara
[deploy] exec: run kamusnusantara --selftest
[clr] RustCLR managed runtime: KamusNusantara loaded (968 types, 5008 methods, 4005 native bindings)
KamusNusantara: 20 checks, 0 failed
MILESTONE: KAMUSNUSANTARA OK
[clr] KamusNusantara exited with 0: 71821 IL instructions, 26922 calls, 10536 managed allocations,
      0 collections (0 objects freed), peak 827 KiB live;
      Rust heap 29882 KiB in use of 32 MiB opened; 2070 ms; JIT: 3266 calls ran compiled
[app] process 1001 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Education/KamusNusantara/kamusnusantara.bzpkg` (`149.788` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `e97cd74c8875d8480ef3990c46d3d096d0c1174aaa5dc4ac6013dbc07692e17b` |
| **Screenshot 1–4** | `01-search-dark.png`, `02-wotd-dark.png`, `03-search-en.png`, `04-search-light.png` (semua 1280×720, lolos QA visual) |
