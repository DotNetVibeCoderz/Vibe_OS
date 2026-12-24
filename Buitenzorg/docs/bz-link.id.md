# bz-link: bekerja dengan perangkat yang sedang berjalan dari PC

CLI `bz` di PC berbicara dengan Buitenzorg OS yang sedang berjalan lewat
jaringan: menjalankan perintah shell, menyalin berkas dua arah, membaca log,
dan men-deploy app atau skrip agar langsung jalan — tanpa membangun ulang
image disk, tanpa restart.

```text
PC                                         Buitenzorg OS
bz deploy GAME.JS   ── BZDP lewat UDP ─▶   /disk/GAME.JS, lalu `run /disk/GAME.JS`
bz logs -f          ◀── log konsol ────    print(...), [app] ..., [deploy] ...
```

## 1. Nyalakan (di perangkat)

Di Terminal:

```text
deploy on 1234
```

Empat angka itu adalah kode pairing yang wajib dibawa setiap permintaan (tanpa
angka, OS memilihkan dan menampilkannya). Layanan lalu tetap aktif setelah
restart sampai `deploy off` (`/disk/DEPLOY.CFG`). `deploy` saja menampilkan
status, alamat dan kodenya.

Defaultnya mati: tidak ada yang mendengarkan sampai seseorang di perangkat
menyalakannya.

## 2. Hubungkan (di PC)

```powershell
dotnet run --project sdk\bz -- device connect 192.168.1.50 1234
```

`bz` mengingat perangkatnya di `~/.bz/device.json` (atau pakai variabel
lingkungan `BZ_DEVICE=host[:port]` dan `BZ_CODE=1234`). Di QEMU, teruskan port
lalu hubungkan ke mesin sendiri:

```powershell
qemu-system-x86_64 ... -netdev user,id=n0,hostfwd=udp::7070-:7070 -device e1000,netdev=n0
bz device connect 127.0.0.1 1234
```

## 3. Perintah

| Perintah | Fungsi |
|---|---|
| `bz device` | menyapa: arsitektur, alamat |
| `bz deploy BERKAS` | unggah ke `/disk` lalu jalankan: `.ELF` `.DLL` `.JS` `.TS` `.PY` `.CSX` → `run`, `.SH` → `sh`, `.bzpkg` → `bz install` lalu paketnya; kemudian menampilkan log perangkat selama 5 dtk (`--follow N`, `--no-run`, `--as NAMA.EXT`) |
| `bz deploy FOLDER` | folder proyek (`app.manifest` + `package/`) di-`bz pack` dulu, lalu di-deploy sebagai paket |
| `bz run BARIS` | menjalankan satu baris shell di perangkat dan mencetak output-nya; status keluar mengikuti perintahnya (`bz run "ls /disk"`) |
| `bz shell` | shell interaktif di perangkat (setiap baris seperti `bz run`; `exit` keluar) |
| `bz push LOKAL /disk/NAMA.EXT` | unggah berkas (`/disk/` memakai nama lokal) |
| `bz pull /disk/NAMA.EXT [LOKAL]` | unduh berkas |
| `bz ls [/disk]` | daftar isi folder |
| `bz logs [-f]` | log konsol perangkat (`-f` mengikutinya) |
| `bz kill PID` | hentikan proses (`bz run ps` mendaftarnya) |
| `bz prof APP [arg] [--seconds N]` | memprofil program di perangkat, mencetak fungsi terpanas ([Debugging](debugging.id.md)) |
| `bz deploy BERKAS\|FOLDER --watch` | deploy, lalu ulangi setiap kali disimpan di PC: skrip UI berjalan dengan `--watch` dan **dimuat ulang di jendelanya**; program atau paket dihentikan lalu dijalankan lagi; log perangkat mengalir (Ctrl+C mengakhiri; `--watch-seconds N` berhenti setelah N dtk) |
| `bz debug --remote BERKAS.js\|ts\|py\|csx` | debugger konsol tanpa VS Code: merekam jalannya skrip di perangkat, lalu `n`/`p` maju/mundur per henti, `c` lanjut ke breakpoint berikutnya (`b BARIS`, `--break 5,8`), `v` variabel, `bt` call stack, `o` keluaran sejauh ini, `l` kode di sekitar baris, `q` keluar |
| `bz debug --remote APP` | sama untuk program native: setiap perintah ke `dbg` perangkat (`break NAMA`, `step`, `regs`, `bt`, `mem ALAMAT`); `c` sampai henti berikutnya, `q` menghentikan program |
| `bz dap` | server Debug Adapter Protocol untuk VS Code: breakpoint di skrip dan program native di perangkat ([Debugging](debugging.id.md#-vs-code-breakpoint-di-perangkat-yang-berjalan-bz-dap)) |
| `bz lsp` | server bahasa untuk editor (tanpa perangkat): pelengkapan kode, tanda tangan, dan keterangan API Buitenzorg di `.js`, `.ts`, `.py`, `.csx`, `.cs`. Dipakai ekstensi VS Code; editor LSP lain juga bisa |

Nama berkas di perangkat berformat FAT 8.3 (`GAME.JS`, `HELLO.ELF`); `bz
deploy` memendekkan nama yang lebih panjang.

Satu putaran lengkap:

```powershell
bz deploy halo.js
# halo.js -> /disk/HALO.JS (377 bytes, 174 ms)
# app '/disk/HALO.JS' berjalan (pid 1000)
# -- device log for 5 s --
# halo.js: mulai di perangkat
```

![App yang di-deploy dari PC](img/bz-deploy.png)

## Protokolnya

BZDP v1 (`kernel/bzkernel/src/deploy.rs`): UDP port 7070, satu datagram per
permintaan, stop-and-wait dengan pengulangan, little-endian; balasan membawa
nomor urut permintaan, dan permintaan yang diulang mendapat balasan tersimpan
(balasan yang hilang tidak pernah menjalankan perintah dua kali). Operasi:
HELLO, BEGIN/DATA/END (unggah per 1 KiB, dicek CRC-32 sebelum berkas ditulis),
RUN, EXEC + OUTPUT (output perintah), LOG, KILL, LIST, READ. Kliennya dipakai
bersama oleh `bz` dan Magic App Generator
(`tools/MagicAppGen/Services/BzdpClient.cs`; `MagicAppGen --bzdp-selftest`
mengujinya terhadap perangkat palsu).

## Transport, log per aplikasi, audit

**Tiga transport, perintah yang sama:** `192.168.1.50[:7070]` = UDP
(bawaan); `tcp://192.168.1.50:7070` = TCP (port 7070 juga); `serial://COM5[@115200]`
= serial, **COM2** perangkat (PC saja; papan ARM64/RISC-V hanya punya satu
UART, yaitu konsol). Di QEMU, COM2 adalah `-serial` kedua: `-serial
tcp:127.0.0.1:4557,server=on,wait=off`, lalu `BZ_DEVICE=tcp://127.0.0.1:4557`.
Lewat TCP dan serial paketnya dibungkus `"BZ" | panjang u16 | paket | CRC-32`.
END kini membawa CRC-32 **dan SHA-256** berkas; keduanya diperiksa sebelum
ditulis.

**`bz logs APP [-f]`:** apa yang dicetak satu program (8 KiB terakhir, juga
setelah selesai; `logs` di perangkat mendaftarnya).

**Audit log:** setiap berkas yang ditulis, RUN, EXEC, KILL, dan kode pairing
yang ditolak disimpan beserta waktu dan pengirimnya di `/disk/DEPLOY.LOG`
(di bawah 64 KiB); `deploy log [N]` menampilkan baris terakhir.

## Batasan

- **Kecepatan:** sekitar 20 KB/dtk di QEMU — perangkat menjawab satu
  permintaan per putaran loop desktop. Cukup untuk app dan skrip; lambat untuk
  aset besar.
- **Keamanan:** kode pairing adalah satu-satunya pemeriksaan, dan lalu
  lintasnya tidak dienkripsi. Pakai di jaringan yang dipercaya, lalu matikan
  setelahnya. Untuk shell terenkripsi pakai `ssh on` (lihat panduan shell).
- SHA-256 membuktikan berkas tiba utuh, bukan siapa pengirimnya; kode
  pairing tetap satu-satunya pemeriksaan identitas.
