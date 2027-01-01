# Laporan Pengujian — Marbots v0.3.1 (`Buitenzorg OS`)

- **Tanggal**: 2027-01-02
- **Upstream**: `DotNetVibeCoderz/Vibe_Dev` Marbots v0.3.1 (`rev 44e8fadf`, `MIT`)
- **Program**: .NET, sama di x86_64, aarch64, dan riscv64
- **Package**: `packages/Productivity/Marbots/marbots.bzpkg` (`49,273,685` bytes · `46.99 MiB`)
- **SHA-256**: `0387c296432b2bc9cf4c54b855abe05862a2a1b97826b69c09024ab3007a108a`

## 1. Uji di PC (`22/22 PASSED`)
Program yang sama dijalankan dengan .NET 10 di Windows: `--selftest` 22 dari 22, `MILESTONE: MARBOTS OK`.

## 2. Uji di Buitenzorg OS, QEMU x86_64 (`22/22 PASSED`)
```text
$ bz install marbots
terpasang: marbots v0.3.1 (dari repo)
$ run marbots --selftest
ok   the server starts
ok   the team is there
ok   its skills are there
ok   a bot works with its tools and answers
ok   the file is in the workspace
ok   the model knows the system
ok   the conversation is kept
ok   memory is found again
ok   the gallery's file server runs
ok   files: write, edit, move, read, search, tree
ok   files: nothing outside the folder
ok   memory: kept for the next connection
ok   thinking and everything
ok   time zones
ok   a page as Markdown
ok   page /
ok   page /team
ok   page /settings
ok   page /app.css
ok   page /_framework/blazor.web.js
ok   a page's circuit
ok   the database is a file
MILESTONE: MARBOTS OK (22 checks)
```

Lima tangkapan layar dari OS yang berjalan, diperiksa satu per satu:
1. [`01-chat-dark-id.png`](screenshot/01-chat-dark-id.png): percakapan dengan Boss Man (gelap, Indonesia)
2. [`02-office-dark-id.png`](screenshot/02-office-dark-id.png): kantor: siapa mengerjakan apa (gelap, Indonesia)
3. [`03-approval-dark-id.png`](screenshot/03-approval-dark-id.png): tindakan berisiko menunggu persetujuan (gelap, Indonesia)
4. [`04-team-light-en.png`](screenshot/04-team-light-en.png): tim bot (terang, Inggris)
5. [`05-mcp-light-en.png`](screenshot/05-mcp-light-en.png): server MCP bawaan dan lewat HTTP (terang, Inggris)

## 3. Dipakai di Buitenzorg OS
| Aksi | Hasil |
|---|---|
| Menambah penyedia model di halaman Pengaturan | tersimpan, percakapan berjalan |
| Satu tujuan untuk tiga bot | Boss Man membagi tugas, meninjau, dan melapor; bagian yang belum selesai dilaporkan apa adanya |
| Persetujuan | tindakan berisiko menunggu, dan tugas berlanjut setelah disetujui |
| Halaman MCP: Filesystem, Sequential Thinking, Context7 | tersambung dengan 13, 1, dan 2 alat |
| Tombol EN/ID dan tema, semua halaman di menu | berganti tanpa muat ulang; halaman baru mulai dari atas |

## 4. Belum diuji
- Kanal ke luar (Telegram, e-mail, dan lainnya): butuh akun, tidak dicoba.
- Perangkat ARM64 dan RISC-V sungguhan; uji di atas memakai QEMU x86_64.
