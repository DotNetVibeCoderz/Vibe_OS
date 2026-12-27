# DevKit — User Guide / Panduan Pengguna

## Bahasa Indonesia

### Instalasi & Menjalankan
```sh
bz install devkit
run devkit
```

### 6 Utilitas Developer Luring
1. **Base64 & Hex (`--tool b64`)**: Enkode/dekode UTF-8 ke Base64 standar, Base64Url, dan Heksadesimal.
2. **Hash SHA-256 & CRC32 (`--tool hash`)**: Hitung digest FIPS 180-4 SHA-256, checksum IEEE CRC32, dan panjang byte secara instan.
3. **Dekoder JWT (`--tool jwt`)**: Bedah bagian *Header*, *Payload*, dan *Signature* JSON Web Token secara lokal tanpa pernah mengirim rahasia ke internet.
4. **Lab Regex .NET (`--tool regex`)**: Uji pola ekspresi reguler (`pattern || teks`) dan lihat seluruh kecocokan beserta posisi indeksnya.
5. **Generator UUID v4 (`--tool uuid`)**: Bangkitkan UUID v4 RFC 4122 baru, token heksadesimal 256-bit, dan kunci acak URL-safe.
6. **Epoch & Warna (`--tool time`)**: Konversi Unix Epoch ke waktu UTC & WIB (`UTC+7`), sekaligus konversi warna `#HEX` ke `RGB` & `HSL`.

### Ekspor & Tema
- Klik **Ekspor .TXT** untuk menyimpan semua hasil alat aktif ke `/data/OUTPUT.TXT`.
- Klik **ID / EN** dan **Terang / Gelap** di bilah atas untuk pergantian langsung.

---

## English

### Install & Launch
```sh
bz install devkit
run devkit
```

### 6 Offline Developer Tools
1. **Base64 & Hex (`--tool b64`)**: Encode/decode UTF-8, standard Base64, Base64Url, and Hexadecimal strings.
2. **SHA-256 & CRC32 Hash (`--tool hash`)**: Compute pure-managed FIPS 180-4 SHA-256 digests and IEEE CRC32 checksums instantly.
3. **JWT Decoder (`--tool jwt`)**: Inspect JWT Header, Payload, and Signature completely offline — your tokens never touch a remote server.
4. **.NET Regex Lab (`--tool regex`)**: Test regular expressions (`pattern || sample text`) and inspect matched spans and counts.
5. **UUID v4 & Token Generator (`--tool uuid`)**: Generate RFC 4122 v4 UUIDs and cryptographic-style hex/URL-safe tokens.
6. **Unix Epoch & Color (`--tool time`)**: Convert Unix Epoch seconds into UTC & WIB (`UTC+7`) timestamps plus `#HEX` ↔ `RGB` ↔ `HSL` color specs.
