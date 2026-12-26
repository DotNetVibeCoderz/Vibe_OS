# Shell dan skrip shell

**Terminal** di desktop menjalankan shell bawaan Buitenzorg (`bzsh`). Rasanya
seperti shell POSIX kecil: pipe, redirect, variabel, skrip dan alias, di atas
perintah OS sendiri plus sekumpulan coreutils.

## Mengedit baris perintah

| Tombol | Fungsi |
|---|---|
| ← / → | geser kursor |
| Home / End, Ctrl+A / Ctrl+E | awal / akhir baris |
| Delete, Backspace | hapus di / sebelum kursor |
| Ctrl+U / Ctrl+K / Ctrl+W | hapus ke awal / ke akhir / kata sebelumnya |
| ↑ / ↓ | riwayat perintah (disimpan di `/disk/HISTORY.TXT`, 200 baris) |
| Tab | lengkapi nama perintah atau berkas |
| Ctrl+L / Ctrl+C | bersihkan layar / batalkan baris |
| Ctrl+V, Shift+Insert, klik kanan | tempel papan klip sistem; ganti baris di dalamnya menjalankan baris itu |
| PageUp / PageDown, roda mouse | gulir ke atas |

## Baris perintah

```sh
ls /disk | grep -i elf | sort -r | head -n 3     # pipe
echo halo > /ram/A.TXT; cat < /ram/A.TXT >> /ram/B.TXT   # redirect
mkdir /ram/X && cp /ram/A.TXT /ram/X || echo gagal       # ; && ||
X=kebun; echo "nama: $X, status $?"                      # variabel, $?
ls /disk/H*.ELF                                          # glob * ?
echo "$(ls /disk | wc -l) berkas, $(( 6 * 7 )) jawaban"  # $(perintah), $((hitung))
for f in $(ls /ram); do echo "- $f"; done                # $(...) dipecah jadi kata
ls /disk | clip; paste                                   # papan klip sistem
```

`$(perintah)` menjalankan baris perintah dan menaruh keluarannya di situ (tanpa
kutip dipecah menjadi kata, dengan kutip tetap satu string; boleh bersarang).
`$((ekspresi))` adalah aritmetika bilangan bulat: `+ - * / %`, perbandingan
`< <= > >= == !=` (1 atau 0), `&& || !`, kurung, angka dan variabel (`$X` atau
cukup `X`; yang tidak ada = 0); pembagian dengan nol menggagalkan perintah.

**Warna:** `echo -e '\e[32mhijau\e[0m biasa'` mencetak warna hijau (kutip tunggal
menjaga garis miring terbalik; `-e` juga mengenal `\n` dan `\t`); apa lagi yang
dimengerti layarnya ada di [terminal](terminal.id.md).

`sleep 5` menunggu (`0.5`, `2m`, `1h` juga bisa); `sleep` saja menidurkan
komputer. `Ctrl+C` menghentikan perintah yang menunggu, beserta skrip atau
perulangan yang memuatnya.

Kutip: `'...'` apa adanya, `"..."` mengembangkan `$NAMA`, `${NAMA}`, `$?`; `\`
meloloskan satu karakter. `PATH` (bawaan `/disk:/ram`), `PWD`, `HOME`, `USER`
dan `SHELL` sudah ada; `env`/`set`/`export NAMA=nilai`, `unset`.

**Coreutils:** `cat grep head tail wc sort uniq tee cp mv mkdir rmdir touch
find hexdump/xxd seq basename dirname true false env set export unset history
test [ clip paste`. **Sistem:** `ps`, `top` (proses menurut waktu CPU, memori,
uptime), `free` (RAM, frame, heap kernel), `uptime`, `dmesg`, `df`, `lsusb`.
Perintah lain (`ls`, `rm`, `kill`, `run`, `bz`, `ipconfig`, `ping`, `theme`,
...) ada di `help`.

**Papan klip:** satu teks yang dipakai bersama oleh Terminal dan semua app
(Ctrl+C / X / V di kotak teks dan di Studio). `clip TEKS` atau `... | clip`
menyalin, `paste` mencetaknya, Ctrl+V menempelkannya di baris perintah.

## Tab dan job

**Tab.** Satu jendela Terminal menampung sampai 8 sesi. Masing-masing punya
riwayat keluaran, baris input, direktori kerja, dan variabelnya sendiri; riwayat
perintah dipakai bersama.

| Tombol / perintah | |
|---|---|
| Ctrl+T, `+`, `tab new` | tab baru |
| Ctrl+Tab / Ctrl+Shift+Tab, klik, `tab N` | tab berikutnya / sebelumnya, tab N |
| Ctrl+D di baris kosong, `exit`, ×, `tab close` | tutup tab, beserta program di depannya |
| `tab` | daftar tab |

**Job.** Program yang dijalankan dari sebuah tab (`run hello`, atau cukup
`hello`) adalah *job* tab itu, dan apa yang dicetaknya muncul di tab itu.

| | |
|---|---|
| `run X` | di depan: prompt menunggu sampai X selesai; **Ctrl+C** menghentikannya, **Ctrl+Z** membiarkannya jalan di latar belakang |
| `run X &` | latar belakang: prompt langsung kembali (`[1] 1004`); tab memberi tahu `[1]  Selesai (kode 0)` saat selesai |
| `jobs` | job tab ini, yang berjalan maupun selesai, dengan kode keluarnya |
| `fg [%N]` | tunggu lagi job yang berjalan (yang terbaru bila tanpa argumen); papan ketik kembali kepadanya |
| `kill %N` | hentikan job N |

Program di depan membaca yang diketik (`Console.ReadLine`, `scanf`,
`bz.readLine`) dan menerima berkas atau keluaran perintah lain: `sort < A.TXT`,
`ls | program`. Program yang membuka jendela pindah sendiri ke latar belakang.
Boot self-test menjalankan semuanya lewat penekanan tombol
(`MILESTONE: TERMINAL TABS OK`).

**Konsol** (`run mkonsol`, Mulai > Utilitas) menampilkan terminal yang sama di
dalam sebuah app, dengan panel untuk warna dan huruf. Tampilan terminal,
tombolnya, dan apa yang bisa dilakukan program di dalamnya:
[terminal](terminal.id.md).

## Alias dan `which`

```sh
alias lsd='ls /disk'      # definisikan
lsd | grep -c ELF         # kata pertama tiap tahap pipe diganti
alias                     # daftar;  unalias lsd  /  unalias -a
which lsd cat ls hello    # alias, bawaan, skrip, paket atau program
```

## Skrip

Skrip adalah berkas teks berakhiran `.sh` (huruf besar atau kecil; nama
panjang juga bisa, `backup-harian.sh`).
Jalankan dengan `sh FILE [arg]`, `source FILE` / `. FILE`, atau cukup namanya:
path (`/disk/BUILD.SH`, `./BUILD.SH`) atau `build` bila `BUILD.SH` ada di
folder `$PATH`.

```sh
# /disk/SALAM.SH -- sapa setiap argumen
if [ $# -eq 0 ]; then
    echo "pakai: salam NAMA..."
    exit 1
fi
for nama in $@; do
    echo "Halo, $nama!"
done
touch /ram/BUSY
while test -f /ram/BUSY; do
    echo "bekerja..."
    rm /ram/BUSY
done
```

* `$0`..`$9`, `$#`, `$@` (satu kata per argumen, juga di dalam `"$@"`).
* `if CMD; then ...; elif CMD; then ...; else ...; fi`,
  `for X in KATA; do ...; done` (tanpa `in`: argumen skrip),
  `while CMD; do ...; done`, `exit [N]`, komentar `#`; beberapa pernyataan
  dalam satu baris dipisah `;`.
* Kondisi adalah perintah; `test` / `[ ]` mengenal `-e -f -d PATH`,
  `-z -n STR`, `A = B`, `A != B`, `N -eq -ne -lt -le -gt -ge M`, `!`, `-a`, `-o`.
* **Fungsi:** `nama() { ...; }` atau `function nama { ...; }`, dalam satu
  baris atau beberapa; dipanggil seperti perintah dengan `$1`..`$9`, `$#`,
  `$@` sendiri; `return [N]` keluar dari fungsi; rekursi jalan (8 tingkat:
  fungsi dan skrip berbagi batas sarang). `functions` menampilkan daftarnya;
  `type NAMA` membedakan fungsi dari perintah. Simpan fungsi Anda di
  `/disk/PROFILE.SH`.

```sh
fakt() {
    if [ $1 -le 1 ]; then echo 1; return 0; fi
    echo $(( $1 * $(fakt $(( $1 - 1 ))) ))
}
fakt 5          # 120
```

* **`local NAMA[=nilai]`** di dalam fungsi (atau skrip) mengembalikan nilai
  variabel sebelumnya -- atau menghapusnya -- saat fungsi selesai.
* **`case KATA in pola) ...;; esac`**: pola memakai `*` dan `?`, `a|b`
  berarti salah satu, pola berkutip dibaca harfiah, `$X` di dalam pola
  diperluas; yang pertama cocok dijalankan, `*)` menangkap sisanya.
* **Here-document:** `cat <<EOF` mengirim baris-baris berikutnya, sampai baris
  `EOF`, ke input perintah; `$X`, `$(cmd)` dan `$((..))` diperluas kecuali
  pembatasnya berkutip (`<<'EOF'`); `<<-EOF` membuang tab di awal baris. Di
  skrip (beberapa baris), bukan di satu baris yang diketik.

```sh
case $1 in
  start|mulai) echo memulai ;;
  *.TXT)       cat $1 ;;
  *)           echo "tidak dikenal: $1" ;;
esac
```

**Batas:** skrip berjalan di task kernel milik desktop, jadi satu run paling
banyak 20.000 pernyataan dan satu `while` paling banyak 5.000 putaran; skrip
yang lepas kendali berhenti dengan pesan, bukan membekukan desktop. Skrip boleh
memanggil skrip lain sampai 8 tingkat.

## Layanan, antarmuka, remote desktop, aplikasi saat mulai

| Perintah | Fungsinya |
|---|---|
| `layanan`, `layanan on\|off NAMA` | daftar layanan, atau nyalakan/matikan `ssh`, `vnc`, `rdp`, `deploy`, `firewall` |
| `antarmuka`, `antarmuka on\|off NAMA` | daftar antarmuka I/O, atau nyalakan/matikan `jaringan`, `wifi`, `speaker`, `mikrofon`, `usb-disk`, `serial` |
| `vnc password "..."`, `vnc on\|off`, `rdp on\|off`, `remote` | remote desktop |
| `startup`, `startup add\|remove APP` | aplikasi yang berjalan setelah masuk desktop |

Semua pengaturan ini diingat untuk boot berikutnya. Pengaturan > Layanan
punya sakelar yang sama. Lihat [remote-desktop.id.md](remote-desktop.id.md).

## Profil saat mulai

`/disk/PROFILE.SH` dijalankan setiap kali Terminal dibuka — tempat untuk alias
dan variabel Anda:

```sh
alias ll='ls /disk'
alias h='history'
EDITOR=editor
```

Implementasi: `kernel/bzkernel/src/shell.rs` (parsing, pipe), `bzsh.rs`
(alias, skrip, `which`), `coreutils.rs`, `terminal.rs` (edit baris, riwayat,
pelengkapan).

---

← [Indeks dokumentasi](README.id.md) · *Buitenzorg OS — dibuat oleh Gravicode Studios, dipimpin Kang Fadhil.*
