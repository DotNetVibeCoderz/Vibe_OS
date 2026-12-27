# Arsitektur Kriptografi — KunciBrankas (`v1.0.0`)

**KunciBrankas** mengimplementasikan seluruh primitif kriptografi secara murni dalam C# terkelola (`VaultCrypto.cs`) sehingga berjalan deterministik dan bebas ketergantungan OpenSSL/DPAPI di Windows, Linux, maupun **Buitenzorg OS RustCLR JIT**.

- **Format Kontainer `.KBR`**: `"KBR1" (4B) || Salt (16B) || Nonce (16B) || Ciphertext || HMAC-SHA256 Tag (32B)`.
- **Derivasi Kunci**: `MasterKey = PBKDF2-HMAC-SHA256(password, salt, 1500)`, lalu pemisahan domain `EncKey = HMAC(MasterKey, "KBR-ENC")` dan `MacKey = HMAC(MasterKey, "KBR-MAC")`.
- **Encrypt-then-MAC**: Verifikasi `MacTag` secara *constant-time* dijalankan sebelum dekripsi — perubahan 1 bit pun langsung ditolak.
- **TOTP RFC 6238**: Dekoder Base32 + `HMAC-SHA1(secret, floor(unixTime / 30))` dengan *dynamic truncation* 6 digit, diverifikasi langsung terhadap vektor resmi RFC 6238 (`287082` dan `081804`).
