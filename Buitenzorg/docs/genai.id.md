# AI generatif untuk aplikasi: model lokal dan API awan

Aplikasi Buitenzorg memakai AI generatif lewat satu pustaka, **`Buitenzorg.AI`**
(di `BZAPP.DLL`). Model yang berjalan di mesin ini dan model di balik API awan
dipakai dengan cara yang sama. Bentuknya mengikuti **Microsoft.Extensions.AI**:
antarmuka, jenis pesan, dan jenis kontennya sama, dan penyedia diganti lewat
pengaturan, bukan lewat kode.

| Apa | Antarmuka | Lokal (gratis, tanpa internet) | Awan (berbayar, perlu kunci) |
|---|---|---|---|
| Obrolan / teks | `IChatClient` | `LocalChatClient` (GGUF, `/disk/STORIES.GGU`) | `OpenAIChatClient` (Azure OpenAI v1, OpenAI, DeepSeek, API yang kompatibel), `AnthropicChatClient`, `ReplicateChatClient` |
| Teks ke gambar | `IImageGenerator` | `LocalImageGenerator` (genart, prosedural) | `MaiImageGenerator` (Azure MAI-Image), `ReplicateImageGenerator` (FLUX schnell) |
| Suara | `IAudioGenerator` | `LocalMusicGenerator` (melodi prosedural) | `ElevenLabsAudioGenerator` (ucapan, efek suara, musik), `ReplicateMusicGenerator` (MusicGen) |
| Keputusan | `IDecisionClient` | -- | `MicrosoftDecisionClient` (ya/tidak, pilihan, skor dengan peluang) |
| Gambar ke teks | `ReplicateCaptioner` | -- | BLIP di Replicate |

Generator gambar dan musik lokal **bersifat prosedural, bukan model neural**.
Keduanya memilih adegan, warna, tangga nada, dan tempo dari kata-kata di
perintah. Hasilnya tersedia tanpa internet dan tanpa biaya, tetapi bukan
pengganti model yang dilatih.

Contoh kode ada di [genai.md](genai.md#using-it) (kodenya sama).

## Pengaturan dan kunci

- **Penyedia** tercatat di `/disk/AIPROV.CFG`, satu baris per penyedia,
  dipisahkan tab: nama, jenis, alamat, model, label, nama kunci bersama, opsi.
  Semua program boleh membacanya; hanya program sistem yang boleh mengubahnya.
  Ubah daftarnya di **Pengaturan > AI**. Tiga penyedia lokal selalu ada.
- **Kunci** disimpan di **brankas rahasia** sistem (kernel `vault.rs`, syscall
  `SECRET_OP` 82), tidak pernah di berkas pengaturan.
  - **Penyimpanan:** `/disk/VAULT.BIN`, dienkripsi dengan ChaCha20 dan
    diautentikasi dengan HMAC-SHA256.
  - **Akses:** hanya program sistem yang boleh menulis atau menghapus kunci.
    Aplikasi yang dipasang sebagai paket hanya bisa membaca kunci `ai/...`
    dengan izin **`ai.cloud`**.
  - **Tampilan:** kunci hanya pernah ditampilkan tersamar (`********abcd`), dan
    log kernel hanya mencatat jumlahnya.
  - **Perintah shell:** `vault` (atau `brankas`) menampilkan daftar kunci,
    `vault rm NAMA` menghapus satu.
- **Batas:** kunci brankas berada di disk yang sama dengan brankasnya. Ini
  melindungi dari pembacaan berkasnya saja (OS lain, berkas yang disalin), tetapi
  tidak dari orang yang memegang seluruh disk. Langkah berikutnya adalah kunci
  yang disegel di TPM.

## Galeri GenAI (`mgenai`)

Buka dari **Mulai > Kantor > Galeri GenAI**. Setiap hasil digambar sebagai
*spesimen herbarium*: selembar kertas dengan gambar, jawaban, suara, atau
keputusan yang ditempel di atasnya. Labelnya mencatat siapa yang membuat, di
mana, berapa lama, dan sebuah cap: hijau **LOKAL - GRATIS** atau amber **AWAN -
BERBAYAR**.

| Bagian | Isinya |
|---|---|
| **Gambar** | satu perintah ke beberapa generator sekaligus |
| **Obrolan** | satu pertanyaan ke beberapa model bahasa |
| **Suara** | ucapan, efek suara, atau musik, dengan bentuk gelombangnya |
| **Keputusan** | Microsoft Decision: penggaris peluang untuk pilihan, ya/tidak, dan skor |
| **Baca gambar** | gambar ke teks (BLIP) pada gambar yang dipilih |

`--selftest` menjalankan 19 pemeriksaan tanpa jaringan. `--selftest --cloud`
juga memanggil semua penyedia awan yang punya kunci; ini berbayar, jadi tidak
pernah dijalankan saat boot.
