# WordCraft (`wordcraft.bzpkg`)

Paket installer resmi **WordCraft v0.22.0** — Flagship Pure-Rust Word Processor untuk **Buitenzorg OS** (port resmi dari [`storytold/wordcraft`](https://github.com/storytold/wordcraft) berlisensi `Apache-2.0 OR MIT`).

## Metadata Paket

- **ID Paket:** `wordcraft` (`org.buitenzorg.wordcraft`)
- **Versi:** `0.22.0`
- **Kategori:** `OFFICE`
- **Arsitektur:** `x86_64` (static non-PIE `ET_EXEC` ELF + `libbz.a`, `14.81 MiB` ELF / `14.90 MiB` `.bzpkg`)
- **SHA-256 (`wordcraft.bzpkg`):** `32a3c891f208f951ca0f377647ce93340ff07d98f7ce5ca88f4fdfd56b2c750b`
- **Lisensi:** `Apache-2.0 OR MIT` (Atribusi penuh kepada **storytold / WordCraft**)

## Instalasi di Buitenzorg OS

```sh
bz install wordcraft
run wordcraft
```

## Uji Otomatis & Konversi CLI

```sh
run wordcraft --selftest
# Output: WordCraft: 12 checks, 0 failed -> MILESTONE: WORDCRAFT OK

run wordcraft --convert /disk/DOCS/WCDOC.DOCX /disk/DOCS/WCDOC.PDF
```

## Sumber & Dokumentasi
- Kode sumber & dokumentasi: [`src/Office/WordCraft/`](../../../src/Office/WordCraft/README.md)
- Laporan uji PC & live QEMU: [`src/Office/WordCraft/docs/testing.md`](../../../src/Office/WordCraft/docs/testing.md)
- Verifikasi checksum: [`wordcraft.bzpkg.sha256`](wordcraft.bzpkg.sha256)
