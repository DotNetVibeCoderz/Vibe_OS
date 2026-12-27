# Laporan Pengujian & Verifikasi QEMU — GrafikaMath v1.0.0

## Ringkasan Hasil

- **PC Host (`.NET 10` Release)**: `GrafikaMath: 18 checks, 0 failed` (`MILESTONE: GRAFIKAMATH OK`)
- **Buitenzorg OS QEMU (`x86-64`, 2 CPU, 1024 MiB RAM)**: `terpasang: grafikamath v1.0.0`, `GrafikaMath: 18 checks, 0 failed` (`MILESTONE: GRAFIKAMATH OK`, exit code `0x0`)
- **Inspeksi Visual**: 4 tangkapan layar live QEMU (Trigonometri Gelap ID, Tabel Polinomial ID, Damped Wave EN, Eksponensial Terang ID) lolos pemeriksaan kurva Skia, garis singgung, penanda akar, dan keselarasan tabel.

## Telemetri Runtime RustCLR (Live QEMU)

```text
[deploy] exec: bz install grafikamath
[deploy] exec: run grafikamath --selftest
[clr] RustCLR managed runtime: GrafikaMath loaded (995 types, 5083 methods, 4005 native bindings)
GrafikaMath: 18 checks, 0 failed
MILESTONE: GRAFIKAMATH OK
[clr] GrafikaMath exited with 0: 335859 IL instructions, 226469 calls, 13369 managed allocations,
      1 collections (5696 objects freed), peak 6584 KiB live; Rust heap 39592 KiB in use of 40 MiB opened;
      3248 ms; JIT: 4136 calls ran compiled
[app] process 1002 exited with code 0x0
```

## Cakupan 18 Pengujian Otomatis (`GraphApp.SelfTest`)

1. Parser *recursive-descent*: perkalian implisit & presedensi pangkat (`2x^2 + 3x - 5` pada $x=3 \Rightarrow 22$), trigonometri + konstanta `pi`/`e` + `ln`, `sqrt`/`abs`/`log10`, dan penolakan sintaks rusak.
2. Akurasi kalkulus: turunan $\frac{d}{dx}\sin(1) = \cos(1)$ (galat $< 10^{-6}$) dan integral Simpson $\int_0^\pi \sin(x)\,dx = 2.000000$ (galat $< 10^{-6}$).
3. Pencari akar & ekstremum pada $x^2 - 4$: menemukan tepat 2 akar ($-2, +2$) dan minimum lokal $y = -4.0$.
4. Pemanggilan preset *Damped Wave* & *Trig*, simpan/muat bolak-balik `.GRF`, dan ekspor tabel `.CSV` (≥ 21 baris).
5. Render kanvas Skia `PlotArt.RenderPlot` mode gelap & terang (`640×440`).
6. Pergantian bahasa dwibahasa `ID ↔ EN` serta render frame headless untuk Plot Gelap ID, Tabel Nilai ID, Damped Wave EN, dan Plot Terang ID.

## Artefak Paket

- Berkas: `packages/Education/GrafikaMath/grafikamath.bzpkg` (`138,743 bytes`, universal every processor)
- SHA-256: `c874c89d3ce2568bbcc51d7ac23ec4e3242b0f2ebac95a8da18b044749acedec`
