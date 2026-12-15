# Buitenzorg OS di HP Android bekas

*English: [install-android-phone.md](install-android-phone.md)*

**Status (2026-12-15): siap dicoba, belum pernah dijalankan di HP sungguhan.**

Kernel ARM64 Buitenzorg (`dist/kernel8.img`) berformat Linux arm64 Image,
sama dengan kernel Android, jadi bootloader HP bisa menjalankannya.
`bzimage bootimg` membungkusnya menjadi `boot.img` Android, dan
`fastboot boot` menjalankan image itu dari RAM. Android di HP Anda tidak
tersentuh.

Semua langkah di bawah sudah dijalankan di QEMU, dengan QEMU berperan sebagai
bootloader HP. Belum ada yang dijalankan di HP sungguhan. Boot pertama di HP
sungguhan adalah langkah berikutnya, dan mungkin masih butuh perbaikan.

## Yang sudah dan belum jalan

| Bagian | Di HP | Status |
|---|---|---|
| Layar | Tampilan yang dibiarkan menyala oleh bootloader, dicatat di Device Tree sebagai `simple-framebuffer` | ✓ Dibaca dari tree. Format `a8r8g8b8`, `x8r8g8b8`, `a8b8g8r8`, `x8b8g8r8` dan `r8g8b8` jalan. `r5g6b5` ditolak dan dicatat di log. |
| `/disk` | Ramdisk di boot image: /disk Buitenzorg sebagai image FAT | ✓ Dipasang baca-tulis. Perubahan hilang saat HP mati. |
| Memori | `/reserved-memory` (modem, TrustZone, layar) dan `/memreserve/` | ✓ Tidak pernah dibagikan. Wilayah `no-map` juga dicabut dari pemetaan kernel sendiri, per blok 2 MiB. |
| Log serial | UART debug Qualcomm: UARTDM (MSM8916) atau GENI (SDM845 ke atas) | Hanya kirim. Ditulis mengikuti driver U-Boot; belum pernah dicoba. |
| Interupsi dan timer | GIC-400 / `qcom,msm-qgic2`, GICv3, arch timer | ✓ Kode yang sama dengan yang dijalankan di QEMU. |
| Layar sentuh | Focaltech / Goodix / Synaptics lewat I2C | ✗ Belum ada driver. |
| Keyboard dan mouse USB OTG | DWC3 mode host (di dalamnya xHCI) | ✗ Belum ada driver. Driver xHCI sudah ada. Yang kurang: peralihan ke mode host dan catu 5 V dari PMIC. |
| Penyimpanan internal | eMMC / UFS | ✗ Belum ada driver, jadi /disk ada di RAM. |
| Baterai, Wi-Fi, modem, kamera | | ✗ |

Jadi boot pertama di HP seharusnya menampilkan desktop Buitenzorg (shell Saku)
di layarnya, tetapi layarnya belum bisa disentuh. Dukungan layar sentuh dan
keyboard USB menyusul.

## HP yang cocok

Pilih HP yang chipnya didukung baik oleh Linux mainline. Wiki postmarketOS
mendaftarnya, lengkap dengan status tiap HP.

1. **Qualcomm Snapdragon 410 (MSM8916)**: paling cocok untuk mulai. HP-nya
   murah di pasar bekas, dan bootloader **lk2nd** menyediakan `fastboot` serta
   framebuffer. Contoh: Samsung Galaxy A3 / A5 / J5 (2015), Xiaomi Redmi 2,
   Wileyfox Swift, BQ Aquaris X5, Motorola Moto G4 Play.
2. **Qualcomm Snapdragon 845 (SDM845)**: lebih kencang. Contoh: Xiaomi Poco
   F1, OnePlus 6 / 6T.
3. **Hindari** HP MediaTek (kebanyakan Oppo, Vivo, Realme dan Infinix murah),
   HP Exynos keluaran baru, dan Huawei. Bootloader-nya sering tidak bisa
   dibuka, dan dukungan Linux-nya minim.

## Membuat boot image

`bzimage bootimg` butuh Device Tree (`.dtb`) HP Anda. Ambil versi mainline
seperti yang dibangun postmarketOS. Contohnya, `msm8916-samsung-a5u-eur.dtb`
dari paket `linux-postmarketos-qcom-msm8916`, dan
`sdm845-xiaomi-beryllium-tianma.dtb` dari `linux-postmarketos-qcom-sdm845`.

DTB bawaan vendor Android tidak menggambarkan perangkat keras dengan cara yang
dibaca Buitenzorg.

```bash
cd kernel && cargo run --release -p bzimage -- --out ../dist     # kernel8.img + dist/buitenzorg-phone-disk.img
# MSM8916 lewat lk2nd: Image.gz dengan tree ditempel di belakang, header v0
target/release/bzimage bootimg --preset msm8916 --dtb msm8916-samsung-a5u-eur.dtb -o ../dist/a5-boot.img
# SDM845 lewat ABL: header v2, tree di bagian tersendiri
target/release/bzimage bootimg --preset sdm845 --dtb sdm845-xiaomi-beryllium-tianma.dtb -o ../dist/poco-boot.img
```

- **Opsi:** `--header 0|2`, `--pagesize`, `--base` / `--kernel-offset` /
  `--ramdisk-offset` / `--tags-offset` / `--dtb-offset` (heksadesimal),
  `--raw` (tanpa gzip), `--cmdline "bz.profile=phone ..."`, `--no-ramdisk`.
- **Preset:** setiap preset hanya titik awal. Cocokkan dengan `deviceinfo`
  pmOS untuk HP Anda. Preset MSM8916 menaruh ramdisk 256 MiB di atas base,
  melewati wilayah yang dicadangkan MSM8916 di +96 sampai +200 MiB. Image
  /disk berukuran sekitar 70 MB, jadi posisi biasa (+16 MiB) akan
  menabraknya.
- **Memeriksa image:** `bzimage bootimg --unpack IMG DIR` menulis bagian-bagian
  image dan memeriksa id SHA-1-nya.

## Menjalankan (dari RAM, Android tetap ada)

1. **Buka kunci bootloader.** Di kebanyakan HP perintahnya
   `fastboot flashing unlock` (HP lama: `fastboot oem unlock`). HP Xiaomi
   memakai alat Mi Unlock. **Membuka kunci menghapus semua data di HP.**
2. **Khusus MSM8916:** pasang lk2nd sekali, mengikuti halaman wiki
   postmarketOS untuk HP Anda. lk2nd menggantikan partisi boot, bukan sistem
   Android.
3. Masuk ke mode fastboot, lalu jalankan
   `fastboot boot dist/a5-boot.img`.
4. Restart HP untuk kembali ke Android.

Log kernel keluar lewat UART debug, yang di kebanyakan HP berarti titik uji
atau kabel khusus. Tanpa itu, layarlah yang menunjukkan apakah kernel sudah
jalan.

## Mencoba tanpa HP

Langkah smoke `[phone-bootimg]` melakukan ini. Langkah itu ada di kedua skrip
smoke, pada bagian aarch64:

```bash
qemu-system-aarch64 -M virt,gic-version=3,dumpdtb=virt.dtb -cpu cortex-a72 -m 1G
bzimage phone-dtb virt.dtb phone.dtb --fb 0x7c000000 720x1280     # yang ditambahkan lk2nd / ABL
bzimage bootimg --preset qemu --dtb phone.dtb -o boot.img
bzimage bootimg --unpack boot.img parts
qemu-system-aarch64 -M virt,gic-version=3 -cpu cortex-a72 -m 1G -kernel parts/Image \
    -initrd parts/ramdisk.img -dtb parts/board.dtb -append "$(cat parts/cmdline.txt)"
```

Tanpa ramfb maupun disk, kernel menggambar ke framebuffer bootloader dan
memasang /disk dari ramdisk. Langkah smoke membaca balik framebuffer itu
dengan `pmemsave` untuk memeriksanya.

![Shell Saku di simple-framebuffer, boot dari boot.img (QEMU)](img/phone/bootimg-simplefb.png)
