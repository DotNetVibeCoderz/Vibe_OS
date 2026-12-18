# Boot manager: Buitenzorg next to Windows or Linux

The UEFI image boots through **Limine** (`buitenzorg-limine-uefi.img`, made when
`scripts/fetch-limine.*` ran before the build). Limine shows a menu and can start
another EFI program. The `boot` command adds every other operating system
Buitenzorg finds to that menu, so each start can choose which one runs.

## Using it

```text
$ boot scan
Windows Boot Manager       /hd0/EFI/Microsoft/Boot/bootmgfw.efi  guid b2e00000-0000-4000-8000-0000000000b0
'boot apply' menuliskannya ke menu boot
$ boot apply
menu boot: 2 entri (1 sistem lain), timeout 5 s
$ boot
* 1. Buitenzorg OS
  2. Windows Boot Manager
timeout 5 s; 'boot scan' mencari sistem lain
```

| Command | What it does |
|---|---|
| `boot` / `boot list` | The menu's entries; `*` marks the one started when nobody chooses |
| `boot scan` | Looks for other systems; changes nothing |
| `boot apply` | Writes what `scan` found into the menu (run it again after installing another OS) |
| `boot clear` | Removes those entries again |
| `boot timeout N` | Shows the menu for N seconds (0 = start the default at once) |
| `boot default N` / `boot default NAME` | Which entry starts when nobody chooses |

With other systems in the menu and a timeout of 0, `apply` sets 5 seconds, so
the menu can be seen; `clear` sets it back to 0.

## What it finds

Every partition of the other disks is mounted read-only at boot (`/hd0`,
`/hd0-2`, ...; `mount` lists them). `scan` looks on each **GPT** partition for:

| Entry | Loader |
|---|---|
| Windows Boot Manager | `EFI/Microsoft/Boot/bootmgfw.efi` |
| Ubuntu, Debian, Fedora, Linux Mint | `EFI/<name>/shimx64.efi`, else `grubx64.efi` |
| openSUSE | `EFI/opensuse/shim.efi`, else `grub.efi` |
| systemd-boot | `EFI/systemd/systemd-bootx64.efi` |
| GRUB | `EFI/grub/grubx64.efi`, `EFI/arch/grubx64.efi` |
| rEFInd | `EFI/refind/refind_x64.efi` |
| EFI (`hdN`) | `EFI/BOOT/BOOTX64.EFI`, only when none of the above is there |

On ARM64 and RISC-V the names end in `aa64` / `riscv64` instead of `x64`. A
partition carrying `BZDISK.ID` (another Buitenzorg) is skipped.

Each entry is written as

```text
/Windows Boot Manager
    comment: /EFI/Microsoft/Boot/bootmgfw.efi (/hd0)
    protocol: efi
    path: guid(<partition GUID>):/EFI/Microsoft/Boot/bootmgfw.efi
```

between two marker lines in `/disk/EFI/BOOT/limine.conf`. Nothing outside them
changes. The partition GUID is the only name for another disk that stays the
same when disks are added or the firmware numbers them differently; that is why
MBR disks are not offered.

## Limits

- Only on the Limine image. The BIOS and plain UEFI images boot through the
  `bootloader` crate, which has no menu: `boot` says so. Use the firmware's own
  boot menu there (F12 on most PCs).
- Secure Boot: Limine is not signed, so Secure Boot must be off. Windows and the
  shims start fine from Limine with it off.
- A BitLocker-encrypted Windows may ask for its recovery key the first time it is
  started by another loader.
- Tested in QEMU with OVMF only (below), not yet on a PC with Windows or Linux
  installed.

## The test

`bzimage` builds `dist/otheros-gpt.img`: a GPT disk (protective MBR, both
headers with their CRCs) whose EFI System Partition holds
`userland/efi/otheros.rs` -- a 3 KB UEFI program that prints
`OTHER OS BOOTED` and turns the machine off -- as
`EFI/Microsoft/Boot/bootmgfw.efi`. It needs the `x86_64-unknown-uefi` target
(listed in `kernel/rust-toolchain.toml`).

- `bootmgr::self_test` (self-test boot, every architecture) builds a GPT disk in
  memory, scans it, and checks the generated menu: written, the same when
  applied twice, removable -> `MILESTONE: BOOT MANAGER OK`.
- Smoke `[bootmgr]` boots the Limine image normally with that disk as the second
  drive, types `boot scan`, `boot apply`, `boot default 2` and `restart` over
  serial, and requires Limine to start the other program.
