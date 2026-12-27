# Laporan Pengujian & Verifikasi — KunciBrankas (`v1.0.0`)

**KunciBrankas** dilengkapi **21 cek `--selftest`** otomatis yang memvalidasi vektor resmi **FIPS 180-4 SHA-256**, vektor resmi **RFC 6238 TOTP** (`287082` & `081804`), enkripsi/dekripsi terotentikasi **PBKDF2-HMAC-SHA256 + Encrypt-then-MAC** beserta penolakan sandi salah & deteksi manipulasi 1-bit, simpan/muat berkas terenkripsi `VAULT.KBR`, generator entropi tinggi, dwibahasa **ID ↔ EN**, serta render seluruh tampilan & tema Gelap/Terang.

## Hasil Verifikasi Live Buitenzorg OS (QEMU x86-64 · 27 Desember 2026)

```text
[deploy] exec: bz install kuncibrankas
[deploy] exec: run kuncibrankas --selftest
[clr] RustCLR managed runtime: KunciBrankas loaded (969 types, 5066 methods, 4005 native bindings)
KunciBrankas: 21 checks, 0 failed
MILESTONE: KUNCIBRANKAS OK
[clr] KunciBrankas exited with 0: 124202 IL instructions, 78050 calls, 125789 managed allocations,
      4 collections (116977 objects freed), peak 4260 KiB live;
      Rust heap 22208 KiB in use of 24 MiB opened; 5516 ms; JIT: 3192 calls ran compiled
[app] process 1000 exited with code 0x0
```

## Verifikasi Paket & Tangkapan Layar QEMU

| Artefak | Detail |
|---|---|
| **Installer** | `packages/Security/KunciBrankas/kuncibrankas.bzpkg` (`155.071` byte, 4 berkas, universal `x86_64`/`aarch64`/`riscv64`) |
| **SHA-256** | `e0bc7b46ac991a55bfb4951a7792c43c202cdd72a10be4c54ae23d0453bad11c` |
| **Screenshot 1–4** | `01-vault-dark.png`, `02-totp-dark.png`, `03-generator-en.png`, `04-vault-light.png` (semua 1280×720, lolos QA visual) |
