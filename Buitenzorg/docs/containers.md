# Containers

A container ("wadah") runs programs in a copy of the system of their own. They see
the system's programs, libraries and fonts, and nothing of yours: not your files,
accounts, keys, other apps' data, other disks or running programs. What they write,
change or delete stays in the container. Use one to try a program you do not trust,
to run the same program twice with separate settings, or to put a limit on one that
takes too much memory or CPU.

```text
wadah coba mnotes                         # once: gone as soon as the program ends
wadah buat kerja                          # a container that stays
wadah jalan kerja mnotes                  # run a program in it
wadah isi kerja                           # what changed in it
wadah hapus kerja                         # delete it with everything in it
```

A window that belongs to a container has its name in front: `[kerja] Catatan`.

## What it may do

The default is strict: no network, 512 MiB of memory, 32 programs, 256 MiB of disk,
sound allowed. Options go with `buat`, `coba` and `atur` (change later):

| option | meaning |
|---|---|
| `--net=on`, `--net=off` | the network, or none |
| `--net=api.github.com,quran.com` | only these hosts and their subdomains |
| `--mem=MIB` | memory of all its programs together |
| `--cpu=PERCENT` | share of one CPU; `50` is half a CPU, `200` two |
| `--proses=N` | programs at once |
| `--cakram=MIB` | how much it may write |
| `--izin=audio,microphone,devices,ai.llm,ai.cloud` | permissions; this list replaces the old one |
| `--lihat=/disk/MUSIK` | show it a folder or file, read-only |
| `--bagi=/disk/PROYEK` | share a folder, read and write |
| `--berkas` | show it all your files on `/disk`, read-only |
| `--klip` | share the clipboard |

`0` means no limit. Changing settings, accounts, packages and other programs is never
allowed inside, and the system's secrets (accounts, Wi-Fi and SSH keys, the vault,
logs) cannot be shared.

```text
wadah buat uji --net=quran.com --mem=256 --cpu=50
wadah atur uji --lihat=/disk/MUSIK
wadah info uji                            # limits, use so far, programs
wadah jeda uji ; wadah lanjut uji         # freeze it, let it go on
wadah stop uji                            # end its programs, keep the files
```

## Files

```text
wadah masuk kerja DATA.CSV /disk/DATA.CSV     # copy a file in
wadah ambil kerja /disk/HASIL.TXT .           # copy a file out
wadah salin kerja cadangan                    # a copy, also as a backup
wadah reset kerja                             # empty again, settings kept
```

`wadah isi` marks each file: `+` new, `~` replaces a system file, `-` deleted.

The programs see `/disk` as two layers: the container's own (`/disk/WADAH/NAME/DISK`)
over the system. Reading falls through to the system; writing goes to the container's
layer, and appending to a system file copies it there first. Deleting a system file
hides it. `/ram` is a folder of the container's own.

## Limits

- It isolates programs, not kernels: all containers share this kernel, the screen, the
  sound and the settings they may read. For another kernel there are
  [virtual machines](ai-power.md).
- These are not Docker or OCI images: Buitenzorg does not run Linux programs.
- Memory counts what programs allocate and their code, not windows or buffers in the
  kernel.
- `--net=HOST` works through the name service. A program that connects to an address
  without looking up its name is refused; a host whose address is shared with others
  (a CDN) lets those through too. Listening and UDP need `--net=on`.
- A folder that came with the system cannot be renamed inside.
- A package (`bz install`) is installed in the system, not in one container; run it in
  one with `wadah jalan`. Its own permissions still apply.

Implementation: `kernel/bzkernel/src/container.rs`. `MILESTONE: WADAH OK` at every
self-test boot: a ring-3 program (`userland/rust/cage.rs`) tries 46 operations from
inside, then the CPU limit and the pause are measured.
