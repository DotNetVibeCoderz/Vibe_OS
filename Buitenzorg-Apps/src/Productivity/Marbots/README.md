# Marbots for Buitenzorg OS (`v0.3.1`)

**Tim bot AI yang menyusun rencana, membagi tugas, dan menyelesaikan pekerjaan Anda, langsung di Peramban.**
Port dari **[Marbots](https://github.com/DotNetVibeCoderz/Vibe_Dev/tree/main/Marbots)** (`v0.3.1`, `MIT`) buatan Gravicode Studios, dipimpin Kang Fadhil.

![Marbots](docs/screenshot/01-chat-dark-id.png)

## Fitur Utama
- **Boss Man memimpin tim**: Anda memberi tujuan, ia menyusun rencana, membagi tugas ke bot lain secara paralel, meninjau hasilnya, lalu melapor.
- **Bot yang menetap**: tiap bot punya nama, persona, memori, skill, alat, dan model sendiri. Ada 58 templat peran.
- **Alat sungguhan**: membaca dan menulis berkas, menjalankan perintah shell Buitenzorg, mencari di web, server MCP, dan jadwal.
- **Anda yang menyetujui**: tindakan berisiko menunggu keputusan Anda di obrolan.
- **Membuat program di perangkat ini juga**: bot tahu cara memakai `csc` untuk program konsol, desktop, dan situs Blazor.
- **Model bebas**: server mana pun yang memakai protokol OpenAI, juga Azure OpenAI dan Ollama.
- **Kantor dan dasbor**: lihat siapa mengerjakan apa, pemakaian token, dan biayanya.
- **Bahasa dan tema**: Indonesia dan Inggris, terang dan gelap.

## Instalasi & Pemakaian di Buitenzorg OS
```sh
bz install marbots
marbots
marbots --selftest
```
Server berjalan di Konsol dan halamannya terbuka di Peramban, di `http://localhost:5170`. Tambahkan penyedia model di **Pengaturan**; caranya ada di [panduan](docs/user-guide.md#memulai).

Perlu memori **3 GB** atau lebih.

> Isi obrolan dan berkas yang dibaca bot dikirim ke penyedia model yang Anda pilih. Periksa tindakan bot sebelum menyetujuinya.

**Butuh Buitenzorg OS versi 2027-01-02 atau lebih baru**; layanan OS yang dipakai aplikasi ini baru ada sejak versi itu.

Panduan: [docs/user-guide.md](docs/user-guide.md) · Arsitektur: [docs/architecture.md](docs/architecture.md) · Pengujian: [docs/testing.md](docs/testing.md)

## Build dari Kode Sumber
```sh
python src/Common/dotnet-port/build.py src/Productivity/Marbots
```
Cara kerjanya: [src/Common/dotnet-port](../../Common/dotnet-port).

## Lisensi & Atribusi
- `MIT`, hak cipta Gravicode Studios.
- Lisensi upstream, ASP.NET Core, dan paket NuGet yang ikut ada di `LICENSE.TXT` di dalam paket.
