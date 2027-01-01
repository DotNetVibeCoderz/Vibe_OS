# Panduan Pengguna / User Guide — Marbots

## Bahasa Indonesia

### Memulai
1. Buka **Marbots** dari Menu Mulai, atau ketik `marbots` di Konsol. Peramban membuka `http://localhost:5170` setelah server siap. Start pertama lebih lama karena basis data dan tim awal dibuat.
2. Buka **Pengaturan → Penyedia model**. Pilih *OpenAI-compatible* atau *Azure OpenAI*, isi alamat, kunci API, dan nama model. Contoh untuk DeepSeek: alamat `https://api.deepseek.com`, model `deepseek-chat`.
3. Buka **Obrolan**, pilih **Boss Man**, lalu tulis tujuan Anda.

Tanpa penyedia model, bot menjawab dalam mode tiruan yang hanya berguna untuk melihat-lihat.

Biarkan jendela Konsol terbuka selama Anda memakai Marbots. `Ctrl+C` di sana menghentikan server. Membuka Marbots sekali lagi hanya membuka halamannya.

### Halaman
| Halaman | Isi |
|---|---|
| Obrolan | bicara dengan Boss Man atau bot mana pun |
| Tim | bot Anda: persona, model, alat, izin |
| Templat | 58 peran siap pakai |
| Tugas, Persetujuan | pekerjaan yang berjalan, dan tindakan yang menunggu Anda |
| Kantor | denah: siapa sedang mengerjakan apa |
| Skill, Server MCP | kemampuan tambahan untuk bot |
| Memori, Jadwal, Kanal | yang diingat bot, pekerjaan berkala, sambungan ke Telegram, e-mail, dan lainnya |
| Dasbor | tugas, token, dan biaya |
| Komputer | komputer lain tempat bot bekerja |
| Akses | kunci API dan, dalam mode multi-tenant, anggota beserta perannya |
| Pengaturan | penyedia model, rahasia, persetujuan |

Tombol bahasa (ID/EN) dan tema ada di kiri bawah.

### Meminta bot membuat program
Bot bisa menulis dan membangun program C# di perangkat ini. Contoh: "Buat situs Blazor untuk daftar tugas di port 8080, bangun dengan csc, lalu beri tahu cara membukanya." Hasilnya ada di ruang kerja bot, di dalam `/disk/MARBOTS`.

### Data dan keamanan
- Semua data ada di `/disk/MARBOTS`: basis data, ruang kerja, dan kunci API yang terenkripsi. Kunci pembukanya ada di folder yang sama, jadi jangan bagikan folder itu.
- Server hanya menerima sambungan dari perangkat ini. Jangan membukanya untuk jaringan (`--Urls=http://0.0.0.0:5170`) begitu saja: halaman Marbots tidak meminta kata sandi, jadi siapa pun di jaringan bisa memerintah bot Anda. `Marbots:ApiKey` hanya melindungi API, bukan halamannya. Halaman baru meminta masuk dalam mode multi-tenant; lihat [dokumentasi upstream](https://github.com/DotNetVibeCoderz/Vibe_Dev/blob/main/Marbots/docs/id/multi-tenant.md).
- Jangan pakai `--dangerously-skip-approvals` di perangkat yang berisi data penting.

### Batasan di Buitenzorg OS
- Perintah berjalan di shell Buitenzorg, bukan `bash`; Git, Node.js, Python, dan Docker belum ada. Karena itu server MCP yang dimulai dengan `npx` atau `uvx` tidak bisa dijalankan. Server di galeri tetap berfungsi: Filesystem, Knowledge Graph Memory, Sequential Thinking, Fetch, Time, dan Everything sudah menjadi bagian dari Marbots dengan nama tool yang sama, sedangkan GitHub dan Context7 dipakai lewat HTTP. Playwright dan Git dari galeri aslinya tidak disertakan.
- Alat layar, tetikus, dan papan ketik untuk bot tidak tersedia.
- Aplikasi desktop dengan kantor 3D, CLI, dan agen komputer lain (`marbots-host`) tidak ikut di paket ini.
- Pembaruan lewat Pasar: `bz update marbots`.

## English

### Getting started
Open **Marbots** from the Start menu or type `marbots` in the Terminal; the browser opens `http://localhost:5170` when the server is ready. In **Settings → Model providers** add an *OpenAI-compatible* or *Azure OpenAI* provider with its address, API key and model. Then open **Chat**, choose **Boss Man** and write your goal. Without a provider the bots answer in a mock mode that is only good for looking around.

Leave the Terminal window open while you use Marbots; `Ctrl+C` there stops the server. Opening Marbots again only opens its page.

### Pages
**Chat** talks to Boss Man or any bot and asks for your approvals. **Team** holds your bots, **Templates** 58 ready-made roles, **Office** shows who works on what, **Dashboard** tasks, tokens and costs. **Skills** and **MCP servers** add abilities, **Schedules** repeats work, **Channels** connects Telegram, e-mail and others, **Settings** holds providers, approvals and the look. The language (ID/EN) and theme buttons are at the bottom left.

### Data and safety
- Everything is in `/disk/MARBOTS`: the database, the workspaces and your API keys, encrypted. The key ring is in the same folder, so do not share it.
- The server takes connections from this device only. Do not simply open it to the network (`--Urls=http://0.0.0.0:5170`): Marbots' pages ask for no password, so anyone on the network could command your bots. `Marbots:ApiKey` protects only the API, not the pages. The pages ask for a login in multi-tenant mode; see [upstream's documentation](https://github.com/DotNetVibeCoderz/Vibe_Dev/blob/main/Marbots/docs/en/multi-tenant.md).

### Limits on Buitenzorg OS
- Commands run in Buitenzorg's shell, not in `bash`; there is no Git, Node.js, Python or Docker yet. So MCP servers started with `npx` or `uvx` do not run. Those in the gallery do: Filesystem, Knowledge Graph Memory, Sequential Thinking, Fetch, Time and Everything are part of Marbots, with the same tool names, and GitHub and Context7 are reached over HTTP. Playwright and Git of the original gallery are left out.
- The bots' screen, mouse and keyboard tools are not available.
- The desktop app with the 3D office, the CLI and the agent for other computers (`marbots-host`) are not part of this package.
