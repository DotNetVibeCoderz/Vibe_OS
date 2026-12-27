# Arsitektur Teknis — KamusNusantara (`v1.0.0`)

**KamusNusantara** mengemas mesin indeks leksikal 4 kategori dan algoritma pencocokan *fuzzy* **Levenshtein** langsung di dalam `KamusNusantara.Core.DictionaryEngine` tanpa membutuhkan basis data eksternal sehingga pencarian berjalan dalam sub-milidetik di `RustCLR JIT`.
