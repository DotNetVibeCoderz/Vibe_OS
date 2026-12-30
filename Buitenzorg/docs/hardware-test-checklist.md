# Testing the 2026-11-22 changes on real hardware

Everything below was tested in QEMU only. This is the short list that needs a
real laptop and a real Raspberry Pi 4: run it, photograph each step marked
**photo**, and send the photos (plus `BOOTLOG.TXT` if something is wrong).
Move the mouse before a photo if idle for 10 minutes: the screensaver starts after 10 idle minutes by default.

## Laptop

**Writing the stick erases it, including notes saved on it.** In PowerShell as
Administrator, from the repository root (the images in `dist/` are the ones to
test):

```powershell
.\scripts\flash-usb.ps1 -List
.\scripts\flash-usb.ps1 -DiskNumber N -Firmware uefi   # N from the list
```

Boot from the stick (UEFI) and open the Terminal.

| # | Do this | Expected |
|---|---|---|
| 1 | Move the touchpad / mouse right after the desktop appears | The pointer follows the first movement, no jump, no stray click |
| 2 | Look at the desktop for 10 s without touching it | Terminal, Welcome and Tips are solid, not see-through outlines (**photo**) |
| 3 | `gpu` | A line `vsync: pipe A frame counter, N vblanks in 100 ms` and the last line `display: vsync from Intel pipe A frame counter at 60.000 Hz ...`. If not, the `vsync:` line says why (**photo**) |
| 4 | Type the two lines under this table | `120 vsync: N ms`, N close to 2000 on a 60 Hz panel (**photo**) |
| 5 | `run crashme null`, wait for it to end, then `crash last` | Unhandled NullReferenceException, backtrace naming `Null3`, `Null2`, `Null1` (**photo**) |
| 6 | `run crashme throw`, then `crash last` | Backtrace naming `Throw2`, `Throw1` (**photo**) |
| 7 | `notify Tes halo`, then click the bell | A toast, then the action center lists it (**photo**) |
| 8 | Open and close Calculator a few times, double-click a title bar | Smooth open / close, nothing left half drawn, the window maximizes and the keys fill it; a second double-click restores it (**photo** maximized) |
| 9 | Pengaturan > Tampilan > Ukuran teks 125 %, look at all six pages | No label cut off, already on Tampilan without switching pages (**photo** of Tampilan) |
| 10 | Mulai > Permainan > DOOM | The icon is there, the game starts and takes keys, and plays sound effects + music (Pi: jack and HDMI; `dmesg pi-audio` shows `DMA stream ok`) (**photo**) |
| 11 | `audio`, then Pengaturan > Suara: play a song in Musik, switch **Keluaran** between Speaker and Headphone (plugged in), press **Coba mikrofon** and speak | The list names the speaker and the headphone; the sound moves to the chosen one at once and the output meter moves; the input meter follows your voice (**photo**) |
| 12 | Mulai > Matikan, press Esc; again, press Enter | Esc cancels, Enter powers the laptop off |

```
echo 'let t = ticks(); let i = 0; while (i < 120) { vsync(); i = i + 1; } print("120 vsync: " + (ticks() - t) + " ms");' > /disk/V.JS
run /disk/V.JS
```

### New on 2026-12-24: GPU, sound, languages

Write a new image first (built on 2026-12-24 or later): the ones before it can
freeze when USB audio is plugged in and the desktop is busy.

| # | Do this | Expected |
|---|---|---|
| 13 | `gfx3d` | A line `backend native: ... (aktif)` naming the Intel GPU (**photo**). If it says `(mati)` or is missing, `dmesg gfx3d` says why |
| 14 | `run mtaman --ukur`, wait until it ends | 20 lines: CPU time, GPU time and `beda N.N%` (how much of the picture differs). The last line says `ukur gambar: 20 dari 20 sama dengan CPU`: 20 of 20 the same (**photo** of all lines). `GAMBAR SALAH` on a line means the GPU drew that scene wrong; `tidak ada GPU` means the Intel path was not offered |
| 15 | Step 11 above, with the song playing on while you change pages | The sound does not break up and the desktop keeps answering |
| 16 | `langbench`, wait for its notification, run it once more, then `langbench hasil` | A table of time and memory for each language. The second round counts: the first one loads the runtime too (**photo**; also saved in `/disk/LANGBENCH.TXT`) |

Results on the laptop (2026-12-26): 13 and 16 are good. In 14 the pictures are
right, but the CPU's and the GPU's times are exactly the same: Skia is still
drawn by the CPU. Step 20 below looks for the reason.

### New on 2026-12-26: touch pad, terminal, GPU

| # | Do | Expect |
|---|---|---|
| 17 | `touchpad` in the Terminal | The first line names the touch pad (HID over I2C). If it says `tidak ada touchpad presisi`, type `dmesg i2c` (**photo** of both). If the pointer misbehaves or stands still: `touchpad off`, then `restart` -- it is a plain mouse again |
| 18 | With two fingers: move up and down in Peramban and the Terminal, pinch in Gambar and the Terminal, tap for the right-click menu; three fingers left / right | The content follows the fingers, pictures and letters grow and shrink, the menu opens, the workspace changes. Direction and speed are in Pengaturan > Perangkat |
| 19 | Drag the edge of the Terminal window, also while a program runs; install **Etalase Spectre** from Pasar and run it; `terminal tema Dracula` | The text is laid out again and fills the window; tables, charts, menus and emoji are drawn whole (**photo**) |
| 20 | `run mtaman --ukur`, wait for it to finish | Below the table there are now lines `ukur GPU: ...`: how often the GPU drew and, if there are any, the calls that were refused and why (**photo** of the last lines) |

### New on 2026-12-28: USB Printer (Canon PIXMA E410) & Upgraded Pasar

| # | Do | Expect |
|---|---|---|
| 21 | Plug a **Canon PIXMA E410** (or any USB Printer Class printer) into a USB port, then run `lsusb` and `printer` | A desktop notification "Printer USB terhubung" appears; `printer` lists `Canon PIXMA E410 (04A9:181E)`, driver `Canon PIXMA (IVEC/BJRaster3)`, IEEE 1284 Device ID, and status `Siap mencetak` (**photo**) |
| 22 | Load A4 plain paper, open **Pengaturan > Printer** (or run `print test` / `print test --mono`), and click **Cetak halaman uji** | The printer feeds A4 paper and prints the 300 DPI Buitenzorg OS test page with text, alignment crosshairs, CMYK/RGB swatches, and grayscale ramp (**photo** of printed sheet) |
| 23 | Run `print /disk/README.TXT` or print a `.png`/`.bmp` via Pengaturan > Printer > **Cetak berkas** | Clean 300 DPI A4 printout; unplugging the USB cable shows "Printer USB dilepas" without hanging the desktop |
| 24 | Connect to Wi-Fi, open **Pasar**, and verify catalog + **Segarkan** + **Gudang** | Pasar auto-connects to the official repository in the background and lists all 48 packages (official + `Buitenzorg-Apps`); adding/removing an extra repo works in **Gudang** (**photo**) |
| 25 | On a laptop with a built-in USB webcam or with an external USB UVC webcam plugged in, run `camera` and `camera modes` | Shows the webcam name, USB `VID:PID`, UVC version, and advertised MJPEG/YUY2 resolutions; hot-plugging triggers a "Kamera USB terhubung" toast (**photo**) |
| 26 | Open **Start > Multimedia > Kamera** (`run mkamera`) or run `camera snap`; click **Ambil Foto**, then close the window | Live video preview streams smoothly, **Ambil Foto** saves `/disk/FOTO/FOTO001.JPG` or `.BMP`, and closing the window turns the webcam LED off immediately (**photo**) |

If you have them: a USB gamepad in one of the Managed Apps games; a USB headset
(step 11 with the output **Audio USB**); an NTFS, HFS+ or APFS disk on USB, then
`mount` and `ls /usb0`. APFS and HFS+ are read only. NTFS on USB can be written,
so use a disk whose files you have a copy of.

The resolution setting is not on the list: it works on QEMU / Bochs std VGA
only. A laptop keeps the resolution its firmware chose.

## Raspberry Pi 4

`bz pi update` replaces the kernel only, and steps 5, 6 and 9 also need new
files on the card. Pick one:

**A. Write the whole card (simplest; erases accounts, settings and files on it):**

```powershell
.\scripts\flash-usb.ps1 -List
.\scripts\flash-usb.ps1 -Image dist\buitenzorg-rpi4.img
```

**B. Over the network, keeping the card** (only if it already holds an image
from 2026-11-22). On the Pi type `deploy on 1234`, then on the PC:

```powershell
dotnet run --project sdk\bz -- device connect PI_ADDRESS 1234
dotnet run --project sdk\bz -- push userland\hello-csharp\arm64\crashme.elf /disk/CRASHME.ELF
dotnet run --project sdk\bz -- push userland\clr-apps\dist\MSETTING.DLL /disk/MSETTING.DLL
dotnet run --project sdk\bz -- pi update dist\kernel8.img --expect "first desktop frame on screen"
```

Then repeat steps 1, 2, 5, 6, 7, 8, 9 and 11 of the laptop table. Differences:

- `gpu` reports `virtual 60 Hz clock`: there is no vblank source on the Pi.
- Images built before 2026-11-24 carry no DOOM on the Pi, so the card answers
  with a notification that the game is not on this medium. Newer images have
  it (see docs/c-programs.md).
- Shut down halts the board; the red LED stays on.
