#!/usr/bin/env bash
# CI boot smoke test (requirements.md §17 + §18): build the images, boot them
# in QEMU -- x86-64 on every boot medium (IDE/AHCI/NVMe/USB/virtio, UEFI,
# Limine), ARM64 and RISC-V on QEMU `virt` -- and require the milestone
# markers on the serial console.
#
# Multi-arch M5 (the CI matrix):
#   SMOKE_ARCH=x86_64|aarch64|riscv64|all   which architecture(s) to boot
#                                            (default: all)
#   SMOKE_STRICT=1   a step of a selected architecture that would be skipped
#                    (missing QEMU, firmware or image) FAILS instead -- a CI
#                    leg must not go green by skipping its own boots
#   SMOKE_NO_BUILD=1 boot the images already in dist/ (CI builds them once, in
#                    a separate job, and hands them to every leg)
set -uo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
img="$root/dist/buitenzorg-bios.img"
qemu="${QEMU:-qemu-system-x86_64}"
# Every boot below is the self-test boot (bootmode.rs): QEMU's fw_cfg file
# switches on all demos, self-tests and milestones; a normal boot goes
# straight to the desktop (see the [fastboot] step).
selftest=(-fw_cfg name=opt/buitenzorg/selftest,string=1)
arch="${SMOKE_ARCH:-all}"
case "$arch" in
  all|x86_64|aarch64|riscv64) ;;
  *) echo "smoke: unknown SMOKE_ARCH '$arch' (x86_64, aarch64, riscv64, all)" >&2; exit 2 ;;
esac
want() { [ "$arch" = all ] || [ "$arch" = "$1" ]; }
skip() { # skip <message>: report a skipped step; fatal in strict mode
  echo "$1"
  if [ "${SMOKE_STRICT:-0}" = 1 ]; then
    echo "SMOKE TEST FAILED: step skipped in strict mode (SMOKE_STRICT=1)" >&2
    exit 1
  fi
}

if [ "${SMOKE_NO_BUILD:-0}" != 1 ]; then
  (cd "$root/kernel" && cargo run --release -p bzimage -- --out "$root/dist") || exit 1
fi

boot() { # boot <media> <log>; QEMU is killed by timeout after the grace period
  local media="$1" log="$2"
  local -a drive
  case "$media" in
    # The full IDE run uses 2 CPUs (ring-3 processes on the AP, SMP SCHED);
    # "ide1" re-runs the process tests on a single CPU.
    ide)  drive=(-smp 2 -drive "format=raw,file=$img") ;;
    # (with a monitor, to dump the CPU state if it never reaches READY: the
    # intermittent single-CPU hang in RustCLR's Conformance -- see CLAUDE.md)
    ide1) drive=(-drive "format=raw,file=$img" -monitor tcp:127.0.0.1:4489,server,nowait) ;;
    # AHCI also boots with 2 CPUs: SMP bring-up must start the second one.
    # It also carries an xHCI with a hub and a USB keyboard + mouse behind it (R4).
    ahci) drive=(-smp 2 -drive "id=bzdisk,format=raw,file=$img,if=none"
                 -device ahci,id=ahci0 -device ide-hd,drive=bzdisk,bus=ahci0.0
                 -device qemu-xhci,id=xhci -device usb-hub,bus=xhci.0,port=1
                 -device usb-kbd,bus=xhci.0,port=1.1 -device usb-mouse,bus=xhci.0,port=1.2
                 -audiodev none,id=usbsnd -device usb-audio,bus=xhci.0,port=2,audiodev=usbsnd
                 -object memory-backend-ram,id=m0,size=256M -object memory-backend-ram,id=m1,size=256M
                 -numa node,nodeid=0,cpus=0,memdev=m0 -numa node,nodeid=1,cpus=1,memdev=m1
                 -numa dist,src=0,dst=1,val=21) ;;
    nvme) drive=(-drive "id=bzdisk,format=raw,file=$img,if=none"
                 -device nvme,drive=bzdisk,serial=bz0001) ;;
    usb)  drive=(-drive "id=bzdisk,format=raw,file=$img,if=none"
                 -device qemu-xhci,id=xhci -device usb-storage,bus=xhci.0,drive=bzdisk) ;;
    # Multi-arch M2: the boot disk on virtio-blk (2 CPUs).
    # Multi-arch M2: the boot disk on virtio-blk, a virtio keyboard + tablet,
    # and a QEMU monitor to type/move through them once the desktop is up.
    virtio) drive=(-smp 2 -drive "id=bzdisk,format=raw,file=$img,if=none"
                 -device virtio-blk-pci,drive=bzdisk,bootindex=0,disable-legacy=on
                 -device virtio-keyboard-pci -device virtio-tablet-pci
                 -netdev user,id=n0 -device virtio-net-pci,netdev=n0,disable-legacy=on
                 -device virtio-gpu-pci,max_outputs=2 -audiodev none,id=vsnd -device virtio-sound-pci,audiodev=vsnd
                 -monitor tcp:127.0.0.1:4481,server,nowait) ;;
  esac
  # the NVMe boot carries Intel HD Audio with a line-in codec instead of AC'97
  local audio=(-device AC97,audiodev=snd0)
  [ "$media" = nvme ] && audio=(-device intel-hda -device hda-duplex,audiodev=snd0)
  timeout --foreground 450 "$qemu" "${drive[@]}" "${selftest[@]}" \
    -m 512M -audiodev none,id=snd0 "${audio[@]}" \
    -display none -serial "file:$log" -no-reboot &
  local pid=$!
  # Give the kernel time to reach READY, then stop QEMU ourselves.
  for _ in $(seq 420); do
    sleep 1
    grep -qF "BUITENZORG READY" "$log" 2>/dev/null && break
  done
  if [ "$media" = virtio ]; then virtio_input "$log" 4481; fi
  if [ "$media" = ide1 ] && ! grep -qF "BUITENZORG READY" "$log" 2>/dev/null; then
    # three samples a second apart tell a hang from slowness and locate it
    {
      exec 3<>/dev/tcp/127.0.0.1/4489
      # HMP has no $rsp: read RSP out of `info registers`, then dump the stack
      for _ in 1 2 3; do
        printf 'info registers\n' >&3; sleep 1
        out="$(timeout 1 cat <&3)"
        printf '%s\n' "$out"
        rsp="$(printf '%s' "$out" | tr -d '\r' | grep -o 'RSP=[0-9a-f]*' | tail -1 | cut -d= -f2)"
        if [ -n "$rsp" ]; then printf 'x/96gx 0x%s\n' "$rsp" >&3; sleep 1; timeout 1 cat <&3; fi
      done
      printf 'info cpus\n' >&3; sleep 1
      timeout 2 cat <&3
    } > "$root/dist/ide1-hang.log" 2>&1 || true
    echo "smoke [ide1]: no READY -- CPU state saved to dist/ide1-hang.log"
  fi
  kill "$pid" 2>/dev/null
  wait "$pid" 2>/dev/null
}

# Type a few keys and move/click the pointer through the QEMU monitor; the
# events reach the guest through the virtio keyboard/tablet.
virtio_input() { # virtio_input <log> <monitor port>
  local log="$1" port="$2"
  if exec 3<>/dev/tcp/127.0.0.1/"$port"; then
    for cmd in "sendkey l" "sendkey s" "sendkey ret" "mouse_move 200 150" "mouse_button 1" "mouse_button 0"; do
      printf '%s\n' "$cmd" >&3; sleep 0.7
    done
    for _ in $(seq 20); do
      sleep 1
      grep -qF "VIRTIO INPUT OK" "$log" && break
    done
    exec 3>&-
  fi
}

touch_swipe_up() { # touch_swipe_up <QMP port>: one finger from the bottom edge upwards (virtio-multitouch)
  local port="$1" y
  exec 4<>/dev/tcp/127.0.0.1/"$port" || return 0
  read -r -t 5 _ <&4
  printf '%s\n' '{"execute":"qmp_capabilities"}' >&4; read -r -t 5 _ <&4
  mtt() { printf '{"type":"mtt","data":{"type":"%s","slot":0,"tracking-id":%s,"axis":"%s","value":%s}}' "$1" "$2" "$3" "$4"; }
  send() { printf '{"execute":"input-send-event","arguments":{"events":[%s]}}\n' "$1" >&4; read -r -t 5 _ <&4; sleep 0.05; }
  send "$(mtt begin 1 x 16000),$(mtt data 1 x 16000),$(mtt data 1 y 32700)"
  for y in 31000 29000 27000; do send "$(mtt data 1 x 16000),$(mtt data 1 y $y)"; done
  send "$(mtt end -1 x 0)"
  exec 4>&-
}

require() { # require <log> <marker>...
  local log="$1"; shift
  for marker in "$@"; do
    if ! grep -qF "$marker" "$log"; then
      echo "SMOKE TEST FAILED (${log##*/}): missing '$marker'" >&2
      exit 1
    fi
  done
}

basic=("MILESTONE: HELLO KERNEL OK" "MILESTONE: SCHEDULER OK" "MILESTONE: IPC OK" "MILESTONE: WINDOWS OK" "MILESTONE: THEMES OK" "MILESTONE: BUAH OK" "MILESTONE: COMPUTE OK" "MILESTONE: WINDOWCTL OK" "MILESTONE: SAVER OK" "MILESTONE: CAHAYA OK" "MILESTONE: AI OK" "MILESTONE: POWER OK" "MILESTONE: NALAR OK" "MILESTONE: VMX OK" "MILESTONE: VM OK" "MILESTONE: VIRTIO OK" "MILESTONE: SNAPSHOT OK" "MILESTONE: LAPIS OK" "MILESTONE: SCRIPT JS OK" "MILESTONE: SHELL SCRIPT OK" "MILESTONE: MEDIA KEYS OK" "MILESTONE: CLOSE EVENTS OK" "MILESTONE: GAMEPAD OK" "MILESTONE: PAD LAUNCHER OK" "MILESTONE: SCRIPT TS OK" "MILESTONE: SCRIPT PY OK" "MILESTONE: POLYGLOT OK" "MILESTONE: BABEL OK" "MILESTONE: PAL MEM OK" "MILESTONE: THREADS OK" "MILESTONE: SYNC PAL OK" "MILESTONE: HEAP PAL OK" "MILESTONE: GCMEM PAL OK" "MILESTONE: BCL PAL OK" "MILESTONE: BCL2 PAL OK" "MILESTONE: DRAWING2 OK" "MILESTONE: UI TOOLKIT OK" "MILESTONE: AUDIO OK" "MILESTONE: AUDIO STREAM OK" "MILESTONE: AUDIO CAPTURE OK" "MILESTONE: AUDIO PANEL OK" "MILESTONE: SUITE OK" "MILESTONE: DESKTOP SHELL OK" "MILESTONE: SECURITY OK" "MILESTONE: GFX3D OK" "MILESTONE: PROFILER OK" "MILESTONE: IOAPIC OK" "MILESTONE: DEADLINE TIMER OK" "MILESTONE: DTB OK" "MILESTONE: FONTS OK" "MILESTONE: NOTIFY OK" "MILESTONE: SEARCH OK" "MILESTONE: DEVICE PROFILE OK" "MILESTONE: TOUCH OK" "MILESTONE: OSK OK" "MILESTONE: SHELL PACKAGES OK" "MILESTONE: SHELL SELECT OK" "MILESTONE: SHELL LAYOUTS OK" "MILESTONE: DISPLAY SHELLS OK" "MILESTONE: ROTATION OK" "MILESTONE: HANDHELD OK" "MILESTONE: KIOSK OK" "MILESTONE: VSYNC OK" "MILESTONE: SETTINGS SAVED OK" "MILESTONE: THEME PACKAGES OK" "MILESTONE: ICON PACKS OK" "BUITENZORG READY")

if want x86_64; then
[ -f "$img" ] || skip "smoke [x86_64]: skipped ($img not built)"
# Normal boot (no fw_cfg switch): straight to the desktop, no demos. The
# kernel reports when its first desktop frame was on screen; that must stay
# under the budget (milliseconds of kernel time; the BIOS and loader in front
# of it are QEMU's), and no self-test may have run.
fastlog="$root/dist/boot-fast.log"
rm -f "$fastlog"
cp "$img" "$root/dist/fastboot-test.img"
t0=$(date +%s%N)
timeout --foreground 300 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/fastboot-test.img" -m 512M \
  -audiodev none,id=snd0 -device AC97,audiodev=snd0 -netdev user,id=rn0 -device rtl8139,netdev=rn0 \
  -display none -serial "file:$fastlog" -no-reboot &
fpid=$!
wall=0
for _ in $(seq 1200); do
  sleep 0.25
  if grep -qF "first desktop frame" "$fastlog" 2>/dev/null; then wall=$(( ($(date +%s%N) - t0) / 1000000 )); break; fi
done
for _ in $(seq 60); do
  sleep 0.5
  grep -qF "background start-up done" "$fastlog" 2>/dev/null && break
done
kill "$fpid" 2>/dev/null || true
wait "$fpid" 2>/dev/null || true
rm -f "$root/dist/fastboot-test.img"
require "$fastlog" "[boot] mode: normal" "BUITENZORG READY" "[boot] first desktop frame on screen" "[boot] background start-up done" "MILESTONE: NIC OK (rtl8139"
if grep -qF "MILESTONE: SCHEDULER OK" "$fastlog"; then
  echo "SMOKE TEST FAILED (boot-fast.log): the normal boot ran the self-test demos" >&2; exit 1
fi
frame_ms=$(grep -o "first desktop frame on screen [0-9]* ms" "$fastlog" | head -1 | grep -o "[0-9]*" | head -1)
if [ "$frame_ms" -gt 8000 ]; then
  echo "SMOKE TEST FAILED (boot-fast.log): first desktop frame $frame_ms ms after kernel start (budget 8000 ms)" >&2; exit 1
fi
echo "smoke [fastboot]: normal boot -- desktop on screen $frame_ms ms after kernel start, $wall ms after QEMU start (BIOS + loader included)"

# The C# compiler on the device (Roslyn on RustCLR): too long for the
# self-test boot, so a normal boot with bz.test=csc starts `csc --selftest`
# once the desktop is up (28 checks: compile, run, errors with line numbers,
# references, Buitenzorg.UI, projects with packages, targets, generators, .resx
# and a web project). Needs MCSC.DLL + the ROSLYN folder on the image.
csclog="$root/dist/boot-csc.log"
rm -f "$csclog"
cp "$img" "$root/dist/csc-test.img"
timeout --foreground 1200 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/csc-test.img" -m 2048M \
  -fw_cfg name=opt/buitenzorg/test,string=csc -display none -serial "file:$csclog" -no-reboot &
cpid=$!
for _ in $(seq 1100); do
  sleep 1
  grep -qE "MILESTONE: CSC OK|Csc: [0-9]+ checks|could not start|\[clr\] PANIC" "$csclog" 2>/dev/null && break
done
kill "$cpid" 2>/dev/null || true
wait "$cpid" 2>/dev/null || true
rm -f "$root/dist/csc-test.img"
require "$csclog" "[test] csc --selftest running" "Csc: 28 checks, 0 failed" "MILESTONE: CSC OK"
echo "smoke [csc]: $(grep -o 'MILESTONE: CSC OK.*' "$csclog" | head -1)"

# The browser Peramban, when scripts/build-browser.py put it on the image: its
# self-test runs pages, scripts, forms and downloads against a web server of
# its own (a normal boot with bz.test=peramban, for the same reason as csc).
if grep -qa "PERAMBANELF" "$img"; then # its name in the folder of /disk
  weblog="$root/dist/boot-peramban.log"
  rm -f "$weblog"
  cp "$img" "$root/dist/peramban-test.img"
  timeout --foreground 700 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/peramban-test.img" -m 1024M \
    -fw_cfg name=opt/buitenzorg/test,string=peramban -display none -serial "file:$weblog" -no-reboot &
  wpid=$!
  for _ in $(seq 600); do
    sleep 1
    grep -qE "MILESTONE: PERAMBAN OK|PERAMBAN: [0-9]+ dari|could not start|\[crash\]" "$weblog" 2>/dev/null && break
  done
  kill "$wpid" 2>/dev/null || true
  wait "$wpid" 2>/dev/null || true
  rm -f "$root/dist/peramban-test.img"
  require "$weblog" "[test] peramban --selftest running" "MILESTONE: PERAMBAN OK"
  echo "smoke [peramban]: $(grep -o 'MILESTONE: PERAMBAN OK.*' "$weblog" | head -1)"
else
  echo "smoke [peramban]: not built (scripts/build-browser.py): skipped"
fi

# USB hot-plug: a normal boot with an xHCI and an empty hub, then -- through
# the QEMU monitor -- a keyboard on a root port, a mouse behind the hub and a
# stick are plugged in (the stick must be mounted at /usb0), then all three
# pulled out again (released, /usb0 unmounted) while the desktop keeps running.
hplog="$root/dist/boot-hotplug.log"
rm -f "$hplog"
cp "$img" "$root/dist/hotplug-test.img"
cp "$img" "$root/dist/hotplug-stick.img"
stick="$root/dist/hotplug-stick.img"
if command -v cygpath >/dev/null 2>&1; then stick=$(cygpath -m "$stick"); fi
timeout --foreground 600 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/hotplug-test.img" -m 512M \
  -audiodev none,id=snd0 -device AC97,audiodev=snd0 -device qemu-xhci,id=xhci -device usb-hub,bus=xhci.0,port=1 \
  -monitor tcp:127.0.0.1:4485,server,nowait -display none -serial "file:$hplog" -no-reboot &
hpid=$!
hp_wait() { # hp_wait <regex> <seconds>
  for _ in $(seq $(( $2 * 2 ))); do
    sleep 0.5
    grep -qE "$1" "$hplog" 2>/dev/null && return 0
  done
  return 1
}
if hp_wait "background start-up done" 300 && exec 4<>/dev/tcp/127.0.0.1/4485; then
  printf 'device_add usb-kbd,bus=xhci.0,port=2,id=hk\n' >&4; hp_wait "port 2: .*keyboard" 30 || true
  printf 'device_add usb-mouse,bus=xhci.0,port=1.2,id=hm\n' >&4; hp_wait "port 1\.2: .*mouse" 30 || true
  printf 'drive_add 0 if=none,id=stick,format=raw,file=%s\n' "$stick" >&4; sleep 1
  printf 'device_add usb-storage,bus=xhci.0,port=3,id=hs,drive=stick\n' >&4; hp_wait "USB HOTPLUG DISK OK" 60 || true
  for d in hk hm hs; do printf 'device_del %s\n' "$d" >&4; sleep 3; done
  hp_wait "usb0 unmounted" 30 || true
  exec 4>&-
fi
kill "$hpid" 2>/dev/null || true
wait "$hpid" 2>/dev/null || true
rm -f "$root/dist/hotplug-test.img" "$root/dist/hotplug-stick.img"
require "$hplog" "hub slot" "watching its ports" "keyboard (HID boot protocol)" "mouse (HID boot protocol)" \
  "MILESTONE: USB HOTPLUG DISK OK" "keyboard unplugged" "mouse unplugged" "MiB unplugged" "/usb0 unmounted"
if grep -qF "] PANIC:" "$hplog"; then echo "SMOKE TEST FAILED (boot-hotplug.log): kernel panic" >&2; exit 1; fi
echo "smoke [hotplug]: keyboard (root port), mouse (behind a hub) and a stick plugged in after boot, the stick mounted at /usb0; all three unplugged and released"

# ACPI S3: a normal boot without a network card (`-nic none`: S3 is refused
# for devices without resume code), `bz.test=s3` suspends a few seconds after
# the first frame; the monitor wakes the machine (`system_wakeup`) once QEMU
# reports it suspended, and the kernel checks the timer, /disk and the CPUs.
s3log="$root/dist/boot-s3.log"
rm -f "$s3log"
cp "$img" "$root/dist/s3-test.img"
timeout --foreground 600 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/s3-test.img" -m 512M -nic none \
  -audiodev none,id=snd0 -device AC97,audiodev=snd0 -fw_cfg name=opt/buitenzorg/test,string=s3 \
  -monitor tcp:127.0.0.1:4491,server,nowait -display none -serial "file:$s3log" -no-reboot &
s3pid=$!
s3_wait() { # s3_wait <regex> <seconds>
  for _ in $(seq $(( $2 * 2 ))); do
    sleep 0.5
    grep -qE "$1" "$s3log" 2>/dev/null && return 0
  done
  return 1
}
if s3_wait "S3: suspending|S3 FAILED" 300 && exec 5<>/dev/tcp/127.0.0.1/4491; then
  sleep 4
  printf 'system_wakeup\n' >&5
  s3_wait "ACPI S3 OK|S3 FAILED" 120 || true
  exec 5>&-
fi
kill "$s3pid" 2>/dev/null || true
wait "$s3pid" 2>/dev/null || true
rm -f "$root/dist/s3-test.img"
require "$s3log" "S3: suspending" "MILESTONE: ACPI S3 OK" "1/1 CPU lain kembali"
if grep -qF "] PANIC:" "$s3log"; then echo "SMOKE TEST FAILED (boot-s3.log): kernel panic" >&2; exit 1; fi
echo "smoke [s3]: $(grep -o 'MILESTONE: ACPI S3 OK.*' "$s3log" | head -1)"

# bz-link: the host CLI (sdk/bz) talks to a running device over BZDP (UDP
# 7070): the service starts at boot from a fw_cfg pairing code, `bz` runs a
# shell line and reads its output, deploys a script that runs as its own
# process (its print() reaches the serial log), and pulls a file back.
bzdir="$root/dist/bz"
bz_ok=0
if command -v dotnet >/dev/null 2>&1 && dotnet build "$root/sdk/bz/bz.csproj" -c Release -nologo -v q -o "$bzdir" >/dev/null 2>&1 && [ -f "$bzdir/bz.dll" ]; then
  bz_ok=1
fi
if [ "$bz_ok" = 0 ]; then
  echo "smoke [bzlink]: skipped (no .NET 10 SDK to build sdk/bz)"
else
  linklog="$root/dist/boot-bzlink.log"
  rm -f "$linklog"
  cp "$img" "$root/dist/bzlink-test.img"
  timeout --foreground 300 "$qemu" -smp 2 -drive "format=raw,file=$root/dist/bzlink-test.img" -m 512M \
    -netdev user,id=n0,hostfwd=udp::7171-:7070,hostfwd=tcp::1235-:1234,hostfwd=tcp::7172-:7070 -device e1000,netdev=n0 \
    -fw_cfg name=opt/buitenzorg/deploy,string=4321 \
    -display none -serial "file:$linklog" -serial tcp:127.0.0.1:4557,server=on,wait=off -no-reboot &
  lpid=$!
  for _ in $(seq 480); do
    sleep 0.25
    grep -qF "background start-up done" "$linklog" 2>/dev/null && break
  done
  export BZ_DEVICE=127.0.0.1:7171 BZ_CODE=4321
  printf 'print("BZLINK " + (6 * 7));\n' > "$root/dist/BZLINK.JS"
  hello=$(dotnet "$bzdir/bz.dll" device 2>&1 || true)
  echoed=$(dotnet "$bzdir/bz.dll" run "echo hello-bzlink" 2>&1 || true)
  dep=$(dotnet "$bzdir/bz.dll" deploy "$root/dist/BZLINK.JS" --follow 4 2>&1 || true)
  # the console debugger on the PC: record + replay of the deployed script
  rdbg=$(dotnet "$bzdir/bz.dll" debug --remote "$root/dist/BZLINK.JS" --commands "v;l;q" 2>&1 || true)
  pull=$(MSYS_NO_PATHCONV=1 dotnet "$bzdir/bz.dll" pull /disk/BATANG.TXT "$root/dist/bzlink-pull.txt" 2>&1 || true)
  # the VS Code debug adapter: a whole DAP session against the device (the
  # native part runs when the C# crashme program is on the image)
  dap=$(dotnet "$bzdir/bz.dll" dap --check --native crashme Crash__Level2 Crash__Level1 2>&1 || true)
  # the per-app profiler from the PC (crashme is a C# program: only when it is on the image)
  prof=$(dotnet "$bzdir/bz.dll" prof crashme spin 2>&1 || true)
  # a package repository on this machine: update, install with a dependency, upgrade
  repo=$(dotnet "$bzdir/bz.dll" repo --check --port 8089 2>&1 || true)
  # C# compiled on this machine for the device, then run there
  rbuild=$(dotnet "$bzdir/bz.dll" build-server --check --port 8090 2>&1 || true)
  # the GDB stub, driven with GDB's packets over TCP (crashme: when it is on the image)
  gdbc=$(dotnet "$bzdir/bz.dll" gdb-check --tcp 127.0.0.1:1235 2>&1 || true)
  # the same protocol over TCP and over the PC's COM2 (QEMU's second serial port as a socket)
  overtcp=$(BZ_DEVICE=tcp://127.0.0.1:7172 dotnet "$bzdir/bz.dll" run "echo over-tcp" 2>&1 || true)
  overcom2=$(BZ_DEVICE=tcp://127.0.0.1:4557 dotnet "$bzdir/bz.dll" run "echo over-com2" 2>&1 || true)
  # a program's own log, and the audit log of what this step did
  dotnet "$bzdir/bz.dll" run "run helloclr" >/dev/null 2>&1 || true
  applog=""
  for _ in $(seq 30); do
    sleep 2
    applog=$(dotnet "$bzdir/bz.dll" logs helloclr 2>&1 || true)
    printf '%s' "$applog" | grep -qF "Hello from managed C#" && break
  done
  audit=$(dotnet "$bzdir/bz.dll" run "deploy log 200" 2>&1 || true)
  # hot reload from the PC: bz deploy --watch, then a save here reaches the
  # running UI script, which reloads in its window
  hotjs="$root/dist/BZHOT.JS"
  printf '%s\n' 'window("Hot", 160, 90); print("BZHOT satu"); while (running()) { present(); }' > "$hotjs"
  dotnet "$bzdir/bz.dll" deploy "$hotjs" --watch-seconds 40 > "$root/dist/bzhot-watch.txt" 2>&1 &
  watchpid=$!
  for _ in $(seq 1 60); do sleep 1; grep -qF "BZHOT satu" "$linklog" && break; done
  sleep 1
  printf '%s\n' 'window("Hot", 160, 90); print("BZHOT dua"); while (running()) { present(); }' > "$hotjs"
  for _ in $(seq 1 40); do sleep 1; grep -qF "BZHOT dua" "$linklog" && break; done
  wait "$watchpid" 2>/dev/null || true
  rm -f "$hotjs"
  unset BZ_DEVICE BZ_CODE
  sleep 2
  kill "$lpid" 2>/dev/null || true
  wait "$lpid" 2>/dev/null || true
  rm -f "$root/dist/bzlink-test.img" "$root/dist/BZLINK.JS"
  fail=""
  if ! printf '%s' "$hello" | grep -qF "Buitenzorg OS x86-64"; then fail="bz device: $hello"
  elif ! printf '%s' "$echoed" | grep -qF "hello-bzlink"; then fail="bz run: $echoed"
  elif ! printf '%s' "$dep" | grep -qF "/disk/BZLINK.JS"; then fail="bz deploy: $dep"
  elif ! grep -qF "BZLINK 42" "$linklog"; then fail="the deployed script did not print 'BZLINK 42' (bz deploy said: $dep)"
  elif ! grep -qF "Akar menembus tanah" "$root/dist/bzlink-pull.txt" 2>/dev/null; then fail="bz pull: $pull"
  elif ! printf '%s' "$rdbg" | grep -qF "1 henti direkam" || ! printf '%s' "$rdbg" | grep -qF "baris 1"; then fail="bz debug --remote: $rdbg"
  elif ! printf '%s' "$dap" | grep -qE "bz dap: [0-9]+ checks, 0 failed"; then fail="bz dap --check: $dap"
  elif printf '%s' "$prof" | grep -qF "prof: memprofil" && ! printf '%s' "$prof" | grep -qF "Crash__Hot"; then fail="bz prof: $prof"
  elif ! printf '%s' "$repo" | grep -qE "bz repo: [0-9]+ checks, 0 failed"; then fail="bz repo --check: $repo"
  elif ! printf '%s' "$rbuild" | grep -qE "bz build-server: [0-9]+ checks, 0 failed"; then fail="bz build-server --check: $rbuild"
  elif ! printf '%s' "$gdbc" | grep -qE "bz gdb-check: [0-9]+ checks, 0 failed"; then fail="bz gdb-check: $gdbc"
  elif ! printf '%s' "$overtcp" | grep -qF "over-tcp"; then fail="bz over TCP: $overtcp"
  elif ! printf '%s' "$overcom2" | grep -qF "over-com2"; then fail="bz over serial COM2: $overcom2"
  elif ! printf '%s' "$applog" | grep -qF "Hello from managed C#"; then fail="bz logs helloclr: $applog"
  elif ! printf '%s' "$audit" | grep -qE "tcp .*exec echo over-tcp" || ! printf '%s' "$audit" | grep -qE "serial COM2 .*exec echo over-com2" || ! printf '%s' "$audit" | grep -qE "write /disk/BZLINK.JS .*sha256"; then fail="deploy log (audit): $audit"
  elif ! grep -qF "BZHOT.JS: dimuat ulang" "$linklog" || ! grep -qF "BZHOT dua" "$linklog"; then fail="bz deploy --watch: the running script did not reload ($(cat "$root/dist/bzhot-watch.txt" 2>/dev/null))"
  fi
  rm -f "$root/dist/bzlink-pull.txt"
  if [ -n "$fail" ]; then echo "SMOKE TEST FAILED (boot-bzlink.log): $fail" >&2; exit 1; fi
  require "$linklog" "[deploy] service on at boot" "[deploy] exec: echo hello-bzlink" "[deploy] wrote /disk/BZLINK.JS"
  echo "smoke [bzlink]: bz device/run/deploy/pull against a running OS over BZDP (UDP), the deployed script ran, bz dap debugged it, bz repo served packages, bz build-server compiled C#"
fi

# Full run on IDE: storage milestones must pass (file read via own driver).
boot ide "$root/dist/boot-ide.log"
require "$root/dist/boot-ide.log" "${basic[@]}" \
  "MILESTONE: MEMORY OK" "MILESTONE: SYSCALL ABI V1 OK" "MILESTONE: PCI OK" \
  "MILESTONE: STORAGE OK" "MILESTONE: MOUSE OK" "MILESTONE: PIXELS OK" \
  "MILESTONE: VFS OK" "MILESTONE: SERVICES OK" "MILESTONE: ASYNC IO OK" "MILESTONE: ZERO-COPY AIO OK" \
  "MILESTONE: NETWORK OK" "MILESTONE: TERMINAL OK" "MILESTONE: THEME OK" \
  "MILESTONE: WORKSPACE OK" "MILESTONE: KANOPI OK" "MILESTONE: AUDIO IRQ OK"   "MILESTONE: CLR OK" "MILESTONE: LLM OK" "MILESTONE: MODEL MANAGER OK" "MILESTONE: ASK OK" "MILESTONE: ARCHIVE OK" "MILESTONE: ARCHIVE SHELL OK" "MILESTONE: PIX SIMD OK" "MILESTONE: APP SANDBOX OK" "MILESTONE: WADAH OK" "MILESTONE: GENART OK" "MILESTONE: VAULT OK" "MILESTONE: LANGBENCH OK (" "MILESTONE: IO SWITCHES OK" "MILESTONE: STARTUP APPS OK" "MILESTONE: REMOTE DESKTOP OK" "MILESTONE: COMPUTE OK (reference" "MILESTONE: CLR GUI OK" "MILESTONE: MANAGED UI OK" "MILESTONE: MANAGED APPS OK" "Studio: 62 checks, 0 failed" "Pemasang: 19 checks, 0 failed" "MILESTONE: TERMINAL TABS OK" "MILESTONE: TOUCHPAD OK" "HelloGui: live clock ticked" "Hello from managed C# on Buitenzorg (RustCLR)!" "checks=2627 failures=" "checks=35 failures=0"
# C# ring-3 milestones only when the ELFs were embedded (bflat present).
if grep -qF "Hello from C#" "$root/dist/boot-ide.log"; then
  require "$root/dist/boot-ide.log" "MILESTONE: TUNAS OK" "MILESTONE: DAHAN OK" \
    "MILESTONE: KEMBANG OK" "MILESTONE: DRAWING OK" "MILESTONE: TASKMGR OK" \
    "MILESTONE: APPVARIANTS OK" "MILESTONE: SERBUK OK" "MILESTONE: PACKAGE OK" \
    "MILESTONE: PERSONALIZE OK" "MILESTONE: MMAP OK" "MILESTONE: MATANG OK" \
    "MILESTONE: THREAD OK" "MILESTONE: SYNC OK" "MILESTONE: HEAP OK" "MILESTONE: STATICS OK" "MILESTONE: CRASH REPORT OK" "MILESTONE: UNHANDLED REPORT OK" "MILESTONE: DEBUGGER OK" "MILESTONE: APP PROFILER OK" "MILESTONE: BCL3 OK" "MILESTONE: BCL4 OK" "MILESTONE: ASYNC OK" "MILESTONE: EXCEPTIONS OK" "MILESTONE: GC OK" \
    "MILESTONE: GCMEM OK" "MILESTONE: BCL OK" "MILESTONE: BCL2 OK" "MILESTONE: DRAW OK" \
    "MILESTONE: UI OK" "MILESTONE: CALC OK" "MILESTONE: GAME OK" "MILESTONE: CLOCK OK" "MILESTONE: PIANO OK" "MILESTONE: STORE OK" "MILESTONE: FILES OK" "MILESTONE: EDITOR OK" "MILESTONE: IMGVIEW OK" "MILESTONE: JPEG OK" \
    "MILESTONE: MULTIPROC OK" "MILESTONE: DISK WRITE OK" "MILESTONE: PROCCTL OK" "MILESTONE: WALLPAPERS OK" "MILESTONE: USERS OK" "MILESTONE: TCP OK" "MILESTONE: TCP6 OK" "MILESTONE: DNS OK" "MILESTONE: WPA2 OK" "MILESTONE: WPA3 SAE OK" "MILESTONE: WIFI ROAM OK" "MILESTONE: IPV6 OK" "MILESTONE: FOLDERS OK" "MILESTONE: LONG NAMES OK" "MILESTONE: FILESYSTEMS OK" "MILESTONE: BOOT MANAGER OK" "MILESTONE: JOURNAL OK" "MILESTONE: BZPKG OK" "MILESTONE: PERMISSIONS OK" "MILESTONE: FIREWALL OK" "MILESTONE: REPO OK" "MILESTONE: KEY EVENTS OK" "MILESTONE: MIXER OK" "MILESTONE: ICONS OK" \
    "MILESTONE: SMP SCHED OK" "MILESTONE: SMP KERNEL OK" "MILESTONE: SMP FINELOCK OK" "MILESTONE: SMP THREADS OK"
  # Persistent /disk: the exact bytes the kernel wrote to /disk/BOOTCNT.TXT
  # must now be inside the image file on the host (they reached the medium).
  needle="$(grep -a -o 'BOOTCNT.TXT = BZPERSIST[^[:cntrl:]]*' "$root/dist/boot-ide.log" | head -1 | sed 's/^BOOTCNT.TXT = //')"
  if [ -z "$needle" ] || ! grep -a -q -F "$needle" "$img"; then
    echo "SMOKE TEST FAILED: /disk write not found in the image ('$needle')"; exit 1
  fi
  echo "smoke [ide]: /disk write persisted to the image ($needle)"
fi
require "$root/dist/boot-ide.log" "MILESTONE: SMP OK (2 CPU(s): 1 AP(s)" "MILESTONE: SMP PERCPU OK" "MILESTONE: HPET OK"
echo "smoke [ide]: all milestones present (2 CPUs, ring-3 on the AP)"
# DOOM (scripts/fetch-doom + build-doom; not in CI): the C runtime + SDL2 subset
if [ -f "$root/kernel/target/c/x86_64/POSIX.ELF" ]; then
  require "$root/dist/boot-ide.log" "MILESTONE: POSIX OK" "MILESTONE: APP AIO OK"
  echo "smoke: POSIX C runtime (pthreads + sockets) ok on x86_64"
fi
if ! grep -qF "MUSL.ELF not on this image" "$root/dist/boot-ide.log"; then
  require "$root/dist/boot-ide.log" "MILESTONE: MUSL OK"
fi
if ! grep -qF "BLOOD.ELF not on this image" "$root/dist/boot-ide.log"; then
  require "$root/dist/boot-ide.log" "MILESTONE: BLOOD OK"
fi
if [ -f "$root/kernel/target/doom/x86_64/DOOM.ELF" ] && [ -f "$root/kernel/target/doom/FREEDOOM.WAD" ]; then
  require "$root/dist/boot-ide.log" "MILESTONE: SDL FRAMES OK" "MILESTONE: DOOM OK"
  echo "smoke [ide]: DOOM (doomgeneric + Freedoom) ran demo1 through the C runtime"
fi

# Uniprocessor regression: the same process/thread tests on one CPU.
boot ide1 "$root/dist/boot-ide1.log"
require "$root/dist/boot-ide1.log" "${basic[@]}" "MILESTONE: SMP OK (1 CPU(s)"
if grep -qF "Hello from C#" "$root/dist/boot-ide1.log"; then
  require "$root/dist/boot-ide1.log" "MILESTONE: BCL2 OK" "MILESTONE: LARGE PROGRAMS OK" "MILESTONE: THREAD OK" "MILESTONE: SYNC OK" "MILESTONE: MULTIPROC OK" "MILESTONE: PROCCTL OK"
fi
echo "smoke [ide1]: process tests pass on a single CPU"

# virtio-blk boot disk (multi-arch M2): the kernel's own virtio driver must
# carry /disk -- every app, the process tests, and a write that reaches the
# image file on the host.
boot virtio "$root/dist/boot-virtio.log"
require "$root/dist/boot-virtio.log" "${basic[@]}" "MILESTONE: VIRTIO BLK OK" "via virtio-blk" "MILESTONE: DISK WRITE OK" "MILESTONE: VIRTIO INPUT OK" "MILESTONE: VIRTIO NET OK" "MILESTONE: IPV6 NET OK" "MILESTONE: VIRTIO GPU OK" "MILESTONE: VIRTIO SND OK" "dipindah ke layar 2"
if grep -qF "Hello from C#" "$root/dist/boot-virtio.log"; then
  require "$root/dist/boot-virtio.log" "MILESTONE: MULTIPROC OK" "MILESTONE: PROCCTL OK" "MILESTONE: EDITOR OK" "MILESTONE: SMP FINELOCK OK"
fi
needle="$(grep -a -o 'BOOTCNT.TXT = BZPERSIST[^[:cntrl:]]*' "$root/dist/boot-virtio.log" | head -1 | sed 's/^BOOTCNT.TXT = //')"
if [ -z "$needle" ] || ! grep -a -q -F "$needle" "$img"; then
  echo "SMOKE TEST FAILED: virtio /disk write not found in the image ('$needle')"; exit 1
fi
echo "smoke [virtio]: /disk on virtio-blk, apps + processes, write persisted ($needle)"

# Boot-media matrix: /disk on the other disk controllers (native drivers).
for media in ahci nvme usb; do
  boot "$media" "$root/dist/boot-$media.log"
  require "$root/dist/boot-$media.log" "${basic[@]}"
  if [ "$media" = ahci ]; then
    require "$root/dist/boot-ahci.log" "MILESTONE: SMP OK (2 CPU(s): 1 AP(s)" "MILESTONE: SMP PERCPU OK"       "MILESTONE: USB OK (xhci-pci: xHCI, 4 device(s): 1 hub(s), 1 keyboard(s), 1 mouse" "MILESTONE: USB AUDIO OK (1 output(s)" "MILESTONE: NUMA OK (2 nodes from the SRAT"
    echo "smoke [ahci]: second CPU started (SMP); two NUMA nodes; USB hub + keyboard + mouse enumerated on xHCI"
  fi
  if [ "$media" = nvme ]; then
    require "$root/dist/boot-nvme.log" "[hda] input:" "MILESTONE: AUDIO STREAM OK" "MILESTONE: AUDIO CAPTURE OK"
    echo "smoke [nvme]: Intel HD Audio: mixer stream out, line-in recorded through the input stream"
  fi
  case "$media" in
    ahci) on="ahci0" ;;
    nvme) on="nvme0" ;;
    usb) on="usb" ;;
  esac
  require "$root/dist/boot-$media.log" "mounted /disk (FAT16, rw, journaled) on $on"
  echo "smoke [$media]: boots to READY with /disk on $on"
done

# UEFI boot (OVMF, 2 CPUs). UEFI firmware leaves the 8259 PIC fully masked â€”
# that once hung every UEFI boot at the first timer wait while the BIOS-only
# smoke test stayed green. Needs the OVMF files `bzimage --run --uefi` downloads.
# OVMF: the copy `bzimage --run --uefi` downloads, else the distribution's
# (Ubuntu `ovmf`: OVMF_CODE_4M.fd / OVMF_VARS_4M.fd) -- what CI uses.
ovmf_code=""; ovmf_vars=""
for pair in "$root/kernel/target/ovmf/x64/code.fd:$root/kernel/target/ovmf/x64/vars.fd" \
            "/usr/share/OVMF/OVMF_CODE_4M.fd:/usr/share/OVMF/OVMF_VARS_4M.fd" \
            "/usr/share/OVMF/OVMF_CODE.fd:/usr/share/OVMF/OVMF_VARS.fd" \
            "/usr/share/qemu/edk2-x86_64-code.fd:/usr/share/qemu/edk2-i386-vars.fd"; do
  if [ -f "${pair%%:*}" ] && [ -f "${pair#*:}" ]; then ovmf_code="${pair%%:*}"; ovmf_vars="${pair#*:}"; break; fi
done
if [ -n "$ovmf_code" ] && [ -f "$root/dist/buitenzorg-uefi.img" ]; then
  log="$root/dist/boot-uefi.log"
  rm -f "$log"
  # writable vars copy: with read-only vars OVMF writes NvVars into the image's
  # FAT root, which can fill a FAT16 root and fail DISK WRITE (seen in CI)
  cp "$ovmf_vars" "$root/dist/uefi-vars.fd"
  timeout --foreground 450 "$qemu" "${selftest[@]}" \
    -drive "if=pflash,format=raw,readonly=on,file=$ovmf_code" \
    -drive "if=pflash,format=raw,file=$root/dist/uefi-vars.fd" \
    -drive "format=raw,file=$root/dist/buitenzorg-uefi.img" -smp 2 \
    -m 512M -audiodev none,id=snd0 -device AC97,audiodev=snd0 \
    -display none -serial "file:$log" -no-reboot &
  qpid=$!
  for _ in $(seq 420); do
    sleep 1
    grep -q "BUITENZORG READY" "$log" 2>/dev/null && break
  done
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "${basic[@]}" "MILESTONE: SMP OK (2 CPU(s): 1 AP(s)" "MILESTONE: SMP PERCPU OK"
  echo "smoke [uefi]: boots to READY on 2 CPUs"
else
  skip "smoke [uefi]: skipped (no OVMF: run 'cargo run -p bzimage -- --run --uefi' once, or install the ovmf package)"
fi

# A modern PC, as closely as QEMU can: q35 without a PS/2 controller, UEFI, a
# 2560x1440 screen, 4 CPUs, booted from a USB stick on xHCI with USB keyboard +
# mouse and an e1000. The *normal* boot, the one real hardware gets. On AHCI
# sits a stranger's FAT disk (no marker file), which must stay untouched: /disk
# is written to at every boot, and it must never be someone's EFI partition.
if [ -n "$ovmf_code" ] && [ -f "$root/dist/buitenzorg-uefi.img" ]; then
  log="$root/dist/boot-realpc.log"
  stick="$root/dist/realpc-stick.img"
  other="$root/dist/realpc-other.img"
  rm -f "$log"
  cp "$root/dist/buitenzorg-uefi.img" "$stick"
  cp "$img" "$other"
  LC_ALL=C sed -i 's/BZDISK  ID /XZDISK  ID /g' "$other"
  other_sum=$(cksum < "$other")
  # writable variables: with read-only ones OVMF saves them in a file NvVars on
  # the first FAT disk it finds, and this step is about what the *kernel* writes
  vars="$root/dist/realpc-vars.fd"
  cp "$ovmf_vars" "$vars"
  timeout --foreground 300 "$qemu" -M q35,i8042=off -m 2G -smp 4 \
    -drive "if=pflash,format=raw,readonly=on,file=$ovmf_code" \
    -drive "if=pflash,format=raw,file=$vars" \
    -drive "id=other,format=raw,file=$other,if=none" -device ahci,id=ahci0 -device ide-hd,drive=other,bus=ahci0.0 \
    -drive "id=stick,format=raw,file=$stick,if=none" -device qemu-xhci,id=xhci \
    -device usb-storage,bus=xhci.0,drive=stick,bootindex=0 -device usb-kbd,bus=xhci.0 -device usb-mouse,bus=xhci.0 \
    -netdev user,id=n0 -device e1000,netdev=n0 -device VGA,xres=2560,yres=1440 \
    -display none -serial "file:$log" -no-reboot &
  qpid=$!
  for _ in $(seq 280); do
    sleep 1
    grep -qF "background start-up done" "$log" 2>/dev/null && break
  done
  sleep 2
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "[boot] mode: normal" "framebuffer 2560x1440" "4 CPU(s) / 3 AP(s)" "1 keyboard(s), 1 mouse/mice, 1 disk(s)" \
    "mounted /disk (FAT16, rw, journaled) on usb" "MILESTONE: NIC OK (e1000" "[boot] background start-up done"
  if grep -qaE "PANIC|mounted /disk .* on ahci" "$log"; then
    echo "SMOKE TEST FAILED (boot-realpc.log): panic, or /disk went to the other disk" >&2; exit 1
  fi
  if [ "$(cksum < "$other")" != "$other_sum" ]; then
    echo "SMOKE TEST FAILED (boot-realpc.log): the other disk was written to" >&2; exit 1
  fi
  if ! grep -qa "administrator" "$stick" || ! grep -qaF "[boot] mode: normal" "$stick"; then
    echo "SMOKE TEST FAILED (boot-realpc.log): the accounts or BOOTLOG.TXT did not reach the stick" >&2; exit 1
  fi
  rm -f "$stick" "$other" "$vars"
  echo "smoke [realpc]: UEFI on q35 without PS/2, 2560x1440: /disk on a USB stick (rw), USB input, e1000 + DHCP, the other FAT disk untouched"
else
  skip "smoke [realpc]: skipped (no OVMF)"
fi

# Limine boot (multi-arch M1): the same kernel through the Limine protocol,
# UEFI, 2 CPUs, /disk on an MBR FAT partition. Needs OVMF + the Limine
# binaries (scripts/fetch-limine.sh) so bzimage built the image.
if [ -n "$ovmf_code" ] && [ -f "$root/dist/buitenzorg-limine-uefi.img" ]; then
  log="$root/dist/boot-limine.log"
  rm -f "$log"
  # writable vars copy: with read-only vars OVMF writes NvVars into the image's
  # FAT root, which can fill a FAT16 root and fail DISK WRITE (seen in CI)
  cp "$ovmf_vars" "$root/dist/limine-vars.fd"
  timeout --foreground 450 "$qemu" "${selftest[@]}" \
    -drive "if=pflash,format=raw,readonly=on,file=$ovmf_code" \
    -drive "if=pflash,format=raw,file=$root/dist/limine-vars.fd" \
    -drive "format=raw,file=$root/dist/buitenzorg-limine-uefi.img" -smp 2 \
    -m 512M -audiodev none,id=snd0 -device AC97,audiodev=snd0 \
    -display none -serial "file:$log" -no-reboot &
  qpid=$!
  for _ in $(seq 420); do
    sleep 1
    grep -q "BUITENZORG READY" "$log" 2>/dev/null && break
  done
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "${basic[@]}" "[boot] loader=limine" "MILESTONE: SMP OK (2 CPU(s): 1 AP(s)" "MILESTONE: DISK WRITE OK"
  # MULTIPROC runs C# programs (MPROC.ELF): only when bflat built them.
  if grep -qF "Hello from C#" "$log"; then require "$log" "MILESTONE: MULTIPROC OK"; fi
  echo "smoke [limine]: Limine protocol boot (UEFI) to READY on 2 CPUs, /disk + processes"
else
  skip "smoke [limine]: skipped (needs OVMF and scripts/fetch-limine.sh before the build)"
fi

# Boot manager (bootmgr.rs): a second disk holds "another OS" (a tiny UEFI
# program where Windows keeps its loader, dist/otheros-gpt.img). On a normal
# boot of the Limine image, typed over serial: `boot scan`, `boot apply`,
# `boot default 2`, `restart` -- Limine's menu must then chainload it.
if [ -n "$ovmf_code" ] && [ -f "$root/dist/buitenzorg-limine-uefi.img" ] && [ -f "$root/dist/otheros-gpt.img" ]; then
  log="$root/dist/boot-bootmgr.log"
  rm -f "$log"
  cp "$root/dist/buitenzorg-limine-uefi.img" "$root/dist/bootmgr-test.img"
  cp "$root/dist/otheros-gpt.img" "$root/dist/bootmgr-other.img"
  cp "$ovmf_vars" "$root/dist/bootmgr-vars.fd"
  timeout --foreground 400 "$qemu" \
    -drive "if=pflash,format=raw,readonly=on,file=$ovmf_code" \
    -drive "if=pflash,format=raw,file=$root/dist/bootmgr-vars.fd" \
    -drive "format=raw,file=$root/dist/bootmgr-test.img" -drive "format=raw,file=$root/dist/bootmgr-other.img" \
    -smp 2 -m 512M -display none \
    -chardev "socket,id=ser0,host=127.0.0.1,port=4496,server=on,wait=off,logfile=$log" -serial chardev:ser0 &
  qpid=$!
  for _ in $(seq 240); do
    sleep 1
    grep -q "background start-up done" "$log" 2>/dev/null && break
  done
  if exec 3<>/dev/tcp/127.0.0.1/4496; then
    type_line() { printf '\r' >&3; sleep 1.5; local i; for ((i = 0; i < ${#1}; i++)); do printf '%s' "${1:i:1}" >&3; sleep 0.03; done; printf '\r' >&3; sleep 4; }
    type_line "boot scan"; type_line "boot apply"; type_line "boot default 2"; type_line "restart"
    for _ in $(seq 150); do
      sleep 1
      grep -q "OTHER OS BOOTED" "$log" 2>/dev/null && break
    done
    exec 3>&-
  fi
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "/hd0/EFI/Microsoft/Boot/bootmgfw.efi  guid b2e00000-0000-4000-8000-0000000000b0" "menu boot: 2 entri (1 sistem lain), timeout 5 s" "entri bawaan: 2 (Windows Boot Manager)" "OTHER OS BOOTED: chainloaded from Buitenzorg's boot menu"
  echo "smoke [bootmgr]: another OS found on a GPT disk, written to Limine's menu, chainloaded after a restart"
else
  skip "smoke [bootmgr]: skipped (needs OVMF, the Limine image and dist/otheros-gpt.img -- the x86_64-unknown-uefi target)"
fi
fi # x86_64

if want aarch64; then
# ARM64 (multi-arch M3): the ARM64 kernel through Limine on QEMU `virt`
# (GICv3, Cortex-A72, edk2 firmware, Device Tree: acpi=off -- with ACPI on,
# edk2 hides the DTB).
qemu_arm="$(command -v qemu-system-aarch64 || true)"
arm_fw=""
for f in /usr/share/qemu-efi-aarch64/QEMU_EFI.fd /usr/share/AAVMF/AAVMF_CODE.fd /usr/share/qemu/edk2-aarch64-code.fd; do
  [ -f "$f" ] && { arm_fw="$f"; break; }
done
if [ -n "$qemu_arm" ] && [ -n "$arm_fw" ] && [ -f "$root/dist/buitenzorg-arm64.img" ]; then
  log="$root/dist/boot-arm64.log"
  rm -f "$log"
  timeout --foreground 450 "$qemu_arm" -M virt,gic-version=3,acpi=off -cpu cortex-a72 -smp 2 -m 512M "${selftest[@]}" \
    -bios "$arm_fw" -global virtio-mmio.force-legacy=false -drive "id=d0,format=raw,file=$root/dist/buitenzorg-arm64.img,if=none" \
    -device virtio-blk-device,drive=d0 -device virtio-gpu-device -device ramfb     -netdev user,id=n0 -device virtio-net-device,netdev=n0 -audiodev none,id=vsnd -device virtio-sound-device,audiodev=vsnd \
    -device virtio-keyboard-device -device virtio-tablet-device \
    -monitor tcp:127.0.0.1:4482,server,nowait -display none -serial "file:$log" -no-reboot &
  qpid=$!
  for _ in $(seq 420); do
    sleep 1
    grep -q "ARM64 READY" "$log" 2>/dev/null && break
  done
  # The interactive desktop: type + move/click through the virtio devices.
  sleep 3
  virtio_input "$log" 4482
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "MILESTONE: HELLO KERNEL OK" "loader=limine" "loader DTB: parsed" "MILESTONE: DTB OK" \
    "MILESTONE: ARM64 MEMORY OK" "MILESTONE: MEMORY OK" "MILESTONE: ARM64 ASPACE OK" "MILESTONE: ARM64 CONTEXT OK" "MILESTONE: ARM64 EL0 OK" "Hello from EL0" "MILESTONE: ARM64 RTC OK" "MILESTONE: VIRTIO BLK OK (virtio-mmio" "MILESTONE: ARM64 DISK OK" "MILESTONE: VIRTIO GPU OK" "MILESTONE: DHCP OK"     "MILESTONE: SECURITY OK" "MILESTONE: GFX3D OK" "MILESTONE: FONTS OK" "MILESTONE: ARM64 PSCI OK" "MILESTONE: NETWORK OK" "MILESTONE: VIRTIO NET OK" "MILESTONE: IPV6 NET OK" \
    "MILESTONE: USERS OK" "MILESTONE: TCP OK" "MILESTONE: TCP6 OK" "MILESTONE: DNS OK" "MILESTONE: IPV6 OK" "MILESTONE: FOLDERS OK" "MILESTONE: LONG NAMES OK" "MILESTONE: FILESYSTEMS OK" "MILESTONE: BOOT MANAGER OK" "MILESTONE: JOURNAL OK" "MILESTONE: BZPKG OK" "MILESTONE: PERMISSIONS OK" "MILESTONE: FIREWALL OK" "MILESTONE: REPO OK" "MILESTONE: KEY EVENTS OK" "MILESTONE: MIXER OK" "MILESTONE: BOOT SPLASH OK (" "[desktop] tidied" "MILESTONE: VIRTIO INPUT OK" "MILESTONE: VIRTIO SND OK" "MILESTONE: VIRTIO SND STREAM OK" "MILESTONE: VIRTIO SND CAPTURE OK" "MILESTONE: WIFI KEY OK" "MILESTONE: WPA2 OK" "MILESTONE: WPA3 SAE OK" "MILESTONE: WIFI ROAM OK" "MILESTONE: ARM64 SMP OK (2 CPUs" "MILESTONE: ARM64 TIMER OK" "MILESTONE: ARM64 BOOT OK" "BUITENZORG ARM64 READY" "MILESTONE: CLR OK" "MILESTONE: LLM OK" "MILESTONE: MODEL MANAGER OK" "MILESTONE: ASK OK" "MILESTONE: ARCHIVE OK" "MILESTONE: ARCHIVE SHELL OK" "MILESTONE: PIX SIMD OK" "MILESTONE: APP SANDBOX OK" "MILESTONE: WADAH OK" "MILESTONE: GENART OK" "MILESTONE: VAULT OK" "MILESTONE: LANGBENCH OK (" "MILESTONE: IO SWITCHES OK" "MILESTONE: STARTUP APPS OK" "MILESTONE: REMOTE DESKTOP OK" "MILESTONE: COMPUTE OK (reference" "MILESTONE: CLR GUI OK" "MILESTONE: MANAGED UI OK" "MILESTONE: MANAGED APPS OK" "Studio: 62 checks, 0 failed" "Pemasang: 19 checks, 0 failed" "MILESTONE: TERMINAL TABS OK" "MILESTONE: TOUCHPAD OK" "MILESTONE: SHELL SCRIPT OK" "MILESTONE: MEDIA KEYS OK" "MILESTONE: CLOSE EVENTS OK" "MILESTONE: GAMEPAD OK" "MILESTONE: PAD LAUNCHER OK" "MILESTONE: NOTIFY OK" "MILESTONE: SEARCH OK" "MILESTONE: DEVICE PROFILE OK" "MILESTONE: TOUCH OK" "MILESTONE: OSK OK" "MILESTONE: SHELL PACKAGES OK" "MILESTONE: SHELL SELECT OK" "MILESTONE: SHELL LAYOUTS OK" "MILESTONE: DISPLAY SHELLS OK" "MILESTONE: ROTATION OK" "MILESTONE: HANDHELD OK" "MILESTONE: KIOSK OK" "MILESTONE: VSYNC OK" "MILESTONE: SETTINGS SAVED OK" "MILESTONE: THEME PACKAGES OK" "MILESTONE: ICON PACKS OK" "MILESTONE: DESKTOP SHELL OK" "HelloGui: live clock ticked" "Hello from managed C# on Buitenzorg (RustCLR)!" "checks=2627 failures=" "checks=35 failures=0"
  if grep -qF "program 'hello'" "$log"; then
    require "$log" "Hello from C#!" "MILESTONE: ARM64 CSHARP OK" "MILESTONE: MATANG OK" "MILESTONE: HEAP OK" "MILESTONE: STATICS OK" "MILESTONE: CRASH REPORT OK" "MILESTONE: LARGE PROGRAMS OK" "MILESTONE: UNHANDLED REPORT OK" "MILESTONE: DEBUGGER OK" "MILESTONE: APP PROFILER OK" "MILESTONE: BCL3 OK" "MILESTONE: BCL4 OK" "MILESTONE: ASYNC OK" "MILESTONE: EXCEPTIONS OK" "MILESTONE: GC OK" "MILESTONE: GCMEM OK" "MILESTONE: ARM64 MULTIPROC OK" "MILESTONE: THREAD OK" "MILESTONE: SYNC OK" "frames leaked: 0" "from /disk"       "MILESTONE: BCL OK" "MILESTONE: PROCCTL OK" "MILESTONE: CALC OK" "MILESTONE: GAME OK" "MILESTONE: UI OK"       "MILESTONE: DRAW OK" "MILESTONE: ARM64 DESKTOP FRAME OK" "MILESTONE: ARM64 SMP SCHED OK"
  fi
  echo "smoke [arm64]: ARM64 kernel via Limine: live DTB, PL011, GICv3 + timer, paging + heap + address spaces, threads + EL0 programs, C# apps, preemptive processes + threads, virtio-mmio disk + GPU + net, PL031, PSCI, shared syscalls, C# GUI apps + interactive desktop, 2 CPUs (PSCI)"
  if [ -f "$root/kernel/target/c/aarch64/POSIX.ELF" ]; then
    require "$log" "MILESTONE: POSIX OK" "MILESTONE: APP AIO OK"
    echo "smoke: POSIX C runtime (pthreads + sockets) ok on aarch64"
  fi
  if ! grep -qF "MUSL.ELF not on this image" "$log"; then
    require "$log" "MILESTONE: MUSL OK"
  fi
  if ! grep -qF "BLOOD.ELF not on this image" "$log"; then
    require "$log" "MILESTONE: BLOOD OK"
  fi
  if [ -f "$root/kernel/target/doom/aarch64/DOOM.ELF" ] && [ -f "$root/kernel/target/doom/FREEDOOM.WAD" ]; then
    require "$log" "MILESTONE: DOOM OK"
    echo "smoke [arm64]: DOOM ran through the C runtime"
  fi
else
  skip "smoke [arm64]: skipped (needs qemu-system-aarch64, AAVMF/edk2 firmware and dist/buitenzorg-arm64.img)"
fi
# Raspberry Pi 4 (roadmap R1): kernel8.img as the Pi firmware would start it
# (flat image, EL2, MMU off, x0 = the real Pi Device Tree) on QEMU `raspi4b`:
# GIC-400, PL011, the /soc address translation. An older QEMU has no such board.
kernel8="$root/dist/kernel8.img"
if [ -n "$qemu_arm" ] && [ -f "$kernel8" ] && "$qemu_arm" -M help | grep -q '^raspi4b'; then
  log="$root/dist/boot-rpi4.log"
  rm -f "$log"
  # The SD card image as the card (R3), a copy: the kernel writes to /disk.
  sdargs=()
  if [ -f "$root/dist/buitenzorg-rpi4.img" ]; then
    cp "$root/dist/buitenzorg-rpi4.img" "$root/dist/rpi4-sd-test.img"
    sdargs=(-drive "file=$root/dist/rpi4-sd-test.img,if=sd,format=raw")
  fi
  timeout --foreground 760 "$qemu_arm" -M raspi4b -m 2G -kernel "$kernel8" -append bz.selftest \
    -dtb "$root/kernel/bzkernel/testdata/bcm2711-rpi-4-b.dtb" ${sdargs[@]+"${sdargs[@]}"} -display none -serial "file:$log" -serial null -no-reboot 2>/dev/null &
  qpid=$!
  for _ in $(seq 1080); do
    sleep 1
    grep -q "ARM64 READY" "$log" 2>/dev/null && break
  done
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "BREM" "framebuffer 1280x720" "ARM64 SMP OK (4 CPUs: spin tables" "window system: 1280x720" "MILESTONE: HELLO KERNEL OK" "loader=rpi-direct" "MILESTONE: DTB OK" "MILESTONE: ARM64 MEMORY OK" "MILESTONE: ARM64 ASPACE OK" "MILESTONE: ARM64 CONTEXT OK" "GICv2 at 0xff841000/0xff842000" "MILESTONE: ARM64 TIMER OK" "MILESTONE: ARM64 EL0 OK" "MILESTONE: SECURITY OK" "MILESTONE: GFX3D OK" "MILESTONE: FONTS OK" "MILESTONE: RPI4 BOOT OK" "BUITENZORG ARM64 READY"
  if [ ${#sdargs[@]} -gt 0 ]; then
    require "$log" "MILESTONE: SD CARD OK" "MILESTONE: ARM64 DISK OK (SD card" "wallpaper 'nature' loaded: true" "MILESTONE: MANAGED APPS OK" "Studio: 62 checks, 0 failed" "Pemasang: 19 checks, 0 failed" "MILESTONE: TERMINAL TABS OK" "MILESTONE: TOUCHPAD OK" "Lab Perangkat: 10 checks, 0 failed"
  fi
  # Board I/O for applications (GPIO, I2C, SPI, UART, LEDs, sensors), and the
  # native sample when the C# programs were built.
  require "$log" "MILESTONE: RPI4 IO OK" "MILESTONE: NOTIFY OK" "MILESTONE: SEARCH OK" "MILESTONE: DEVICE PROFILE OK" "MILESTONE: TOUCH OK" "MILESTONE: OSK OK" "MILESTONE: SHELL PACKAGES OK" "MILESTONE: SHELL SELECT OK" "MILESTONE: SHELL LAYOUTS OK" "MILESTONE: DISPLAY SHELLS OK" "MILESTONE: ROTATION OK" "MILESTONE: HANDHELD OK" "MILESTONE: KIOSK OK" "MILESTONE: VSYNC OK" "MILESTONE: SETTINGS SAVED OK" "MILESTONE: THEME PACKAGES OK" "MILESTONE: ICON PACKS OK"
  if grep -q "Hello from C#" "$log"; then
    require "$log" "MILESTONE: HWDEMO OK"
  fi
  echo "smoke [rpi4]: kernel8.img on QEMU raspi4b: direct entry, GICv2, PL011, Device Tree ranges, EL0 programs, mailbox framebuffer + desktop, 4 cores via spin tables, /disk on the SD card"
elif [ -n "$qemu_arm" ] && [ -f "$kernel8" ]; then
  echo "smoke [rpi4]: not run: this QEMU has no raspi4b board (added in QEMU 9.0)"
else
  skip "smoke [rpi4]: skipped (needs qemu-system-aarch64 and dist/kernel8.img)"
fi
# Sulur S0: the same kernel8.img is a Linux arm64 Image. QEMU `virt -kernel`
# (the loader the Android emulator and Cuttlefish also use) boots it with no
# firmware: the kernel finds RAM at 0x40000000, programs ramfb itself through
# fw_cfg DMA at the size bz.screen asks for (a portrait phone screen) and
# takes the device class from bz.profile. Normal boot: straight to the desktop.
if [ -n "$qemu_arm" ] && [ -f "$kernel8" ] && [ -f "$root/dist/buitenzorg-arm64.img" ]; then
  log="$root/dist/boot-phone.log"
  rm -f "$log"
  cp "$root/dist/buitenzorg-arm64.img" "$root/dist/phone-test.img"
  timeout --foreground 200 "$qemu_arm" -M virt,gic-version=3 -cpu cortex-a72 -smp 2 -m 1G -kernel "$kernel8"     -append "bz.profile=phone bz.screen=720x1280" -device ramfb -global virtio-mmio.force-legacy=false     -drive "id=d0,format=raw,file=$root/dist/phone-test.img,if=none" -device virtio-blk-device,drive=d0     -device virtio-keyboard-device -device virtio-multitouch-device -qmp tcp:127.0.0.1:4486,server=on,wait=off -display none -serial "file:$log" -no-reboot 2>/dev/null &
  qpid=$!
  for _ in $(seq 180); do
    sleep 1
    grep -q "background start-up done" "$log" 2>/dev/null && break
  done
  # Sulur S1: a finger swiped up from the bottom edge opens the Start menu
  for _ in 1 2 3; do
    touch_swipe_up 4486
    sleep 2
    grep -q "edge swipe from the bottom" "$log" && break
  done
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "[boot] mode: normal" "loader=image" "framebuffer 720x1280" "window system: 720x1280" "[device] class phone (override boot"     "MILESTONE: ARM64 IMAGE BOOT OK" "device class phone" "BUITENZORG ARM64 READY" "first desktop frame on screen" "background start-up done" "multi-touch 10 contacts" "[touch] edge swipe from the bottom: " "[shell] active: kebun-saku"
  echo "smoke [phone]: kernel8.img as a Linux arm64 Image on QEMU virt -kernel: ramfb 720x1280 portrait, bz.profile=phone, desktop up, Kebun Saku shell chosen, multi-touch edge swipe handled by the shell"
else
  skip "smoke [phone]: skipped (needs qemu-system-aarch64, dist/kernel8.img and dist/buitenzorg-arm64.img)"
fi

# Android phones: the boot.img a phone's bootloader takes with `fastboot boot`.
# QEMU stands in for the bootloader: its own virt tree gets what lk2nd / ABL
# hand over (a simple-framebuffer in a no-map reservation, bz phone-dtb),
# bzimage packs kernel8.img + the /disk ramdisk + that tree into a boot.img,
# unpacks it again, and QEMU boots the parts with no ramfb and no disk: the
# screen must be the bootloader's framebuffer and /disk the ramdisk.
bzimage_tool=""
for t in "$root/dist/bzimage" "$root/kernel/target/release/bzimage" "$root/kernel/target/release/bzimage.exe"; do
  [ -f "$t" ] && { bzimage_tool="$t"; break; }
done
if [ -n "$qemu_arm" ] && [ -f "$kernel8" ] && [ -f "$root/dist/buitenzorg-phone-disk.img" ] && [ -n "$bzimage_tool" ]; then
  chmod +x "$bzimage_tool" 2>/dev/null
  work="$root/dist/phone-bootimg"
  log="$root/dist/boot-phone-bootimg.log"
  rm -rf "$work" "$log"; mkdir -p "$work"
  "$qemu_arm" -M virt,gic-version=3,dumpdtb="$work/virt.dtb" -cpu cortex-a72 -smp 2 -m 1G -display none >/dev/null 2>&1
  "$bzimage_tool" phone-dtb "$work/virt.dtb" "$work/phone.dtb" --fb 0x7c000000 720x1280
  "$bzimage_tool" bootimg --preset qemu --kernel "$kernel8" --ramdisk "$root/dist/buitenzorg-phone-disk.img" --dtb "$work/phone.dtb" -o "$work/boot.img"
  "$bzimage_tool" bootimg --unpack "$work/boot.img" "$work/parts" | tee "$work/unpack.txt"
  timeout --foreground 120 "$qemu_arm" -M virt,gic-version=3 -cpu cortex-a72 -smp 2 -m 1G -kernel "$work/parts/Image" -initrd "$work/parts/ramdisk.img" \
    -dtb "$work/parts/board.dtb" -append "$(cat "$work/parts/cmdline.txt")" -monitor tcp:127.0.0.1:4493,server=on,wait=off \
    -display none -serial "file:$log" -no-reboot 2>/dev/null &
  qpid=$!
  for _ in $(seq 100); do
    sleep 1
    grep -q "background start-up done" "$log" 2>/dev/null && break
  done
  # the desktop must be in the bootloader's framebuffer: read 64 KiB of it back
  rm -f "$work/fb.bin"
  if exec 3<>/dev/tcp/127.0.0.1/4493; then
    sleep 1
    printf 'pmemsave 0x7c100000 65536 "%s"\n' "$(cd "$work" && pwd -W 2>/dev/null || pwd)/fb.bin" >&3
    sleep 3
    exec 3>&-
  fi
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  painted=$(tr -d '\000' < "$work/fb.bin" 2>/dev/null | wc -c)
  echo "smoke [phone-bootimg]: $painted of 65536 framebuffer bytes painted" >> "$log"
  grep -q "id ok" "$work/unpack.txt" || echo "boot image id mismatch" >> "$log"
  [ "${painted:-0}" -gt 16384 ] && echo "framebuffer painted" >> "$log"
  require "$log" "[boot] mode: normal" "loader=image" "the bootloader's simple-framebuffer 720x1280" "ramdisk from the loader" "/disk on memory (disk image from the loader)" \
    "[device] class phone (override boot" "first desktop frame on screen" "background start-up done" "framebuffer painted"
  echo "smoke [phone-bootimg]: Android boot.img (bzimage bootimg, header v2, Image.gz) unpacked and booted on QEMU virt: bootloader simple-framebuffer, /disk from the ramdisk, phone profile, desktop painted into the framebuffer"
else
  skip "smoke [phone-bootimg]: skipped (needs qemu-system-aarch64, dist/kernel8.img, dist/buitenzorg-phone-disk.img and the bzimage tool)"
fi

# Sulur S6/S7: a round 454x454 watch (Bezel shell) and a headless HMI box
# (no compositor, a shell on the serial console). Normal boots.
if [ -n "$qemu_arm" ] && [ -f "$kernel8" ] && [ -f "$root/dist/buitenzorg-arm64.img" ]; then
  for form in watch headless tablet tv; do
    log="$root/dist/boot-$form.log"
    rm -f "$log"
    cp "$root/dist/buitenzorg-arm64.img" "$root/dist/$form-test.img"
    case "$form" in
      watch) append="bz.profile=watch bz.screen=454x454 bz.round=1"; want_marker="background start-up done" ;;
      tablet) append="bz.profile=tablet bz.screen=1280x800"; want_marker="background start-up done" ;;
      tv) append="bz.profile=tv bz.screen=1280x720"; want_marker="background start-up done" ;;
      *) append="bz.profile=hmi bz.headless=1"; want_marker="MILESTONE: HEADLESS OK" ;;
    esac
    timeout --foreground 200 "$qemu_arm" -M virt,gic-version=3 -cpu cortex-a72 -smp 2 -m 1G -kernel "$kernel8" -append "$append" -device ramfb -global virtio-mmio.force-legacy=false -drive "id=d0,format=raw,file=$root/dist/$form-test.img,if=none" -device virtio-blk-device,drive=d0 -display none -serial "file:$log" -no-reboot 2>/dev/null &
    qpid=$!
    for _ in $(seq 180); do
      sleep 1
      grep -q "$want_marker" "$log" 2>/dev/null && break
    done
    kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  done
  require "$root/dist/boot-watch.log" "framebuffer 452x454" "[device] class watch (override boot" "first desktop frame on screen" "[shell] active: bezel"
  require "$root/dist/boot-headless.log" "[device] class hmi (override boot" "headless mode (bz.headless)" "MILESTONE: HEADLESS OK"
  require "$root/dist/boot-tablet.log" "framebuffer 1280x800" "[device] class tablet (override boot" "first desktop frame on screen" "[shell] active: kebun-tablet"
  require "$root/dist/boot-tv.log" "framebuffer 1280x720" "[device] class tv (override boot" "first desktop frame on screen" "[shell] active: layar-lebar"
  echo "smoke [watch]+[headless]+[tablet]+[tv]: round 454x454 watch with the Bezel shell; an HMI box booted headless (serial shell, no compositor); a 1280x800 tablet (Kebun Tablet); a 1280x720 TV (Layar Lebar)"
else
  skip "smoke [watch]: skipped (needs qemu-system-aarch64, dist/kernel8.img and dist/buitenzorg-arm64.img)"
fi

# Sulur S6 Mikro: the MCU watch profile -- RustCLR runs a .NET watch app on a
# Cortex-M4 (QEMU mps2-an386), no OS. Only when scripts/build-mikro.sh ran
# (needs the thumbv7em target + the .NET SDK; CI does not build it).
mikro="$root/userland/mikro/target/thumbv7em-none-eabihf/release/bzmikro"
qemu_m="$(command -v qemu-system-arm || true)"
if [ -n "$qemu_m" ] && [ -f "$mikro" ]; then
  log="$root/dist/boot-mikro.log"
  timeout --foreground 120 "$qemu_m" -M mps2-an386 -nographic -semihosting -kernel "$mikro" > "$log" 2>&1 || true
  require "$log" "Buitenzorg Mikro -- jam" "Mikro: 7 checks, 0 failed" "MILESTONE: MIKRO OK"
  echo "smoke [mikro]: a .NET watch app run by RustCLR on a Cortex-M4 (mps2-an386), no OS"
else
  echo "smoke [mikro]: not built (scripts/build-mikro.sh) -- not run"
fi
fi # aarch64

if want riscv64; then
# RISC-V (multi-arch M4): the RISC-V kernel through Limine on QEMU `virt`
# (OpenSBI -> edk2 in pflash -> Limine; acpi=off so the DTB is handed over).
qemu_rv="$(command -v qemu-system-riscv64 || true)"
rv_code=""; rv_vars=""
for d in /usr/share/qemu-efi-riscv64 /usr/share/qemu; do
  if [ -f "$d/RISCV_VIRT_CODE.fd" ] && [ -f "$d/RISCV_VIRT_VARS.fd" ]; then rv_code="$d/RISCV_VIRT_CODE.fd"; rv_vars="$d/RISCV_VIRT_VARS.fd"; break; fi
  if [ -f "$d/edk2-riscv-code.fd" ] && [ -f "$d/edk2-riscv-vars.fd" ]; then rv_code="$d/edk2-riscv-code.fd"; rv_vars="$d/edk2-riscv-vars.fd"; break; fi
done
if [ -n "$qemu_rv" ] && [ -n "$rv_code" ] && [ -f "$root/dist/buitenzorg-riscv64.img" ]; then
  log="$root/dist/boot-riscv64.log"
  rm -f "$log"
  cp "$rv_vars" "$root/dist/riscv64-vars.fd"
  timeout --foreground 450 "$qemu_rv" -M virt,acpi=off -cpu rv64 -smp 2 -m 512M "${selftest[@]}" \
    -drive "if=pflash,format=raw,unit=0,file=$rv_code,readonly=on" -drive "if=pflash,format=raw,unit=1,file=$root/dist/riscv64-vars.fd" \
    -global virtio-mmio.force-legacy=false -drive "id=d0,format=raw,file=$root/dist/buitenzorg-riscv64.img,if=none" \
    -device virtio-blk-device,drive=d0 -device virtio-gpu-device -device virtio-keyboard-device -device virtio-tablet-device \
    -netdev user,id=n0 -device virtio-net-device,netdev=n0 -audiodev none,id=vsnd -device virtio-sound-device,audiodev=vsnd -device ramfb \
    -monitor tcp:127.0.0.1:4484,server,nowait -display none -serial "file:$log" -no-reboot &
  qpid=$!
  for _ in $(seq 420); do
    sleep 1
    grep -q "RISCV READY" "$log" 2>/dev/null && break
  done
  # The interactive desktop: type + move/click through the virtio devices.
  sleep 3
  virtio_input "$log" 4484
  kill "$qpid" 2>/dev/null; wait "$qpid" 2>/dev/null
  require "$log" "MILESTONE: HELLO KERNEL OK" "loader=limine" "loader DTB: parsed" "MILESTONE: DTB OK" "MILESTONE: RISCV MEMORY OK" "MILESTONE: MEMORY OK" "MILESTONE: RISCV ASPACE OK" "MILESTONE: RISCV CONTEXT OK" "MILESTONE: RISCV TIMER OK" "Hello from U-mode" "MILESTONE: RISCV UMODE OK" "Hello from Rust on RISC-V" "MILESTONE: RISCV ELF OK" "MILESTONE: RISCV USERMEM OK" "MILESTONE: RISCV MULTIPROC OK" "MILESTONE: RISCV THREAD OK" "MILESTONE: RISCV SYNC OK" "MILESTONE: RISCV PROCESSES OK" "MILESTONE: CRASH REPORT OK" "MILESTONE: DEBUGGER OK" "MILESTONE: APP PROFILER OK" "MILESTONE: CLR OK" "MILESTONE: LLM OK" "MILESTONE: MODEL MANAGER OK" "MILESTONE: ASK OK" "MILESTONE: ARCHIVE OK" "MILESTONE: ARCHIVE SHELL OK" "MILESTONE: PIX SIMD OK" "MILESTONE: APP SANDBOX OK" "MILESTONE: WADAH OK" "MILESTONE: GENART OK" "MILESTONE: VAULT OK" "MILESTONE: LANGBENCH OK (" "MILESTONE: IO SWITCHES OK" "MILESTONE: STARTUP APPS OK" "MILESTONE: REMOTE DESKTOP OK" "MILESTONE: COMPUTE OK (reference" "MILESTONE: CLR GUI OK" "MILESTONE: MANAGED UI OK" "MILESTONE: MANAGED APPS OK" "Studio: 62 checks, 0 failed" "Pemasang: 19 checks, 0 failed" "MILESTONE: TERMINAL TABS OK" "MILESTONE: TOUCHPAD OK" "MILESTONE: SHELL SCRIPT OK" "MILESTONE: MEDIA KEYS OK" "MILESTONE: CLOSE EVENTS OK" "MILESTONE: GAMEPAD OK" "MILESTONE: PAD LAUNCHER OK" "MILESTONE: NOTIFY OK" "MILESTONE: SEARCH OK" "MILESTONE: DEVICE PROFILE OK" "MILESTONE: TOUCH OK" "MILESTONE: OSK OK" "MILESTONE: SHELL PACKAGES OK" "MILESTONE: SHELL SELECT OK" "MILESTONE: SHELL LAYOUTS OK" "MILESTONE: DISPLAY SHELLS OK" "MILESTONE: ROTATION OK" "MILESTONE: HANDHELD OK" "MILESTONE: KIOSK OK" "MILESTONE: VSYNC OK" "MILESTONE: SETTINGS SAVED OK" "MILESTONE: THEME PACKAGES OK" "MILESTONE: ICON PACKS OK" "MILESTONE: DESKTOP SHELL OK" "HelloGui: live clock ticked" "Hello from managed C# on Buitenzorg (RustCLR)!" "checks=2627 failures=" "checks=35 failures=0" "MILESTONE: RISCV SMP OK (2 harts" "MILESTONE: RISCV SMP SCHED OK" "MILESTONE: RISCV RTC OK" "MILESTONE: VIRTIO BLK OK (virtio-mmio" "MILESTONE: RISCV DISK OK" "MILESTONE: RISCV PLIC OK" "user programs from /disk" "MILESTONE: VIRTIO GPU OK" "MILESTONE: SECURITY OK" "MILESTONE: GFX3D OK" "MILESTONE: FONTS OK" "MILESTONE: RISCV POWER OK" "MILESTONE: NETWORK OK" "MILESTONE: VIRTIO NET OK" "MILESTONE: RISCV POLYGLOT OK" "MILESTONE: RISCV PROCCTL OK" "MILESTONE: RISCV GUI OK" "MILESTONE: SURFACE OK" "MILESTONE: RISCV DESKTOP FRAME OK" "MILESTONE: USERS OK" "MILESTONE: TCP OK" "MILESTONE: TCP6 OK" "MILESTONE: DNS OK" "MILESTONE: IPV6 OK" "MILESTONE: FOLDERS OK" "MILESTONE: LONG NAMES OK" "MILESTONE: FILESYSTEMS OK" "MILESTONE: BOOT MANAGER OK" "MILESTONE: JOURNAL OK" "MILESTONE: BZPKG OK" "MILESTONE: PERMISSIONS OK" "MILESTONE: FIREWALL OK" "MILESTONE: REPO OK" "MILESTONE: KEY EVENTS OK" "MILESTONE: MIXER OK" "MILESTONE: BOOT SPLASH OK (" "[desktop] tidied" "MILESTONE: VIRTIO INPUT OK" "MILESTONE: VIRTIO SND OK" "MILESTONE: VIRTIO SND STREAM OK" "MILESTONE: VIRTIO SND CAPTURE OK" "MILESTONE: RISCV BOOT OK" "BUITENZORG RISCV READY"
  echo "smoke [riscv64]: RISC-V kernel via Limine: S-mode under OpenSBI, live DTB, NS16550, Sv48 paging + heap + address spaces, SBI timer, context switch, U-mode programs + ECALL, ELF programs as preemptive processes + threads + futexes, PLIC, Goldfish RTC, virtio-mmio /disk + GPU + input + net, shared syscalls + window system, JS/TS/Python, interactive desktop, 2 harts (SBI HSM)"
  if [ -f "$root/kernel/target/c/riscv64/POSIX.ELF" ]; then
    require "$log" "MILESTONE: POSIX OK" "MILESTONE: APP AIO OK"
    echo "smoke: POSIX C runtime (pthreads + sockets) ok on riscv64"
  fi
  if ! grep -qF "MUSL.ELF not on this image" "$log"; then
    require "$log" "MILESTONE: MUSL OK"
  fi
  if [ -f "$root/kernel/target/doom/riscv64/DOOM.ELF" ] && [ -f "$root/kernel/target/doom/FREEDOOM.WAD" ]; then
    require "$log" "MILESTONE: DOOM OK"
    echo "smoke [riscv64]: DOOM ran through the C runtime"
  fi
  needle="$(grep -a -o 'RISCV.TXT = BZRISCV[^[:cntrl:]]*' "$log" | head -1 | sed 's/^RISCV.TXT = //')"
  if [ -z "$needle" ] || ! grep -a -q -F "$needle" "$root/dist/buitenzorg-riscv64.img"; then
    echo "SMOKE TEST FAILED: RISC-V /disk write not found in the image ('$needle')"; exit 1
  fi
  echo "smoke [riscv64]: /disk write persisted to the image ($needle)"
else
  skip "smoke [riscv64]: skipped (needs qemu-system-riscv64, RISC-V edk2 firmware (qemu-efi-riscv64) and dist/buitenzorg-riscv64.img)"
fi
fi # riscv64

# Managed C#: RustCLR's conformance suite (CONFORM.DLL, 1255 checks) must pass
# every check except "blocked workers do not stall the queue" -- a wall-clock
# assertion (32 tasks sleeping 200 ms must finish within 1 s; ~0.85 s even on
# .NET itself) that QEMU's TCG emulation can miss, because every pool worker
# it starts copies the interpreter, which is slow under emulation. Any other
# failed check fails the smoke test.
for pair in x86_64:boot-ide.log aarch64:boot-arm64.log riscv64:boot-riscv64.log; do
  want "${pair%%:*}" || continue
  f="$root/dist/${pair#*:}"; [ -f "$f" ] || continue
  bad="$(grep -a '^FAIL ' "$f" | grep -v '^FAIL blocked workers do not stall the queue' || true)"
  if [ -n "$bad" ]; then echo "SMOKE TEST FAILED (${pair#*:}): RustCLR conformance: $bad" >&2; exit 1; fi
done

echo "SMOKE TEST PASSED ($arch)"
