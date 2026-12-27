# Arsitektur Teknis — KasHarian v1.0.0

## Struktur Modul

`KasHarian` dirancang sebagai aplikasi **C# .NET 10 Managed JIT** murni dengan arsitektur dua lapis (`Core` untuk akuntansi & persistensi, `UI` untuk antarmuka & grafik Skia):

```text
src/Finance/KasHarian/
├── KasHarian.csproj      # net10.0, Buitenzorg.UI + System.Drawing.Common (Skia)
├── app.manifest          # org.buitenzorg.kasharian (FINANCE, C#)
├── Program.cs            # Entry point, deteksi bahasa OS, --selftest & CLI
├── Core/
│   ├── LedgerModel.cs    # I18n, TxItem, WalletKind, InvoiceLine
│   └── FinanceStore.cs   # LedgerStore: agregasi KPI, dompet, PPN 11%, .KAS/.CSV/.HTML
└── UI/
    ├── Theme.cs          # KasPalette (Dark/Light), Txt, ExpenseDonutArt (Skia Donut)
    ├── KasView.cs        # KasWorkspace: tab Buku Kas & Studio Invoice, Quick Add
    └── KasApp.cs         # Siklus hidup window, toast, CLI args, SelfTest()
```

## Model Data & Kalkulasi

- **Agregasi Real-Time (`LedgerStore`)**:
  - `TotalIncome`, `TotalExpense`, `NetBalance = TotalIncome - TotalExpense`, dan `SavingsRate` (dibulatkan ke persen bulat).
  - `WalletBalance(WalletKind)` menjumlahkan arus masuk/keluar terpisah untuk `Cash`, `Bank`, dan `EWallet`.
  - `ExpenseByCategory()` mengelompokkan pengeluaran terurut dari terbesar ke terkecil untuk konsumsi grafik donat.
  - `InvoiceSubtotal`, `InvoiceTax` (PPN `11%`), dan `InvoiceTotal`.
- **Visualisasi Skia (`ExpenseDonutArt`)**: Merender cincin donat 6-warna anti-aliased melalui `Graphics.FillPie` + lubang tengah `FillEllipse`, label total di pusat, dan legenda persentase berkode warna, dengan caching berbasis kunci ukuran + tema + jumlah transaksi.
- **Format Berkas**:
  - `LEDGER.KAS`: format terstruktur berbasis pipa (`|`) untuk persistensi instan dan hemat ruang.
  - `LAPORAN.CSV`: format spreadsheet standar kompatibel dengan **LembarKerja** dan Microsoft Excel.
  - `INVOICE.HTML`: faktur HTML mandiri siap cetak.
