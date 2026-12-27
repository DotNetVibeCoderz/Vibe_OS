# Bootable OS Installer (*Pasang Buitenzorg*)

**English** · [Bahasa Indonesia](installer.id.md) · ← Back to [Documentation](README.md)

Buitenzorg OS ships with a single **hybrid bootable installer ISO** (`dist/buitenzorg-installer.iso`) that works on **USB flash drives**, **optical CDs**, and **virtual machines** (QEMU, VirtualBox, VMware, Hyper-V) under both **UEFI** and **Legacy BIOS** firmware.

| | |
|---|---|
| ![Installer welcome screen](img/installer-welcome.png) | ![Disk partitioning and multi-boot detection](img/installer-disk.png) |
| **Step 1 — Welcome & Language** (`bz.live=pasang` auto-launch) | **Step 2 — Disk, Partitions & Multi-boot Windows detection** |
| ![Account and theme selection](img/installer-account.png) | ![Animated feature showcase during installation](img/installer-install.png) |
| **Step 3 — Account, Time Zone & Desktop Theme** | **Step 5 — Animated 10-slide Botanical Showcase while copying** |

---

## 1. Building the Installer ISO

The installer ISO is built automatically alongside the regular disk images by `bzimage`:

```powershell
# 1. Build all managed apps (including MTANAM.DLL)
.\scripts\build-clr-apps.ps1

# 2. Build the x86-64 kernel and all disk + installer images
cargo run --release --manifest-path kernel/bzimage/Cargo.toml -- --out dist
```

Output: `dist/buitenzorg-installer.iso` — a hybrid ISO 9660 + El Torito + MBR/UEFI-ESP image containing:
- Limine BIOS + UEFI bootloaders (`/boot/limine-*`, `/EFI/BOOT/BOOTX64.EFI`)
- Gzip-compressed kernel (`/boot/bzkernel.gz`) and complete live `/disk` RAM image (`/boot/disk.img.gz`)
- Fullscreen graphical installer (`MTANAM.DLL`) and 10 painted 1930s Bogor botanical showcase slides (`/disk/INSTALL/*.JPG`)

---

## 2. Writing to USB or Booting in a VM

### USB Flash Drive (Physical PC)
> **Disable Secure Boot** in your UEFI firmware settings before booting.

| Tool | Platform | Settings |
|---|---|---|
| **Rufus** | Windows | Select `buitenzorg-installer.iso` → when prompted, choose **DD Image mode** |
| **balenaEtcher** | Windows / macOS / Linux | Flash directly from file to USB |
| **`dd`** | Linux / macOS | `sudo dd if=dist/buitenzorg-installer.iso of=/dev/sdX bs=4M status=progress conv=fsync` |

### Virtual Machine (QEMU / VirtualBox / VMware)
Attach `dist/buitenzorg-installer.iso` as a CD-ROM and attach a blank virtual disk (at least 2 GiB, AHCI/SATA, NVMe, IDE, or virtio-blk):

```powershell
# Create an empty 4 GiB target disk
qemu-img create -f raw target.img 4G

# Boot the installer ISO (BIOS)
qemu-system-x86_64 -m 2048 -smp 2 `
  -cdrom dist/buitenzorg-installer.iso `
  -drive file=target.img,format=raw,if=virtio `
  -boot d -vga std
```

For **UEFI** testing in QEMU, add `-bios path/to/OVMF.fd`.

---

## 3. Live Boot Modes

When booting from the ISO, Limine displays a 8-second graphical boot menu:

1. **Pasang Buitenzorg OS / Install** (`bz.live=pasang`, default): Boots the live desktop from RAM and automatically launches **Pasang Buitenzorg** (`MTanam`) full-screen. Nothing touches your hard disks until you press **Pasang / Install** on step 4.
2. **Coba tanpa memasang / Try it** (`bz.live=coba`): Opens the full live Buitenzorg desktop from RAM without modifying any disk. Double-click the **Pasang OS** desktop icon whenever you are ready to install.

---

## 4. The 5-Step Graphical Installation Flow

| Step | What you configure |
|---|---|
| **1. Language (*Bahasa*)** | Instant switching between **Bahasa Indonesia** and **English**, or choose *"Try it first"* to return to the live desktop. |
| **2. Disk & Partitions** | Automatic firmware detection badge (**UEFI** or **BIOS**) and multi-boot OS detection (Windows, Linux, existing Buitenzorg). Choose:<br>• **Beside existing OS** — installs into free space without touching other partitions.<br>• **Use whole disk** — creates a clean GPT layout (BIOS boot partition + FAT32 EFI/system partition).<br>• **Arrange manually (*Atur sendiri*)** — interactive partition bar: create, resize with slider, format, or delete individual partitions (GPT and MBR). |
| **3. Account & Appearance** | Create your administrator account (`USERS.CFG`), password, time zone (`REGION.CFG`), and initial desktop theme (`DESKTOP.CFG`: Kebun Bogor, Dark, Light, Sun, Clean, Bento, Material, BeOS). |
| **4. Review (*Periksa*)** | Color-coded plan summary (red = destructive changes, green = safe creations/install, yellow = account). Toggle **Limine multi-boot loader** installation (`loader=1`/`0`). No byte is written to disk before this confirmation. |
| **5. Install (*Pasang*)** | Atomic kernel installer task (`kernel/bzkernel/src/installer.rs`): partitions → FAT32 format → file copy (excluding live-only files like `MTANAM.DLL` and `INSTALL/*`) → account/settings → Limine BIOS+UEFI multi-boot entry → byte-for-byte integrity readback. |

### Animated Feature Showcase
While files copy to your disk, a full-bleed **Ken Burns botanical slideshow** cross-fades across 10 illustrated slides covering desktop themes, Peramban browser, local AI, polyglot languages (including **Blood**), production built-in apps, media players, 8 original NES games, containers, multi-boot, and multi-device support. Use the `‹` / **Pause** / `›` buttons (or `Left` / `Space` / `Right` keys) to explore at your own pace, while the botanical stem grows along the bottom from 0% to flower at 100%.

---

## 5. Multi-Boot Support

When **Limine multi-boot** is enabled, the installer scans all attached disks (`bootmgr::scan_beside`) and generates `/boot/limine.conf` on the installed partition with entries for:
- **Buitenzorg OS**
- **Windows** (chainloaded via its EFI System Partition or MBR boot sector)
- **Linux** distributions detected on ext4 / EFI partitions

On UEFI systems, the installer registers a `Buitenzorg OS` NVRAM boot entry (`efivars::add_boot_entry`). On Legacy BIOS systems, it backs up the first 63 sectors to `/boot/MBRLAMA.BIN` and refuses to overwrite GRUB in the MBR so existing BIOS Linux installations remain safe.

---

## 6. Shell & Self-Test Reference

You can also inspect or drive the installer from the Buitenzorg shell:

```text
disk                     list detected disks and partitions
pasang                   show current installation progress
pasang info              live/installed status, firmware mode, required space
pasang mulai /ram/P.TXT  execute a text installation plan
mtanam --jendela         run the graphical installer in a resizable window
mtanam --selftest        run all automated partition, plan, and UI checks
```

> **Note on storage controllers**: Buitenzorg detects SATA/AHCI, NVMe, IDE, and virtio-blk drives. On PCs set to Intel RST/RAID mode in BIOS, switch SATA mode to **AHCI** so the disk appears.
