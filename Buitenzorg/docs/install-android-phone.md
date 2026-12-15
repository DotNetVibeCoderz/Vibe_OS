# Buitenzorg OS on a used Android phone

*Indonesian: [install-android-phone.id.md](install-android-phone.id.md)*

**Status (2026-12-15): ready to try, untried on a phone.**

Buitenzorg's ARM64 kernel (`dist/kernel8.img`) is a Linux arm64 Image, the
same format as an Android kernel, so a phone's bootloader can start it.
`bzimage bootimg` packs it as an Android `boot.img`, and `fastboot boot` runs
that image from RAM. Your phone's Android is not touched.

Every step below has been run under QEMU, with QEMU standing in for the
phone's bootloader. None has been run on a real phone yet. The first boot on
a real phone is the next step, and it may need fixes.

## What works and what does not

| Part | On a phone | State |
|---|---|---|
| Screen | The display the bootloader leaves on, described in the Device Tree as a `simple-framebuffer` | ✓ Read from the tree. Formats `a8r8g8b8`, `x8r8g8b8`, `a8b8g8r8`, `x8b8g8r8` and `r8g8b8` work. `r5g6b5` is refused and logged. |
| `/disk` | The boot image's ramdisk: Buitenzorg's /disk as a FAT image | ✓ Mounted read-write. Changes are lost at power-off. |
| Memory | `/reserved-memory` (modem, TrustZone, display) and `/memreserve/` | ✓ Never handed out. `no-map` regions are also removed from the kernel's own mapping, in 2 MiB blocks. |
| Serial log | Qualcomm UARTDM (MSM8916) or GENI (SDM845 and later) debug UART | Transmit only. Written after U-Boot's drivers; never tried. |
| Interrupts and timer | GIC-400 / `qcom,msm-qgic2`, GICv3, the arch timer | ✓ The same code QEMU runs. |
| Touch screen | Focaltech / Goodix / Synaptics over I2C | ✗ No driver yet. |
| USB OTG keyboard and mouse | DWC3 in host mode (an xHCI underneath) | ✗ No driver yet. The xHCI driver exists. A host-mode switch and the PMIC's 5 V supply are missing. |
| Internal storage | eMMC / UFS | ✗ No driver yet, so /disk lives in RAM. |
| Battery, Wi-Fi, modem, camera | | ✗ |

So the first boot of a phone should show the Buitenzorg desktop (Saku shell)
on its screen, with no way to touch it yet. Touch and USB keyboard support
come next.

## Which phones

Pick a phone whose chip has good mainline Linux support. The postmarketOS
wiki lists them, with each phone's state.

1. **Qualcomm Snapdragon 410 (MSM8916)**: the best start. These phones are
   cheap second-hand, and the **lk2nd** bootloader brings `fastboot` and a
   framebuffer. Models: Samsung Galaxy A3 / A5 / J5 (2015), Xiaomi Redmi 2,
   Wileyfox Swift, BQ Aquaris X5, Motorola Moto G4 Play.
2. **Qualcomm Snapdragon 845 (SDM845)**: faster. Models: Xiaomi Poco F1,
   OnePlus 6 / 6T.
3. **Avoid** MediaTek phones (most cheap Oppo, Vivo, Realme and Infinix
   models), recent Exynos phones and Huawei. Their bootloaders often cannot be
   unlocked, and Linux supports them poorly.

## Making the boot image

`bzimage bootimg` needs your phone's Device Tree (`.dtb`). Take the mainline
one, as postmarketOS builds it. For example, `msm8916-samsung-a5u-eur.dtb`
comes from the `linux-postmarketos-qcom-msm8916` package, and
`sdm845-xiaomi-beryllium-tianma.dtb` from `linux-postmarketos-qcom-sdm845`.

Android's own vendor DTB does not describe the hardware the way Buitenzorg
reads it.

```bash
cd kernel && cargo run --release -p bzimage -- --out ../dist     # kernel8.img + dist/buitenzorg-phone-disk.img
# MSM8916 through lk2nd: Image.gz with the tree appended, header v0
target/release/bzimage bootimg --preset msm8916 --dtb msm8916-samsung-a5u-eur.dtb -o ../dist/a5-boot.img
# SDM845 through ABL: header v2 with the tree in its own section
target/release/bzimage bootimg --preset sdm845 --dtb sdm845-xiaomi-beryllium-tianma.dtb -o ../dist/poco-boot.img
```

- **Options:** `--header 0|2`, `--pagesize`, `--base` / `--kernel-offset` /
  `--ramdisk-offset` / `--tags-offset` / `--dtb-offset` (hex), `--raw` (no
  gzip), `--cmdline "bz.profile=phone ..."`, `--no-ramdisk`.
- **Presets:** each preset is a starting point. Compare it with your phone's
  pmOS `deviceinfo`. The MSM8916 preset puts the ramdisk 256 MiB above the
  base, past the regions MSM8916 reserves at +96 to +200 MiB. The /disk image
  is about 70 MB, so the usual +16 MiB would overlap them.
- **Check the image:** `bzimage bootimg --unpack IMG DIR` writes its parts and
  checks its SHA-1 id.

## Booting it (from RAM, Android stays)

1. **Unlock the bootloader.** On most phones this is
   `fastboot flashing unlock` (older ones: `fastboot oem unlock`). Xiaomi
   phones need the Mi Unlock tool. **Unlocking erases all data on the
   phone.**
2. **MSM8916 only:** flash lk2nd once, following the postmarketOS wiki page
   for your phone. It replaces the boot partition, not Android's system.
3. Start the phone in fastboot mode, then run
   `fastboot boot dist/a5-boot.img`.
4. Restart the phone to go back to Android.

The kernel's log goes to the debug UART, which on most phones means test pads
or a special cable. Without one, the screen is what shows whether it started.

## Trying it without a phone

The smoke step `[phone-bootimg]` does this. It is in both smoke scripts, in
the aarch64 step:

```bash
qemu-system-aarch64 -M virt,gic-version=3,dumpdtb=virt.dtb -cpu cortex-a72 -m 1G
bzimage phone-dtb virt.dtb phone.dtb --fb 0x7c000000 720x1280     # what lk2nd / ABL add
bzimage bootimg --preset qemu --dtb phone.dtb -o boot.img
bzimage bootimg --unpack boot.img parts
qemu-system-aarch64 -M virt,gic-version=3 -cpu cortex-a72 -m 1G -kernel parts/Image \
    -initrd parts/ramdisk.img -dtb parts/board.dtb -append "$(cat parts/cmdline.txt)"
```

Without ramfb or a disk, the kernel draws into the bootloader's framebuffer
and mounts /disk from the ramdisk. The smoke step reads the framebuffer back
with `pmemsave` to check this.

![The Saku shell in a simple-framebuffer, booted from a boot.img (QEMU)](img/phone/bootimg-simplefb.png)
