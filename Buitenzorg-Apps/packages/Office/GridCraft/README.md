# GridCraft (`gridcraft.bzpkg`)

Paket installer resmi **GridCraft v0.20.0** — Flagship Pure-Rust Spreadsheet & Data Analytics Studio untuk **Buitenzorg OS** (port resmi dari [`storytold/gridcraft`](https://github.com/storytold/gridcraft) berlisensi `Apache-2.0 OR MIT`).

## Metadata Paket

- **ID Paket:** `gridcraft` (`org.buitenzorg.gridcraft`)
- **Versi:** `0.20.0`
- **Kategori:** `OFFICE`
- **Arsitektur:** `x86_64` (static non-PIE `ET_EXEC` ELF + `libbz.a`, `6.78 MiB` ELF / `6.85 MiB` `.bzpkg`)
- **SHA-256 (`gridcraft.bzpkg`):** `08f11aa6d803bf5abb5cf67b9fcd1dd81096ec2e6d8eb7c682e48c845aa44259`
- **Lisensi:** `Apache-2.0 OR MIT` (Atribusi penuh kepada **storytold / GridCraft**)

## Instalasi di Buitenzorg OS

```sh
bz install gridcraft
run gridcraft
```

## Uji Otomatis & Konversi CLI

```sh
run gridcraft --selftest
# Output: GridCraft: 12 checks, 0 failed -> MILESTONE: GRIDCRAFT OK

run gridcraft --convert /disk/DOCS/GCDOC.XLSX /disk/DOCS/GCDOC.PDF
```

## Sumber & Dokumentasi
- Kode sumber & dokumentasi: [`src/Office/GridCraft/`](../../../src/Office/GridCraft/README.md)
- Laporan uji PC & live QEMU: [`src/Office/GridCraft/docs/testing.md`](../../../src/Office/GridCraft/docs/testing.md)
- Verifikasi checksum: [`gridcraft.bzpkg.sha256`](gridcraft.bzpkg.sha256)
