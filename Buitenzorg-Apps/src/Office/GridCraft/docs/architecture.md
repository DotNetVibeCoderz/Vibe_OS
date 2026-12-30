# Arsitektur Teknis — GridCraft for Buitenzorg OS

## Lapisan Sistem

```text
+-------------------------------------------------------------------+
|  src/ui.rs      : Studio Grid UI, Formula Bar, Live Chart, fontdue|
|  src/main.rs    : Event Loop, CLI --convert, 12-Check --selftest  |
+-------------------------------------------------------------------+
|  src/engine_io.rs & src/workbooks.rs                              |
|  Direct Upstream Crate Bridge (storytold/gridcraft v0.20.0)       |
|  gridcraft-model · gridcraft-calc · gridcraft-numfmt              |
|  gridcraft-xlsx  · gridcraft-pdf  · gridcraft-core/formula        |
+-------------------------------------------------------------------+
|  src/bz_win.rs  : Native Buitenzorg ABI v1 Window & XRGB Blitter  |
|  libbz.a + musl : Static non-PIE ET_EXEC ELF (bz_static_lean.ld)  |
+-------------------------------------------------------------------+
```

## Desain Ramping untuk Heap Kernel Buitenzorg OS (`72 MiB`)
- Menghubungkan langsung ke 7 crate inti upstream tanpa `eframe`/`wgpu`/`gridcraft-ui-egui`.
- Merender tipografi tajam menggunakan 3 font OFL (`Inter-Regular`, `Inter-SemiBold`, `JetBrainsMono-Regular` = `1.07 MiB`) via `fontdue` murni Rust.
- Linker script `bz_static_lean.ld` menyelaraskan setiap segmen `PT_LOAD` pada batas halaman `4 KiB` (`0x1000`) dan membuang `.eh_frame`/`.gcc_except_table` agar `.bzpkg` tetap sangat ringan di bawah batas aman `16 MiB` saat `bz install`.
