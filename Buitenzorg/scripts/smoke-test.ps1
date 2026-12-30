# Boot smoke test (Windows): boot the images in dist/ -- x86-64 on every boot
# medium (IDE/AHCI/NVMe/USB/virtio, UEFI, Limine), ARM64 and RISC-V on QEMU
# `virt` -- and require the milestone markers.
#
# Multi-arch M5 (same switches as smoke-test.sh's SMOKE_ARCH / SMOKE_STRICT):
#   -Arch x86_64|aarch64|riscv64|all   which architecture(s) to boot
#   -Strict                            a skipped step of a selected
#                                      architecture fails the run
param(
    [ValidateSet("all", "x86_64", "aarch64", "riscv64")]
    [string]$Arch = "all",
    [switch]$Strict
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$image = Join-Path $root "dist\buitenzorg-bios.img"
# Every boot below is the self-test boot (bootmode.rs): QEMU's fw_cfg file
# switches on all demos, self-tests and milestones; a normal boot goes
# straight to the desktop (see the [fastboot] step).
$selftest = @('-fw_cfg', 'name=opt/buitenzorg/selftest,string=1')

if (-not (Test-Path $image)) { & (Join-Path $PSScriptRoot "build.ps1") }

function Test-Arch([string]$Name) { return ($Arch -eq "all") -or ($Arch -eq $Name) }
function Skip-Step([string]$Message) {
    Write-Host $Message
    if ($Strict) { Write-Error "SMOKE TEST FAILED: step skipped in strict mode (-Strict)"; exit 1 }
}

$qemu = $env:QEMU
if (-not $qemu) {
    $cmd = Get-Command qemu-system-x86_64 -ErrorAction SilentlyContinue
    if ($cmd) { $qemu = $cmd.Source } else { $qemu = "C:\Program Files\qemu\qemu-system-x86_64.exe" }
}

function Invoke-Boot {
    param([string]$Media, [string]$Log)
    if (Test-Path $Log) { Remove-Item $Log -Force -Confirm:$false }
    $qargs = switch ($Media) {
        # The full IDE run uses 2 CPUs (ring-3 processes on the AP, SMP SCHED);
        # "ide1" re-runs the process tests on a single CPU.
        "ide"  { @('-smp', '2', '-drive', "format=raw,file=$image") }
        "ide1" { @('-drive', "format=raw,file=$image") }
        # AHCI also boots with 2 CPUs: SMP bring-up must start the second one.
        # ...and an xHCI with a hub and a USB keyboard + mouse behind it (R4).
        "ahci" { @('-smp', '2', '-drive', "id=bzdisk,format=raw,file=$image,if=none",
                   '-device', 'ahci,id=ahci0', '-device', 'ide-hd,drive=bzdisk,bus=ahci0.0',
                   '-device', 'qemu-xhci,id=xhci', '-device', 'usb-hub,bus=xhci.0,port=1',
                   '-device', 'usb-kbd,bus=xhci.0,port=1.1', '-device', 'usb-mouse,bus=xhci.0,port=1.2',
                   '-audiodev', 'none,id=usbsnd', '-device', 'usb-audio,bus=xhci.0,port=2,audiodev=usbsnd',
                   # two NUMA nodes, one CPU and half the memory each (numa.rs, ACPI SRAT + SLIT)
                   '-object', 'memory-backend-ram,id=m0,size=256M', '-object', 'memory-backend-ram,id=m1,size=256M',
                   '-numa', 'node,nodeid=0,cpus=0,memdev=m0', '-numa', 'node,nodeid=1,cpus=1,memdev=m1',
                   '-numa', 'dist,src=0,dst=1,val=21') }
        "nvme" { @('-drive', "id=bzdisk,format=raw,file=$image,if=none",
                   '-device', 'nvme,drive=bzdisk,serial=bz0001') }
        "usb"  { @('-drive', "id=bzdisk,format=raw,file=$image,if=none",
                   '-device', 'qemu-xhci,id=xhci', '-device', 'usb-storage,bus=xhci.0,drive=bzdisk') }
        # Multi-arch M2: the boot disk on virtio-blk (2 CPUs).
        # Multi-arch M2: the boot disk on virtio-blk, a virtio keyboard + tablet,
        # and a QEMU monitor to type/move through them once the desktop is up.
        "virtio" { @('-smp', '2', '-drive', "id=bzdisk,format=raw,file=$image,if=none",
                     '-device', 'virtio-blk-pci,drive=bzdisk,bootindex=0,disable-legacy=on',
                     '-device', 'virtio-keyboard-pci', '-device', 'virtio-tablet-pci',
                     '-netdev', 'user,id=n0', '-device', 'virtio-net-pci,netdev=n0,disable-legacy=on',
                     '-device', 'virtio-gpu-pci,max_outputs=2', '-audiodev', 'none,id=vsnd', '-device', 'virtio-sound-pci,audiodev=vsnd',
                     '-monitor', 'tcp:127.0.0.1:4481,server,nowait') }
    }
    # the NVMe boot carries Intel HD Audio with a line-in codec instead of AC'97:
    # HDA playback (mixer stream) and recording (input stream) get tested too
    $audio = if ($Media -eq "nvme") { @('-device', 'intel-hda', '-device', 'hda-duplex,audiodev=snd0') } else { @('-device', 'AC97,audiodev=snd0') }
    $qargs += @('-m', '512M', '-audiodev', 'none,id=snd0') + $audio + @('-display', 'none', '-serial', "file:$Log", '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList ($qargs + $selftest) -PassThru
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $Log) -and (Select-String -Path $Log -Pattern "BUITENZORG READY" -Quiet)) { break }
    }
    if ($Media -eq "virtio") { Send-VirtioInput -Log $Log -Port 4481 }
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
}

# Type a few keys and move/click the pointer through the QEMU monitor; the
# events reach the guest through the virtio keyboard/tablet (QEMU routes input
# to the virtio devices once their driver is active).
function Send-VirtioInput {
    param([string]$Log, [int]$Port)
    try {
        $c = New-Object System.Net.Sockets.TcpClient("127.0.0.1", $Port)
        $w = New-Object System.IO.StreamWriter($c.GetStream())
        $w.AutoFlush = $true
        foreach ($cmd in @("sendkey l", "sendkey s", "sendkey ret", "mouse_move 200 150", "mouse_button 1", "mouse_button 0")) {
            $w.WriteLine($cmd); Start-Sleep -Milliseconds 700
        }
        foreach ($i in 1..20) {
            Start-Sleep -Seconds 1
            if (Select-String -Path $Log -Pattern "VIRTIO INPUT OK" -Quiet) { break }
        }
        $c.Close()
    } catch { Write-Host "smoke [virtio]: monitor not reachable ($_)" }
}

function Send-TouchSwipeUp {
    param([int]$Port)
    # one finger from the bottom edge upwards, through QMP (virtio-multitouch)
    try {
        $c = New-Object System.Net.Sockets.TcpClient("127.0.0.1", $Port)
        $st = $c.GetStream()
        $r = New-Object System.IO.StreamReader($st)
        $w = New-Object System.IO.StreamWriter($st)
        $w.AutoFlush = $true
        [void]$r.ReadLine()
        $w.WriteLine('{"execute":"qmp_capabilities"}'); [void]$r.ReadLine()
        function Mtt($kind, $tid, $axis, $value) { '{"type":"mtt","data":{"type":"' + $kind + '","slot":0,"tracking-id":' + $tid + ',"axis":"' + $axis + '","value":' + $value + '}}' }
        $steps = @(
            (((Mtt begin 1 x 16000), (Mtt data 1 x 16000), (Mtt data 1 y 32700)) -join ','),
            (((Mtt data 1 x 16000), (Mtt data 1 y 31000)) -join ','),
            (((Mtt data 1 x 16000), (Mtt data 1 y 29000)) -join ','),
            (((Mtt data 1 x 16000), (Mtt data 1 y 27000)) -join ','),
            (Mtt end -1 x 0))
        foreach ($e in $steps) {
            $w.WriteLine('{"execute":"input-send-event","arguments":{"events":[' + $e + ']}}'); [void]$r.ReadLine()
            Start-Sleep -Milliseconds 50
        }
        $c.Close()
    } catch { Write-Host "smoke [phone]: QMP not reachable ($_)" }
}

function Assert-Markers {
    param([string]$Log, [string[]]$Markers)
    $content = Get-Content $Log -Raw
    foreach ($marker in $Markers) {
        if ($content -notmatch [regex]::Escape($marker)) {
            Write-Error "SMOKE TEST FAILED ($(Split-Path -Leaf $Log)): missing '$marker'"
            exit 1
        }
    }
}

$basic = @("MILESTONE: HELLO KERNEL OK", "MILESTONE: SCHEDULER OK",
           "MILESTONE: IPC OK", "MILESTONE: WINDOWS OK", "MILESTONE: THEMES OK",
           "MILESTONE: BUAH OK", "MILESTONE: COMPUTE OK", "MILESTONE: WINDOWCTL OK",
           "MILESTONE: SAVER OK", "MILESTONE: CAHAYA OK", "MILESTONE: AI OK",
           "MILESTONE: POWER OK", "MILESTONE: NALAR OK",
           "MILESTONE: VMX OK", "MILESTONE: VM OK", "MILESTONE: VIRTIO OK",
           "MILESTONE: SNAPSHOT OK", "MILESTONE: LAPIS OK",
           "MILESTONE: SCRIPT JS OK", "MILESTONE: SHELL SCRIPT OK", "MILESTONE: MEDIA KEYS OK", "MILESTONE: CLOSE EVENTS OK", "MILESTONE: GAMEPAD OK", "MILESTONE: PAD LAUNCHER OK", "MILESTONE: SCRIPT TS OK", "MILESTONE: SCRIPT PY OK",
           "MILESTONE: POLYGLOT OK", "MILESTONE: BABEL OK",
           "MILESTONE: PAL MEM OK", "MILESTONE: THREADS OK",
           "MILESTONE: SYNC PAL OK", "MILESTONE: HEAP PAL OK",
           "MILESTONE: GCMEM PAL OK", "MILESTONE: BCL PAL OK",
           "MILESTONE: BCL2 PAL OK",
           "MILESTONE: DRAWING2 OK", "MILESTONE: UI TOOLKIT OK",
           "MILESTONE: AUDIO OK", "MILESTONE: AUDIO STREAM OK", "MILESTONE: AUDIO CAPTURE OK", "MILESTONE: AUDIO PANEL OK",
           "MILESTONE: SUITE OK", "MILESTONE: DESKTOP SHELL OK",
           "MILESTONE: SECURITY OK", "MILESTONE: GFX3D OK", "MILESTONE: PROFILER OK", "MILESTONE: IOAPIC OK", "MILESTONE: DEADLINE TIMER OK", "MILESTONE: DTB OK", "MILESTONE: FONTS OK", "MILESTONE: NOTIFY OK", "MILESTONE: SEARCH OK", "MILESTONE: DEVICE PROFILE OK", "MILESTONE: TOUCH OK", "MILESTONE: OSK OK", "MILESTONE: SHELL PACKAGES OK", "MILESTONE: SHELL SELECT OK", "MILESTONE: SHELL LAYOUTS OK", "MILESTONE: DISPLAY SHELLS OK", "MILESTONE: ROTATION OK", "MILESTONE: HANDHELD OK", "MILESTONE: KIOSK OK", "MILESTONE: VSYNC OK", "MILESTONE: SETTINGS SAVED OK", "MILESTONE: THEME PACKAGES OK", "MILESTONE: ICON PACKS OK",
           "BUITENZORG READY")

if (Test-Arch "x86_64") {
# Normal boot (no fw_cfg switch): straight to the desktop, no demos. The
# kernel reports when its first desktop frame was on screen; that must stay
# under the budget (milliseconds of kernel time; the BIOS and loader in front
# of it are QEMU's), and no self-test may have run.
$fastLog = Join-Path $root "dist\boot-fast.log"
if (Test-Path $fastLog) { Remove-Item $fastLog -Force -Confirm:$false }
$fastImg = Join-Path $root "dist\fastboot-test.img"
Copy-Item $image $fastImg -Force
$fargs = @('-smp', '2', '-drive', "format=raw,file=$fastImg", '-m', '512M', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
           '-netdev', 'user,id=rn0', '-device', 'rtl8139,netdev=rn0',
           '-display', 'none', '-serial', "file:$fastLog", '-no-reboot')
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $qemu -ArgumentList $fargs -PassThru
$wall = 0
foreach ($i in 1..1200) {
    Start-Sleep -Milliseconds 250
    if ((Test-Path $fastLog) -and (Select-String -Path $fastLog -Pattern "first desktop frame" -Quiet)) { $wall = $sw.Elapsed.TotalSeconds; break }
}
foreach ($i in 1..60) {
    Start-Sleep -Milliseconds 500
    if (Select-String -Path $fastLog -Pattern "background start-up done" -Quiet) { break }
}
Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Remove-Item $fastImg -Force -ErrorAction SilentlyContinue
Assert-Markers -Log $fastLog -Markers @("[boot] mode: normal", "BUITENZORG READY", "[boot] first desktop frame on screen", "[boot] background start-up done", "MILESTONE: NIC OK (rtl8139")
if (Select-String -Path $fastLog -Pattern "MILESTONE: SCHEDULER OK" -Quiet) {
    Write-Error "SMOKE TEST FAILED (boot-fast.log): the normal boot ran the self-test demos"; exit 1
}
$frameMs = [int]((Select-String -Path $fastLog -Pattern "first desktop frame on screen (\d+) ms").Matches[0].Groups[1].Value)
$budgetMs = 8000
if ($frameMs -gt $budgetMs) {
    Write-Error "SMOKE TEST FAILED (boot-fast.log): first desktop frame $frameMs ms after kernel start (budget $budgetMs ms)"; exit 1
}
Write-Host ("smoke [fastboot]: normal boot -- desktop on screen {0} ms after kernel start, {1:N1} s after QEMU start (BIOS + loader included)" -f $frameMs, $wall)

# The C# compiler on the device (Roslyn on RustCLR): too long for the
# self-test boot, so a normal boot with bz.test=csc starts `csc --selftest`
# once the desktop is up (see smoke-test.sh).
$cscLog = Join-Path $root "dist\boot-csc.log"
if (Test-Path $cscLog) { Remove-Item $cscLog -Force -Confirm:$false }
$cscImg = Join-Path $root "dist\csc-test.img"
Copy-Item $image $cscImg -Force
$cargs = @('-smp', '2', '-drive', "format=raw,file=$cscImg", '-m', '2048M', '-fw_cfg', 'name=opt/buitenzorg/test,string=csc',
           '-display', 'none', '-serial', "file:$cscLog", '-no-reboot')
$p = Start-Process -FilePath $qemu -ArgumentList $cargs -PassThru
foreach ($i in 1..1100) {
    Start-Sleep -Seconds 1
    if ((Test-Path $cscLog) -and (Select-String -Path $cscLog -Pattern "MILESTONE: CSC OK|Csc: \d+ checks|could not start|\[clr\] PANIC" -Quiet)) { break }
}
Start-Sleep -Seconds 1
Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Remove-Item $cscImg -Force -ErrorAction SilentlyContinue
Assert-Markers -Log $cscLog -Markers @("[test] csc --selftest running", "Csc: 28 checks, 0 failed", "MILESTONE: CSC OK")
Write-Host ("smoke [csc]: " + (Select-String -Path $cscLog -Pattern "MILESTONE: CSC OK.*").Matches[0].Value)

# The browser Peramban, when scripts/build-browser.py put it on the image (see
# smoke-test.sh).
# (its name in the folder of /disk says whether it is there)
if ([IO.File]::ReadAllText($image, [Text.Encoding]::GetEncoding(28591)).Contains("PERAMBANELF")) {
    $webLog = Join-Path $root "dist\boot-peramban.log"
    if (Test-Path $webLog) { Remove-Item $webLog -Force -Confirm:$false }
    $webImg = Join-Path $root "dist\peramban-test.img"
    Copy-Item $image $webImg -Force
    $wargs = @('-smp', '2', '-drive', "format=raw,file=$webImg", '-m', '1024M', '-fw_cfg', 'name=opt/buitenzorg/test,string=peramban',
               '-display', 'none', '-serial', "file:$webLog", '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList $wargs -PassThru
    foreach ($i in 1..600) {
        Start-Sleep -Seconds 1
        if ((Test-Path $webLog) -and (Select-String -Path $webLog -Pattern "MILESTONE: PERAMBAN OK|PERAMBAN: \d+ dari|could not start|\[crash\]" -Quiet)) { break }
    }
    Start-Sleep -Seconds 1
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Remove-Item $webImg -Force -ErrorAction SilentlyContinue
    Assert-Markers -Log $webLog -Markers @("[test] peramban --selftest running", "MILESTONE: PERAMBAN OK")
    Write-Host ("smoke [peramban]: " + (Select-String -Path $webLog -Pattern "MILESTONE: PERAMBAN OK.*").Matches[0].Value)
} else {
    Write-Host "smoke [peramban]: not built (scripts/build-browser.py): skipped"
}

# USB hot-plug: a normal boot with an xHCI and an empty hub, then -- through
# the QEMU monitor -- a keyboard on a root port, a mouse behind the hub and a
# stick are plugged in (the stick must be mounted at /usb0), then all three
# pulled out again (released, /usb0 unmounted) while the desktop keeps running.
$hpLog = Join-Path $root "dist\boot-hotplug.log"
if (Test-Path $hpLog) { Remove-Item $hpLog -Force -Confirm:$false }
$hpImg = Join-Path $root "dist\hotplug-test.img"
$hpStick = Join-Path $root "dist\hotplug-stick.img"
Copy-Item $image $hpImg -Force
Copy-Item $image $hpStick -Force
$hargs = @('-smp', '2', '-drive', "format=raw,file=$hpImg", '-m', '512M', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
           '-device', 'qemu-xhci,id=xhci', '-device', 'usb-hub,bus=xhci.0,port=1',
           '-monitor', 'tcp:127.0.0.1:4485,server,nowait', '-display', 'none', '-serial', "file:$hpLog", '-no-reboot')
$p = Start-Process -FilePath $qemu -ArgumentList $hargs -PassThru
function Wait-Log([string]$Pattern, [int]$Seconds) {
    foreach ($i in 1..($Seconds * 2)) {
        Start-Sleep -Milliseconds 500
        if ((Test-Path $hpLog) -and (Select-String -Path $hpLog -Pattern $Pattern -Quiet)) { return $true }
    }
    return $false
}
$hpOk = Wait-Log "background start-up done" 300
if ($hpOk) {
    try {
        $c = New-Object System.Net.Sockets.TcpClient("127.0.0.1", 4485)
        $w = New-Object System.IO.StreamWriter($c.GetStream()); $w.AutoFlush = $true
        $stickPath = $hpStick -replace '\\', '/'
        $w.WriteLine("device_add usb-kbd,bus=xhci.0,port=2,id=hk"); $null = Wait-Log "port 2: .*keyboard" 30
        $w.WriteLine("device_add usb-mouse,bus=xhci.0,port=1.2,id=hm"); $null = Wait-Log "port 1\.2: .*mouse" 30
        $w.WriteLine("drive_add 0 if=none,id=stick,format=raw,file=$stickPath")
        Start-Sleep -Seconds 1
        $w.WriteLine("device_add usb-storage,bus=xhci.0,port=3,id=hs,drive=stick"); $null = Wait-Log "USB HOTPLUG DISK OK" 60
        foreach ($d in @("hk", "hm", "hs")) { $w.WriteLine("device_del $d"); Start-Sleep -Seconds 3 }
        $null = Wait-Log "usb0 unmounted" 30
        $c.Close()
    } catch { Write-Host "smoke [hotplug]: monitor not reachable ($_)" }
}
Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Remove-Item $hpImg, $hpStick -Force -ErrorAction SilentlyContinue
Assert-Markers -Log $hpLog -Markers @("hub slot", "watching its ports", "keyboard (HID boot protocol)", "mouse (HID boot protocol)",
    "MILESTONE: USB HOTPLUG DISK OK", "keyboard unplugged", "mouse unplugged", "MiB unplugged", "/usb0 unmounted")
if (Select-String -Path $hpLog -Pattern "] PANIC:" -SimpleMatch -Quiet) { Write-Error "SMOKE TEST FAILED (boot-hotplug.log): kernel panic"; exit 1 }
Write-Host "smoke [hotplug]: keyboard (root port), mouse (behind a hub) and a stick plugged in after boot, the stick mounted at /usb0; all three unplugged and released"

# ACPI S3: a normal boot without a network card (`-nic none`: S3 is refused
# for devices without resume code), `bz.test=s3` suspends a few seconds after
# the first frame; the monitor wakes the machine (`system_wakeup`) once QEMU
# reports it suspended, and the kernel checks the timer, /disk and the CPUs.
$s3Log = Join-Path $root "dist\boot-s3.log"
if (Test-Path $s3Log) { Remove-Item $s3Log -Force -Confirm:$false }
$s3Img = Join-Path $root "dist\s3-test.img"
Copy-Item $image $s3Img -Force
$sargs = @('-smp', '2', '-drive', "format=raw,file=$s3Img", '-m', '512M', '-nic', 'none', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
           '-fw_cfg', 'name=opt/buitenzorg/test,string=s3',
           '-monitor', 'tcp:127.0.0.1:4491,server,nowait', '-display', 'none', '-serial', "file:$s3Log", '-no-reboot')
$p = Start-Process -FilePath $qemu -ArgumentList $sargs -PassThru
function Wait-S3([string]$Pattern, [int]$Seconds) {
    foreach ($i in 1..($Seconds * 2)) {
        Start-Sleep -Milliseconds 500
        if ((Test-Path $s3Log) -and (Select-String -Path $s3Log -Pattern $Pattern -Quiet)) { return $true }
    }
    return $false
}
if (Wait-S3 "S3: suspending|S3 FAILED" 300) {
    try {
        Start-Sleep -Seconds 4
        $c = New-Object System.Net.Sockets.TcpClient("127.0.0.1", 4491)
        $w = New-Object System.IO.StreamWriter($c.GetStream()); $w.AutoFlush = $true
        $w.WriteLine("system_wakeup")
        $null = Wait-S3 "ACPI S3 OK|S3 FAILED" 120
        $c.Close()
    } catch { Write-Host "smoke [s3]: monitor not reachable ($_)" }
}
Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 500
Remove-Item $s3Img -Force -ErrorAction SilentlyContinue
Assert-Markers -Log $s3Log -Markers @("S3: suspending", "MILESTONE: ACPI S3 OK", "1/1 CPU lain kembali")
if (Select-String -Path $s3Log -Pattern "] PANIC:" -SimpleMatch -Quiet) { Write-Error "SMOKE TEST FAILED (boot-s3.log): kernel panic"; exit 1 }
Write-Host ("smoke [s3]: " + (Select-String -Path $s3Log -Pattern "MILESTONE: ACPI S3 OK.*").Matches[0].Value)

# bz-link: the host CLI (sdk/bz) talks to a running device over BZDP (UDP
# 7070): the service starts at boot from a fw_cfg pairing code, `bz` runs a
# shell line and reads its output, deploys a script that runs as its own
# process (its print() reaches the serial log), and pulls a file back.
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$bzDir = Join-Path $root "dist\bz"
$bzOk = $false
if ($dotnet) {
    & dotnet build (Join-Path $root "sdk\bz\bz.csproj") -c Release -nologo -v q -o $bzDir 2>&1 | Out-Null
    $bzOk = ($LASTEXITCODE -eq 0) -and (Test-Path (Join-Path $bzDir "bz.dll"))
}
if (-not $bzOk) {
    Write-Host "smoke [bzlink]: skipped (no .NET 10 SDK to build sdk/bz)"
} else {
    $linkLog = Join-Path $root "dist\boot-bzlink.log"
    if (Test-Path $linkLog) { Remove-Item $linkLog -Force -Confirm:$false }
    $linkImg = Join-Path $root "dist\bzlink-test.img"
    Copy-Item $image $linkImg -Force
    $largs = @('-smp', '2', '-drive', "format=raw,file=$linkImg", '-m', '512M',
               '-netdev', 'user,id=n0,hostfwd=udp::7171-:7070,hostfwd=tcp::1235-:1234,hostfwd=tcp::7172-:7070', '-device', 'e1000,netdev=n0',
               '-fw_cfg', 'name=opt/buitenzorg/deploy,string=4321',
               '-display', 'none', '-serial', "file:$linkLog", '-serial', 'tcp:127.0.0.1:4557,server=on,wait=off', '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList $largs -PassThru
    foreach ($i in 1..480) {
        Start-Sleep -Milliseconds 250
        if ((Test-Path $linkLog) -and (Select-String -Path $linkLog -Pattern "background start-up done" -Quiet)) { break }
    }
    $env:BZ_DEVICE = "127.0.0.1:7171"; $env:BZ_CODE = "4321"
    $bz = Join-Path $bzDir "bz.dll"
    $script = Join-Path $root "dist\BZLINK.JS"
    Set-Content -Path $script -Value 'print("BZLINK " + (6 * 7));' -Encoding ascii
    $hello = (& dotnet $bz device 2>&1) -join "`n"
    $echo = (& dotnet $bz run "echo hello-bzlink" 2>&1) -join "`n"
    $dep = (& dotnet $bz deploy $script --follow 4 2>&1) -join "`n"
    # the console debugger on the PC: record + replay of the deployed script
    $rdbg = (& dotnet $bz debug --remote $script --commands "v;l;q" 2>&1) -join "`n"
    $pulled = Join-Path $root "dist\bzlink-pull.txt"
    $pull = (& dotnet $bz pull /disk/BATANG.TXT $pulled 2>&1) -join "`n"
    # the VS Code debug adapter: a whole DAP session against the device (the
    # native part runs when the C# crashme program is on the image)
    $dap = (& dotnet $bz dap --check --native crashme Crash__Level2 Crash__Level1 2>&1) -join "`n"
    # the per-app profiler from the PC (crashme is a C# program: only when it is on the image)
    $prof = (& dotnet $bz prof crashme spin 2>&1) -join "`n"
    # a package repository on this machine: update, install with a dependency, upgrade
    $repo = (& dotnet $bz repo --check --port 8089 2>&1) -join "`n"
    # C# compiled on this machine for the device, then run there
    $rbuild = (& dotnet $bz build-server --check --port 8090 2>&1) -join "`n"
    # the GDB stub, driven with GDB's packets over TCP (crashme: when it is on the image)
    $gdbc = (& dotnet $bz gdb-check --tcp 127.0.0.1:1235 2>&1) -join "`n"
    # the same protocol over TCP and over the PC's COM2 (QEMU's second serial port as a socket)
    $env:BZ_DEVICE = "tcp://127.0.0.1:7172"
    $overTcp = (& dotnet $bz run "echo over-tcp" 2>&1) -join "`n"
    $env:BZ_DEVICE = "tcp://127.0.0.1:4557"
    $overCom2 = (& dotnet $bz run "echo over-com2" 2>&1) -join "`n"
    $env:BZ_DEVICE = "127.0.0.1:7171"
    # a program's own log, and the audit log of what this step did
    $null = (& dotnet $bz run "run helloclr" 2>&1)
    $applog = ""
    foreach ($i in 1..30) { Start-Sleep 2; $applog = (& dotnet $bz logs helloclr 2>&1) -join "`n"; if ($applog -match "Hello from managed C#") { break } }
    $audit = (& dotnet $bz run "deploy log 200" 2>&1) -join "`n"
    # hot reload from the PC: bz deploy --watch, then a save on this machine
    # reaches the running UI script, which reloads in its window
    $hotJs = Join-Path $root "dist\BZHOT.JS"
    Set-Content -Path $hotJs -Value 'window("Hot", 160, 90); print("BZHOT satu"); while (running()) { present(); }' -Encoding ascii
    $watchJob = Start-Job -ScriptBlock { param($b, $f) $env:BZ_DEVICE = "127.0.0.1:7171"; $env:BZ_CODE = "4321"; & dotnet $b deploy $f --watch-seconds 40 2>&1 } -ArgumentList $bz, $hotJs
    foreach ($i in 1..60) { Start-Sleep 1; if (Select-String -Path $linkLog -Pattern "BZHOT satu" -Quiet) { break } }
    Start-Sleep 1
    Set-Content -Path $hotJs -Value 'window("Hot", 160, 90); print("BZHOT dua"); while (running()) { present(); }' -Encoding ascii
    foreach ($i in 1..40) { Start-Sleep 1; if (Select-String -Path $linkLog -Pattern "BZHOT dua" -Quiet) { break } }
    $watchOut = (Receive-Job -Job $watchJob -Wait -AutoRemoveJob 2>&1) -join "`n"
    Remove-Item $hotJs -Force -ErrorAction SilentlyContinue
    Remove-Item Env:BZ_DEVICE, Env:BZ_CODE -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 500
    Remove-Item $linkImg, $script -Force -ErrorAction SilentlyContinue
    $fail = $null
    if ($hello -notmatch "Buitenzorg OS x86-64") { $fail = "bz device: $hello" }
    elseif ($echo -notmatch "hello-bzlink") { $fail = "bz run: $echo" }
    elseif ($dep -notmatch "/disk/BZLINK.JS") { $fail = "bz deploy: $dep" }
    elseif (-not (Select-String -Path $linkLog -Pattern "BZLINK 42" -Quiet)) { $fail = "the deployed script did not print 'BZLINK 42' (bz deploy said: $dep)" }
    elseif (-not ((Test-Path $pulled) -and ((Get-Content $pulled -Raw) -match "Akar menembus tanah"))) { $fail = "bz pull: $pull" }
    elseif ($rdbg -notmatch "1 henti direkam" -or $rdbg -notmatch "baris 1") { $fail = "bz debug --remote: $rdbg" }
    elseif ($dap -notmatch "bz dap: \d+ checks, 0 failed") { $fail = "bz dap --check: $dap" }
    elseif ($prof -match "prof: memprofil" -and $prof -notmatch "Crash__Hot") { $fail = "bz prof: $prof" }
    elseif ($repo -notmatch "bz repo: [0-9]+ checks, 0 failed") { $fail = "bz repo --check: $repo" }
    elseif ($rbuild -notmatch "bz build-server: [0-9]+ checks, 0 failed") { $fail = "bz build-server --check: $rbuild" }
    elseif ($gdbc -notmatch "bz gdb-check: [0-9]+ checks, 0 failed") { $fail = "bz gdb-check: $gdbc" }
    elseif ($overTcp -notmatch "over-tcp") { $fail = "bz over TCP: $overTcp" }
    elseif ($overCom2 -notmatch "over-com2") { $fail = "bz over serial COM2: $overCom2" }
    elseif ($applog -notmatch "Hello from managed C#") { $fail = "bz logs helloclr: $applog" }
    elseif ($audit -notmatch "tcp .*exec echo over-tcp" -or $audit -notmatch "serial COM2 .*exec echo over-com2" -or $audit -notmatch "write /disk/BZLINK.JS .*sha256") { $fail = "deploy log (audit): $audit" }
    elseif (-not (Select-String -Path $linkLog -Pattern "BZHOT.JS: dimuat ulang" -Quiet) -or -not (Select-String -Path $linkLog -Pattern "BZHOT dua" -Quiet)) { $fail = "bz deploy --watch: the running script did not reload ($watchOut)" }
    Remove-Item $pulled -Force -ErrorAction SilentlyContinue
    if ($fail) { Write-Error "SMOKE TEST FAILED (boot-bzlink.log): $fail"; exit 1 }
    Assert-Markers -Log $linkLog -Markers @("[deploy] service on at boot", "[deploy] exec: echo hello-bzlink", "[deploy] wrote /disk/BZLINK.JS")
    Write-Host "smoke [bzlink]: bz device/run/deploy/pull against a running OS over BZDP (UDP), the deployed script ran, bz dap debugged it, bz repo served packages, bz build-server compiled C#, bz deploy --watch hot-reloaded a running script"
}

$ideLog = Join-Path $root "dist\boot-ide.log"
Invoke-Boot -Media ide -Log $ideLog
$ideMarkers = $basic + @(
    "MILESTONE: MEMORY OK", "MILESTONE: SYSCALL ABI V1 OK", "MILESTONE: PCI OK",
    "MILESTONE: STORAGE OK", "MILESTONE: MOUSE OK", "MILESTONE: PIXELS OK",
    "MILESTONE: VFS OK", "MILESTONE: SERVICES OK", "MILESTONE: ASYNC IO OK", "MILESTONE: ZERO-COPY AIO OK",
    "MILESTONE: NETWORK OK", "MILESTONE: TERMINAL OK", "MILESTONE: THEME OK",
    "MILESTONE: WORKSPACE OK", "MILESTONE: KANOPI OK", "MILESTONE: AUDIO IRQ OK",
    "MILESTONE: CLR OK", "MILESTONE: LLM OK", "MILESTONE: MODEL MANAGER OK", "MILESTONE: ASK OK", "MILESTONE: ARCHIVE OK", "MILESTONE: ARCHIVE SHELL OK", "MILESTONE: PIX SIMD OK", "MILESTONE: APP SANDBOX OK", "MILESTONE: WADAH OK", "MILESTONE: GENART OK", "MILESTONE: VAULT OK", "MILESTONE: LANGBENCH OK (", "MILESTONE: IO SWITCHES OK", "MILESTONE: STARTUP APPS OK", "MILESTONE: REMOTE DESKTOP OK", "MILESTONE: COMPUTE OK (reference", "MILESTONE: CLR GUI OK", "MILESTONE: MANAGED UI OK", "MILESTONE: MANAGED APPS OK", "Studio: 62 checks, 0 failed", "Pemasang: 19 checks, 0 failed", "MILESTONE: TERMINAL TABS OK", "MILESTONE: TOUCHPAD OK", "HelloGui: live clock ticked", "Hello from managed C# on Buitenzorg (RustCLR)!", "checks=2627 failures=", "checks=35 failures=0")
# The C# ring-3 milestones only run when the ELFs were embedded (bflat present).
if (Select-String -Path $ideLog -Pattern "Hello from C#" -Quiet) {
    $ideMarkers += @("Hello from C#!", "MILESTONE: TUNAS OK",
                     "svc-csharp", "MILESTONE: DAHAN OK",
                     "MILESTONE: KEMBANG OK", "MILESTONE: DRAWING OK",
                     "MILESTONE: TASKMGR OK", "MILESTONE: APPVARIANTS OK",
                     "MILESTONE: SERBUK OK", "MILESTONE: PACKAGE OK",
                     "MILESTONE: PERSONALIZE OK",
                     "MILESTONE: MMAP OK", "MILESTONE: MATANG OK",
                     "MILESTONE: THREAD OK", "MILESTONE: SYNC OK",
                     "MILESTONE: HEAP OK", "MILESTONE: STATICS OK", "MILESTONE: CRASH REPORT OK", "MILESTONE: UNHANDLED REPORT OK", "MILESTONE: DEBUGGER OK", "MILESTONE: APP PROFILER OK", "MILESTONE: BCL3 OK", "MILESTONE: BCL4 OK", "MILESTONE: ASYNC OK", "MILESTONE: EXCEPTIONS OK", "MILESTONE: GC OK", "MILESTONE: GCMEM OK",
                     "MILESTONE: BCL OK", "MILESTONE: BCL2 OK",
                     "MILESTONE: DRAW OK",
                     "MILESTONE: UI OK", "MILESTONE: CALC OK",
                     "MILESTONE: GAME OK", "MILESTONE: CLOCK OK",
                     "MILESTONE: PIANO OK", "MILESTONE: STORE OK",
                     "MILESTONE: FILES OK", "MILESTONE: EDITOR OK",
                     "MILESTONE: IMGVIEW OK", "MILESTONE: JPEG OK",
                     "MILESTONE: MULTIPROC OK", "MILESTONE: DISK WRITE OK",
                     "MILESTONE: PROCCTL OK", "MILESTONE: WALLPAPERS OK", "MILESTONE: USERS OK", "MILESTONE: TCP OK", "MILESTONE: TCP6 OK", "MILESTONE: DNS OK", "MILESTONE: WPA2 OK", "MILESTONE: WPA3 SAE OK", "MILESTONE: WIFI ROAM OK", "MILESTONE: IPV6 OK", "MILESTONE: FOLDERS OK", "MILESTONE: LONG NAMES OK", "MILESTONE: FILESYSTEMS OK", "MILESTONE: BOOT MANAGER OK", "MILESTONE: JOURNAL OK", "MILESTONE: BZPKG OK", "MILESTONE: PERMISSIONS OK", "MILESTONE: FIREWALL OK", "MILESTONE: REPO OK", "MILESTONE: KEY EVENTS OK", "MILESTONE: MIXER OK", "MILESTONE: ICONS OK",
                     "MILESTONE: SMP SCHED OK", "MILESTONE: SMP KERNEL OK", "MILESTONE: SMP FINELOCK OK", "MILESTONE: SMP THREADS OK")
}
$ideMarkers += @("MILESTONE: SMP OK (2 CPU(s): 1 AP(s)", "MILESTONE: SMP PERCPU OK", "MILESTONE: HPET OK")
Assert-Markers -Log $ideLog -Markers $ideMarkers
Write-Host "smoke [ide]: all milestones present (2 CPUs, ring-3 on the AP)"
# DOOM (scripts/fetch-doom + build-doom; not in CI): the C runtime + SDL2 subset
if (Test-Path (Join-Path $root "kernel\target\c\x86_64\POSIX.ELF")) {
    Assert-Markers -Log $ideLog -Markers @("MILESTONE: POSIX OK", "MILESTONE: APP AIO OK")
    Write-Host "smoke: POSIX C runtime (pthreads + sockets) ok on x86_64"
}
if (-not (Select-String -Path $ideLog -SimpleMatch "MUSL.ELF not on this image" -Quiet)) {
    Assert-Markers -Log $ideLog -Markers @("MILESTONE: MUSL OK")
}
if (-not (Select-String -Path $ideLog -SimpleMatch "BLOOD.ELF not on this image" -Quiet)) {
    Assert-Markers -Log $ideLog -Markers @("MILESTONE: BLOOD OK")
}
if ((Test-Path (Join-Path $root "kernel\target\doom\x86_64\DOOM.ELF")) -and (Test-Path (Join-Path $root "kernel\target\doom\FREEDOOM.WAD"))) {
    Assert-Markers -Log $ideLog -Markers @("MILESTONE: SDL FRAMES OK", "MILESTONE: DOOM OK")
    Write-Host "smoke [ide]: DOOM (doomgeneric + Freedoom) ran demo1 through the C runtime"
}


# Persistent /disk: the kernel printed the exact contents it wrote to
# /disk/BOOTCNT.TXT. Those bytes must now be inside the disk image file on the
# host — proof the write reached the medium, not just a cache.
$persist = Select-String -Path $ideLog -Pattern 'BOOTCNT\.TXT = (BZPERSIST[^\r\n]*)' | Select-Object -First 1
if (-not $persist) { Write-Error "SMOKE TEST FAILED: kernel did not report BOOTCNT.TXT"; exit 1 }
$needle = $persist.Matches[0].Groups[1].Value
$diskText = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($image))
if (-not $diskText.Contains($needle)) { Write-Error "SMOKE TEST FAILED: '$needle' not found in $image"; exit 1 }
Write-Host "smoke [ide]: /disk write persisted to the image ($needle)"

# Uniprocessor regression: the same process/thread tests on one CPU.
$ide1Log = Join-Path $root "dist\boot-ide1.log"
Invoke-Boot -Media ide1 -Log $ide1Log
$ide1Markers = $basic + @("MILESTONE: SMP OK (1 CPU(s)")
if (Select-String -Path $ide1Log -Pattern "Hello from C#" -Quiet) {
    $ide1Markers += @("MILESTONE: BCL2 OK", "MILESTONE: LARGE PROGRAMS OK", "MILESTONE: THREAD OK", "MILESTONE: SYNC OK", "MILESTONE: MULTIPROC OK", "MILESTONE: PROCCTL OK")
}
Assert-Markers -Log $ide1Log -Markers $ide1Markers
Write-Host "smoke [ide1]: process tests pass on a single CPU"

# virtio-blk boot disk (multi-arch M2): the kernel's own virtio driver must
# carry /disk -- every app, the process tests, and a write that reaches the
# image file on the host.
$vioLog = Join-Path $root "dist\boot-virtio.log"
Invoke-Boot -Media virtio -Log $vioLog
$vioMarkers = $basic + @("MILESTONE: VIRTIO BLK OK", "via virtio-blk", "MILESTONE: DISK WRITE OK", "MILESTONE: VIRTIO INPUT OK", "MILESTONE: VIRTIO NET OK", "MILESTONE: IPV6 NET OK", "MILESTONE: VIRTIO GPU OK", "MILESTONE: VIRTIO SND OK", "dipindah ke layar 2")
if (Select-String -Path $vioLog -Pattern "Hello from C#" -Quiet) {
    $vioMarkers += @("MILESTONE: MULTIPROC OK", "MILESTONE: PROCCTL OK", "MILESTONE: EDITOR OK", "MILESTONE: SMP FINELOCK OK")
}
Assert-Markers -Log $vioLog -Markers $vioMarkers
$persist = Select-String -Path $vioLog -Pattern 'BOOTCNT\.TXT = (BZPERSIST[^\r\n]*)' | Select-Object -First 1
if (-not $persist) { Write-Error "SMOKE TEST FAILED: virtio boot did not report BOOTCNT.TXT"; exit 1 }
$needle = $persist.Matches[0].Groups[1].Value
$diskText = [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($image))
if (-not $diskText.Contains($needle)) { Write-Error "SMOKE TEST FAILED: '$needle' (virtio write) not found in $image"; exit 1 }
Write-Host "smoke [virtio]: /disk on virtio-blk, apps + processes, write persisted ($needle); keyboard + tablet via virtio-input, ARP + ping over virtio-net, desktop on virtio-gpu, tone via virtio-snd"

foreach ($media in @("ahci", "nvme", "usb")) {
    $log = Join-Path $root "dist\boot-$media.log"
    Invoke-Boot -Media $media -Log $log
    Assert-Markers -Log $log -Markers $basic
    if ($media -eq "ahci") {
        Assert-Markers -Log $log -Markers @("MILESTONE: SMP OK (2 CPU(s): 1 AP(s)", "MILESTONE: SMP PERCPU OK",
            "MILESTONE: USB OK (xhci-pci: xHCI, 4 device(s): 1 hub(s), 1 keyboard(s), 1 mouse", "MILESTONE: USB AUDIO OK (1 output(s)", "MILESTONE: NUMA OK (2 nodes from the SRAT")
        Write-Host "smoke [ahci]: second CPU started (SMP); two NUMA nodes; USB hub + keyboard + mouse enumerated on xHCI"
    }
    if ($media -eq "nvme") {
        Assert-Markers -Log $log -Markers @("[hda] input:", "MILESTONE: AUDIO STREAM OK", "MILESTONE: AUDIO CAPTURE OK")
        Write-Host "smoke [nvme]: Intel HD Audio: mixer stream out, line-in recorded through the input stream"
    }
    $on = @{ ahci = "ahci0"; nvme = "nvme0"; usb = "usb" }[$media]
    Assert-Markers -Log $log -Markers @("mounted /disk (FAT16, rw, journaled) on $on")
    Write-Host "smoke [$media]: boots to READY with /disk on $on"
}

# UEFI boot (OVMF, 2 CPUs). UEFI firmware leaves the 8259 PIC fully masked —
# that once hung every UEFI boot at the first timer wait while the BIOS-only
# smoke test stayed green. Needs the OVMF files `bzimage --run --uefi` downloads.
$ovmf = Join-Path $root "kernel\target\ovmf\x64"
$uefiImage = Join-Path $root "dist\buitenzorg-uefi.img"
if ((Test-Path (Join-Path $ovmf "code.fd")) -and (Test-Path $uefiImage)) {
    $log = Join-Path $root "dist\boot-uefi.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    # writable vars copy: with read-only vars OVMF writes NvVars into the image's
    # FAT root, which can fill a FAT16 root and fail DISK WRITE (seen in CI)
    $uefiVars = Join-Path $root "dist\uefi-vars.fd"
    Copy-Item (Join-Path $ovmf 'vars.fd') $uefiVars -Force
    $qargs = @('-drive', "if=pflash,format=raw,readonly=on,file=$(Join-Path $ovmf 'code.fd')",
               '-drive', "if=pflash,format=raw,file=$uefiVars",
               '-drive', "format=raw,file=$uefiImage", '-smp', '2',
               '-m', '512M', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
               '-display', 'none', '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList ($qargs + $selftest) -PassThru
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "BUITENZORG READY" -Quiet)) { break }
    }
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers ($basic + @("MILESTONE: SMP OK (2 CPU(s): 1 AP(s)", "MILESTONE: SMP PERCPU OK"))
    Write-Host "smoke [uefi]: boots to READY on 2 CPUs"
} else {
    Skip-Step "smoke [uefi]: skipped (OVMF not downloaded; run 'cargo run -p bzimage -- --run --uefi' once)"
}

# A modern PC, as closely as QEMU can: q35 without a PS/2 controller, UEFI, a
# 2560x1440 screen, 4 CPUs, booted from a USB stick on xHCI with USB keyboard +
# mouse and an e1000. The *normal* boot, the one real hardware gets. On AHCI
# sits a stranger's FAT disk (no marker file), which must stay untouched: /disk
# is written to at every boot, and it must never be someone's EFI partition.
if ((Test-Path (Join-Path $ovmf "code.fd")) -and (Test-Path $uefiImage)) {
    $log = Join-Path $root "dist\boot-realpc.log"
    $stick = Join-Path $root "dist\realpc-stick.img"
    $other = Join-Path $root "dist\realpc-other.img"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    Copy-Item $uefiImage $stick -Force
    $latin = [Text.Encoding]::GetEncoding(28591)
    [IO.File]::WriteAllBytes($other, $latin.GetBytes($latin.GetString([IO.File]::ReadAllBytes($image)).Replace('BZDISK  ID ', 'XZDISK  ID ')))
    $otherSum = (Get-FileHash $other).Hash
    # writable variables: with read-only ones OVMF saves them in a file NvVars on
    # the first FAT disk it finds, and this step is about what the *kernel* writes
    $vars = Join-Path $root "dist\realpc-vars.fd"
    Copy-Item (Join-Path $ovmf 'vars.fd') $vars -Force
    $qargs = @('-M', 'q35,i8042=off', '-m', '2G', '-smp', '4',
               '-drive', "if=pflash,format=raw,readonly=on,file=$(Join-Path $ovmf 'code.fd')",
               '-drive', "if=pflash,format=raw,file=$vars",
               '-drive', "id=other,format=raw,file=$other,if=none", '-device', 'ahci,id=ahci0', '-device', 'ide-hd,drive=other,bus=ahci0.0',
               '-drive', "id=stick,format=raw,file=$stick,if=none", '-device', 'qemu-xhci,id=xhci',
               '-device', 'usb-storage,bus=xhci.0,drive=stick,bootindex=0', '-device', 'usb-kbd,bus=xhci.0', '-device', 'usb-mouse,bus=xhci.0',
               '-netdev', 'user,id=n0', '-device', 'e1000,netdev=n0', '-device', 'VGA,xres=2560,yres=1440',
               '-display', 'none', '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList $qargs -PassThru
    foreach ($i in 1..280) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -SimpleMatch "background start-up done" -Quiet)) { break }
    }
    Start-Sleep -Seconds 2
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; $p.WaitForExit() }
    Assert-Markers -Log $log -Markers @("[boot] mode: normal", "framebuffer 2560x1440", "4 CPU(s) / 3 AP(s)", "1 keyboard(s), 1 mouse/mice, 1 disk(s)",
        "mounted /disk (FAT16, rw, journaled) on usb", "MILESTONE: NIC OK (e1000", "[boot] background start-up done")
    if (Select-String -Path $log -Pattern "PANIC|mounted /disk .* on ahci" -Quiet) { throw "SMOKE TEST FAILED (boot-realpc.log): panic, or /disk went to the other disk" }
    if ((Get-FileHash $other).Hash -ne $otherSum) { throw "SMOKE TEST FAILED (boot-realpc.log): the other disk was written to" }
    $stickText = $latin.GetString([IO.File]::ReadAllBytes($stick))
    if (-not ($stickText.Contains("administrator") -and $stickText.Contains("[boot] mode: normal"))) { throw "SMOKE TEST FAILED (boot-realpc.log): the accounts or BOOTLOG.TXT did not reach the stick" }
    Remove-Item $stick, $other, $vars -Force -Confirm:$false
    Write-Host "smoke [realpc]: UEFI on q35 without PS/2, 2560x1440: /disk on a USB stick (rw), USB input, e1000 + DHCP, the other FAT disk untouched"
} else {
    Skip-Step "smoke [realpc]: skipped (OVMF not downloaded)"
}

# Limine boot (multi-arch M1): the same kernel through the Limine protocol,
# UEFI, 2 CPUs, /disk on an MBR FAT partition. Needs OVMF + the Limine
# binaries (scripts/fetch-limine.ps1) so bzimage built the image.
$limineImage = Join-Path $root "dist\buitenzorg-limine-uefi.img"
if ((Test-Path (Join-Path $ovmf "code.fd")) -and (Test-Path $limineImage)) {
    $log = Join-Path $root "dist\boot-limine.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    # writable vars copy: with read-only vars OVMF writes NvVars into the image's
    # FAT root, which can fill a FAT16 root and fail DISK WRITE (seen in CI)
    $limineVars = Join-Path $root "dist\limine-vars.fd"
    Copy-Item (Join-Path $ovmf 'vars.fd') $limineVars -Force
    $qargs = @('-drive', "if=pflash,format=raw,readonly=on,file=$(Join-Path $ovmf 'code.fd')",
               '-drive', "if=pflash,format=raw,file=$limineVars",
               '-drive', "format=raw,file=$limineImage", '-smp', '2',
               '-m', '512M', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
               '-display', 'none', '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemu -ArgumentList ($qargs + $selftest) -PassThru
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "BUITENZORG READY" -Quiet)) { break }
    }
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers ($basic + @("[boot] loader=limine", "MILESTONE: SMP OK (2 CPU(s): 1 AP(s)", "MILESTONE: DISK WRITE OK"))
    # MULTIPROC runs C# programs (MPROC.ELF): only when bflat built them.
    if (Select-String -Path $log -Pattern "Hello from C#" -Quiet) { Assert-Markers -Log $log -Markers @("MILESTONE: MULTIPROC OK") }
    Write-Host "smoke [limine]: Limine protocol boot (UEFI) to READY on 2 CPUs, /disk + processes"
} else {
    Skip-Step "smoke [limine]: skipped (needs OVMF and scripts/fetch-limine.ps1 before the build)"
}

# Boot manager (bootmgr.rs): a second disk holds "another OS" (a tiny UEFI
# program where Windows keeps its loader, dist/otheros-gpt.img). On a normal
# boot of the Limine image, typed over serial: `boot scan`, `boot apply`,
# `boot default 2`, `restart` -- Limine's menu must then chainload it.
$otherImage = Join-Path $root "dist\otheros-gpt.img"
if ((Test-Path (Join-Path $ovmf "code.fd")) -and (Test-Path $limineImage) -and (Test-Path $otherImage)) {
    $log = Join-Path $root "dist\boot-bootmgr.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    $bmDisk = Join-Path $root "dist\bootmgr-test.img"
    $bmOther = Join-Path $root "dist\bootmgr-other.img"
    $bmVars = Join-Path $root "dist\bootmgr-vars.fd"
    Copy-Item $limineImage $bmDisk -Force
    Copy-Item $otherImage $bmOther -Force
    Copy-Item (Join-Path $ovmf 'vars.fd') $bmVars -Force
    $logArg = $log -replace '\\', '/'
    $qargs = @('-drive', "if=pflash,format=raw,readonly=on,file=$(Join-Path $ovmf 'code.fd')",
               '-drive', "if=pflash,format=raw,file=$bmVars",
               '-drive', "format=raw,file=$bmDisk", '-drive', "format=raw,file=$bmOther",
               '-smp', '2', '-m', '512M', '-display', 'none',
               '-chardev', "socket,id=ser0,host=127.0.0.1,port=4496,server=on,wait=off,logfile=$logArg", '-serial', 'chardev:ser0')
    $p = Start-Process -FilePath $qemu -ArgumentList $qargs -PassThru
    foreach ($i in 1..240) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "background start-up done" -Quiet)) { break }
    }
    try {
        $client = New-Object System.Net.Sockets.TcpClient("127.0.0.1", 4496)
        $stream = $client.GetStream()
        $send = { param([string]$text) $b = [Text.Encoding]::ASCII.GetBytes($text); $stream.Write($b, 0, $b.Length); $stream.Flush() }
        foreach ($line in @("boot scan", "boot apply", "boot default 2", "restart")) {
            & $send "`r"; Start-Sleep -Milliseconds 1500
            foreach ($ch in $line.ToCharArray()) { & $send ([string]$ch); Start-Sleep -Milliseconds 30 }
            & $send "`r"; Start-Sleep -Seconds 4
        }
        foreach ($i in 1..150) {
            Start-Sleep -Seconds 1
            if (Select-String -Path $log -Pattern "OTHER OS BOOTED" -SimpleMatch -Quiet) { break }
        }
        $client.Close()
    } catch { Write-Host "smoke [bootmgr]: serial connection failed: $_" }
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers @("/hd0/EFI/Microsoft/Boot/bootmgfw.efi  guid b2e00000-0000-4000-8000-0000000000b0", "menu boot: 2 entri (1 sistem lain), timeout 5 s", "entri bawaan: 2 (Windows Boot Manager)", "OTHER OS BOOTED: chainloaded from Buitenzorg's boot menu")
    Write-Host "smoke [bootmgr]: another OS found on a GPT disk, written to Limine's menu, chainloaded after a restart"
} else {
    Skip-Step "smoke [bootmgr]: skipped (needs OVMF, the Limine image and dist\otheros-gpt.img -- the x86_64-unknown-uefi target)"
}
# G3 on a host GPU: virtio-gpu-gl (virglrenderer) with the QEMU copy that
# scripts/setup-virgl.ps1 prepares (Mesa EGL / llvmpipe next to it). The
# kernel runs the 3D self-test twice -- software, then through virgl -- and
# both must pass. Optional: without kernel\target\qemu-gl the step is
# reported and skipped even in strict mode (CI has no host GL).
$qemuGl = Join-Path $root "kernel\target\qemu-gl\qemu-system-x86_64.exe"
if ((Test-Path $qemuGl) -and (Test-Path $image)) {
    $log = Join-Path $root "dist\boot-virgl.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    $copy = Join-Path $root "dist\virgl-test.img"
    Copy-Item $image $copy -Force
    $env:GALLIUM_DRIVER = "llvmpipe"
    $qargs = @('-drive', "format=raw,file=$copy", '-m', '1G', '-smp', '2', '-audiodev', 'none,id=snd0', '-device', 'AC97,audiodev=snd0',
               '-device', 'virtio-gpu-gl-pci', '-display', 'egl-headless', '-L', "`"$(Join-Path (Split-Path -Parent $qemu) 'share')`"",
               '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemuGl -ArgumentList ($qargs + $selftest) -PassThru
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "GFX3D VIRGL OK|GPU \(virgl\) self-test FAILED|virgl\] not used" -Quiet)) { Start-Sleep 1; break }
    }
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Remove-Item $copy -Force -ErrorAction SilentlyContinue
    Assert-Markers -Log $log -Markers @("[virgl] 3D context up", "MILESTONE: GFX3D OK", "MILESTONE: GFX3D VIRGL OK", "MILESTONE: COMPUTE GPU OK (virgl", "MILESTONE: MANAGED APPS OK", "Studio: 62 checks, 0 failed", "Pemasang: 19 checks, 0 failed", "GPU (virgl)): 7 objek")
    Write-Host "smoke [virgl]: 3D API on the host GPU (virtio-gpu-gl): self-test + Ruang 3D through virgl"
} else {
    Write-Host "smoke [virgl]: skipped (no kernel\target\qemu-gl -- scripts\setup-virgl.ps1 prepares one)"
}
} # x86_64

if (Test-Arch "aarch64") {
# ARM64 (multi-arch M3): the ARM64 kernel through Limine on QEMU `virt`
# (GICv3, Cortex-A72, edk2 firmware, Device Tree: acpi=off -- with ACPI on,
# edk2 hides the DTB). Needs qemu-system-aarch64 next to qemu-system-x86_64.
$qemuArm = Join-Path (Split-Path -Parent $qemu) "qemu-system-aarch64.exe"
$armFw = Join-Path (Split-Path -Parent $qemu) "share\edk2-aarch64-code.fd"
$armImage = Join-Path $root "dist\buitenzorg-arm64.img"
if ((Test-Path $qemuArm) -and (Test-Path $armFw) -and (Test-Path $armImage)) {
    $log = Join-Path $root "dist\boot-arm64.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    $qargs = @('-M', 'virt,gic-version=3,acpi=off', '-cpu', 'cortex-a72', '-smp', '2', '-m', '512M', '-bios', "`"$armFw`"",
               '-global', 'virtio-mmio.force-legacy=false',
               '-drive', "`"id=d0,format=raw,file=$armImage,if=none`"", '-device', 'virtio-blk-device,drive=d0',
               '-device', 'virtio-gpu-device', '-device', 'ramfb',
               '-netdev', 'user,id=n0', '-device', 'virtio-net-device,netdev=n0', '-audiodev', 'none,id=vsnd', '-device', 'virtio-sound-device,audiodev=vsnd',
               '-device', 'virtio-keyboard-device', '-device', 'virtio-tablet-device',
               '-monitor', 'tcp:127.0.0.1:4482,server,nowait', '-display', 'none', '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemuArm -ArgumentList ($qargs + $selftest) -PassThru
    # same budget as smoke-test.sh (420 s): the managed app suite runs before READY
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "ARM64 READY" -Quiet)) { break }
    }
    # The interactive desktop (shared desktop loop): type + move/click through
    # the virtio keyboard / tablet.
    Start-Sleep -Seconds 3
    Send-VirtioInput -Log $log -Port 4482
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers @("MILESTONE: HELLO KERNEL OK", "loader=limine", "loader DTB: parsed",
        "MILESTONE: DTB OK", "MILESTONE: ARM64 MEMORY OK", "MILESTONE: MEMORY OK", "MILESTONE: ARM64 ASPACE OK", "MILESTONE: ARM64 CONTEXT OK", "MILESTONE: ARM64 EL0 OK", "Hello from EL0",
        "MILESTONE: ARM64 RTC OK", "MILESTONE: VIRTIO BLK OK (virtio-mmio", "MILESTONE: ARM64 DISK OK", "MILESTONE: VIRTIO GPU OK", "MILESTONE: DHCP OK",
        "MILESTONE: SECURITY OK", "MILESTONE: GFX3D OK", "MILESTONE: FONTS OK", "MILESTONE: ARM64 PSCI OK", "MILESTONE: NETWORK OK", "MILESTONE: VIRTIO NET OK", "MILESTONE: IPV6 NET OK",
        "MILESTONE: USERS OK", "MILESTONE: TCP OK", "MILESTONE: TCP6 OK", "MILESTONE: DNS OK", "MILESTONE: IPV6 OK", "MILESTONE: FOLDERS OK", "MILESTONE: LONG NAMES OK", "MILESTONE: FILESYSTEMS OK", "MILESTONE: BOOT MANAGER OK", "MILESTONE: JOURNAL OK", "MILESTONE: BZPKG OK", "MILESTONE: PERMISSIONS OK", "MILESTONE: FIREWALL OK", "MILESTONE: REPO OK", "MILESTONE: KEY EVENTS OK", "MILESTONE: MIXER OK", "MILESTONE: BOOT SPLASH OK (", "[desktop] tidied", "MILESTONE: VIRTIO INPUT OK", "MILESTONE: VIRTIO SND OK", "MILESTONE: VIRTIO SND STREAM OK", "MILESTONE: VIRTIO SND CAPTURE OK", "MILESTONE: WIFI KEY OK", "MILESTONE: WPA2 OK", "MILESTONE: WPA3 SAE OK", "MILESTONE: WIFI ROAM OK", "MILESTONE: ARM64 SMP OK (2 CPUs", "MILESTONE: ARM64 TIMER OK", "MILESTONE: ARM64 BOOT OK", "BUITENZORG ARM64 READY", "MILESTONE: CLR OK", "MILESTONE: LLM OK", "MILESTONE: MODEL MANAGER OK", "MILESTONE: ASK OK", "MILESTONE: ARCHIVE OK", "MILESTONE: ARCHIVE SHELL OK", "MILESTONE: PIX SIMD OK", "MILESTONE: APP SANDBOX OK", "MILESTONE: WADAH OK", "MILESTONE: GENART OK", "MILESTONE: VAULT OK", "MILESTONE: LANGBENCH OK (", "MILESTONE: IO SWITCHES OK", "MILESTONE: STARTUP APPS OK", "MILESTONE: REMOTE DESKTOP OK", "MILESTONE: COMPUTE OK (reference", "MILESTONE: CLR GUI OK", "MILESTONE: MANAGED UI OK", "MILESTONE: MANAGED APPS OK", "Studio: 62 checks, 0 failed", "Pemasang: 19 checks, 0 failed", "MILESTONE: TERMINAL TABS OK", "MILESTONE: TOUCHPAD OK", "MILESTONE: SHELL SCRIPT OK", "MILESTONE: MEDIA KEYS OK", "MILESTONE: CLOSE EVENTS OK", "MILESTONE: GAMEPAD OK", "MILESTONE: PAD LAUNCHER OK", "MILESTONE: NOTIFY OK", "MILESTONE: SEARCH OK", "MILESTONE: DEVICE PROFILE OK", "MILESTONE: TOUCH OK", "MILESTONE: OSK OK", "MILESTONE: SHELL PACKAGES OK", "MILESTONE: SHELL SELECT OK", "MILESTONE: SHELL LAYOUTS OK", "MILESTONE: DISPLAY SHELLS OK", "MILESTONE: ROTATION OK", "MILESTONE: HANDHELD OK", "MILESTONE: KIOSK OK", "MILESTONE: VSYNC OK", "MILESTONE: SETTINGS SAVED OK", "MILESTONE: THEME PACKAGES OK", "MILESTONE: ICON PACKS OK", "MILESTONE: DESKTOP SHELL OK", "HelloGui: live clock ticked", "Hello from managed C# on Buitenzorg (RustCLR)!", "checks=2627 failures=", "checks=35 failures=0")
    if (Select-String -Path $log -Pattern "program 'hello'" -Quiet) {
        Assert-Markers -Log $log -Markers @("Hello from C#!", "MILESTONE: ARM64 CSHARP OK", "MILESTONE: LARGE PROGRAMS OK", "MILESTONE: MATANG OK",
            "MILESTONE: HEAP OK", "MILESTONE: STATICS OK", "MILESTONE: CRASH REPORT OK", "MILESTONE: UNHANDLED REPORT OK", "MILESTONE: DEBUGGER OK", "MILESTONE: APP PROFILER OK", "MILESTONE: BCL3 OK", "MILESTONE: BCL4 OK", "MILESTONE: ASYNC OK", "MILESTONE: EXCEPTIONS OK", "MILESTONE: GC OK", "MILESTONE: GCMEM OK", "MILESTONE: ARM64 MULTIPROC OK", "MILESTONE: THREAD OK", "MILESTONE: SYNC OK", "frames leaked: 0", "from /disk",
            "MILESTONE: BCL OK", "MILESTONE: PROCCTL OK", "MILESTONE: CALC OK", "MILESTONE: GAME OK", "MILESTONE: UI OK",
            "MILESTONE: DRAW OK", "MILESTONE: ARM64 DESKTOP FRAME OK", "MILESTONE: ARM64 SMP SCHED OK")
    }
    Write-Host "smoke [arm64]: ARM64 kernel via Limine: live DTB, PL011, GICv3 + timer, paging + heap + address spaces, threads + EL0 programs, C# apps, preemptive processes + threads, virtio-mmio disk + GPU + net, PL031, PSCI, shared syscalls, C# GUI apps + interactive desktop, 2 CPUs (PSCI)"
    if (Test-Path (Join-Path $root "kernel\target\c\aarch64\POSIX.ELF")) {
        Assert-Markers -Log $log -Markers @("MILESTONE: POSIX OK", "MILESTONE: APP AIO OK")
        Write-Host "smoke: POSIX C runtime (pthreads + sockets) ok on aarch64"
    }
    if (-not (Select-String -Path $log -SimpleMatch "MUSL.ELF not on this image" -Quiet)) {
        Assert-Markers -Log $log -Markers @("MILESTONE: MUSL OK")
    }
    if (-not (Select-String -Path $log -SimpleMatch "BLOOD.ELF not on this image" -Quiet)) {
        Assert-Markers -Log $log -Markers @("MILESTONE: BLOOD OK")
    }
    if ((Test-Path (Join-Path $root "kernel\target\doom\aarch64\DOOM.ELF")) -and (Test-Path (Join-Path $root "kernel\target\doom\FREEDOOM.WAD"))) {
        Assert-Markers -Log $log -Markers @("MILESTONE: DOOM OK")
        Write-Host "smoke [arm64]: DOOM ran through the C runtime"
    }
} else {
    Skip-Step "smoke [arm64]: skipped (needs qemu-system-aarch64, edk2-aarch64-code.fd and dist\buitenzorg-arm64.img)"
}
# Raspberry Pi 4 (roadmap R1): kernel8.img as the Pi firmware would start it
# (flat image, EL2, MMU off, x0 = the real Pi Device Tree) on QEMU `raspi4b`:
# GIC-400, PL011, the /soc address translation.
$kernel8 = Join-Path $root "dist\kernel8.img"
if ((Test-Path $qemuArm) -and (Test-Path $kernel8)) {
    $log = Join-Path $root "dist\boot-rpi4.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    $piDtb = Join-Path $root "kernel\bzkernel\testdata\bcm2711-rpi-4-b.dtb"
    $qargs = @('-M', 'raspi4b', '-m', '2G', '-kernel', "`"$kernel8`"", '-dtb', "`"$piDtb`"",
               '-display', 'none', '-serial', "`"file:$log`"", '-serial', 'null', '-no-reboot')
    # The SD card image as the card (R3), a copy: the kernel writes to /disk.
    $sdImg = Join-Path $root "dist\buitenzorg-rpi4.img"
    $haveSd = Test-Path $sdImg
    if ($haveSd) {
        $sdCopy = Join-Path $root "dist\rpi4-sd-test.img"
        Copy-Item $sdImg $sdCopy -Force
        $qargs += @('-drive', "`"file=$sdCopy,if=sd,format=raw`"")
    }
    $p = Start-Process -FilePath $qemuArm -ArgumentList ($qargs + @('-append', 'bz.selftest')) -PassThru -RedirectStandardError (Join-Path $root "dist\boot-rpi4.err")
    foreach ($i in 1..1080) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "ARM64 READY" -Quiet)) { break }
    }
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    Assert-Markers -Log $log -Markers @("BREM", "framebuffer 1280x720", "ARM64 SMP OK (4 CPUs: spin tables", "window system: 1280x720", "MILESTONE: HELLO KERNEL OK", "loader=rpi-direct", "MILESTONE: DTB OK", "MILESTONE: ARM64 MEMORY OK", "MILESTONE: ARM64 ASPACE OK", "MILESTONE: ARM64 CONTEXT OK", "GICv2 at 0xff841000/0xff842000", "MILESTONE: ARM64 TIMER OK", "MILESTONE: ARM64 EL0 OK", "MILESTONE: SECURITY OK", "MILESTONE: GFX3D OK", "MILESTONE: FONTS OK", "MILESTONE: RPI4 BOOT OK", "BUITENZORG ARM64 READY")
    if ($haveSd) { Assert-Markers -Log $log -Markers @("MILESTONE: SD CARD OK", "MILESTONE: ARM64 DISK OK (SD card", "wallpaper 'nature' loaded: true", "MILESTONE: MANAGED APPS OK", "Studio: 62 checks, 0 failed", "Pemasang: 19 checks, 0 failed", "MILESTONE: TERMINAL TABS OK", "MILESTONE: TOUCHPAD OK", "Lab Perangkat: 10 checks, 0 failed") }
    # Board I/O for applications, and the native sample when the C# programs were built.
    Assert-Markers -Log $log -Markers @("MILESTONE: RPI4 IO OK", "MILESTONE: NOTIFY OK", "MILESTONE: SEARCH OK", "MILESTONE: DEVICE PROFILE OK", "MILESTONE: TOUCH OK", "MILESTONE: OSK OK", "MILESTONE: SHELL PACKAGES OK", "MILESTONE: SHELL SELECT OK", "MILESTONE: SHELL LAYOUTS OK", "MILESTONE: DISPLAY SHELLS OK", "MILESTONE: ROTATION OK", "MILESTONE: HANDHELD OK", "MILESTONE: KIOSK OK", "MILESTONE: VSYNC OK", "MILESTONE: SETTINGS SAVED OK", "MILESTONE: THEME PACKAGES OK", "MILESTONE: ICON PACKS OK")
    if (Select-String -Path $log -Pattern "Hello from C#" -SimpleMatch -Quiet) { Assert-Markers -Log $log -Markers @("MILESTONE: HWDEMO OK") }
    Write-Host "smoke [rpi4]: kernel8.img on QEMU raspi4b: direct entry, GICv2, PL011, Device Tree ranges, EL0 programs, mailbox framebuffer + desktop, 4 cores via spin tables, /disk on the SD card"
} else {
    Skip-Step "smoke [rpi4]: skipped (needs qemu-system-aarch64 and dist\kernel8.img)"
}
# Sulur S0: the same kernel8.img is a Linux arm64 Image. QEMU `virt -kernel`
# boots it with no firmware: ramfb at the size bz.screen asks for (a portrait
# phone screen) and the device class from bz.profile. Normal boot.
$armDisk = Join-Path $root "dist\buitenzorg-arm64.img"
if ((Test-Path $qemuArm) -and (Test-Path $kernel8) -and (Test-Path $armDisk)) {
    $log = Join-Path $root "dist\boot-phone.log"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    $phoneDisk = Join-Path $root "dist\phone-test.img"
    Copy-Item $armDisk $phoneDisk -Force
    $qargs = @('-M', 'virt,gic-version=3', '-cpu', 'cortex-a72', '-smp', '2', '-m', '1G', '-kernel', "`"$kernel8`"",
               '-append', '"bz.profile=phone bz.screen=720x1280"', '-device', 'ramfb', '-global', 'virtio-mmio.force-legacy=false',
               '-drive', "`"id=d0,format=raw,file=$phoneDisk,if=none`"", '-device', 'virtio-blk-device,drive=d0',
               '-device', 'virtio-keyboard-device', '-device', 'virtio-multitouch-device', '-qmp', 'tcp:127.0.0.1:4486,server=on,wait=off', '-display', 'none', '-serial', "`"file:$log`"", '-no-reboot')
    $p = Start-Process -FilePath $qemuArm -ArgumentList $qargs -PassThru -RedirectStandardError (Join-Path $root "dist\boot-phone.err")
    foreach ($i in 1..180) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "background start-up done" -SimpleMatch -Quiet)) { break }
    }
    # Sulur S1: a finger swiped up from the bottom edge opens the Start menu
    foreach ($i in 1..3) {
        Send-TouchSwipeUp -Port 4486
        Start-Sleep -Seconds 2
        if (Select-String -Path $log -Pattern "edge swipe from the bottom" -SimpleMatch -Quiet) { break }
    }
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    Assert-Markers -Log $log -Markers @("[boot] mode: normal", "loader=image", "framebuffer 720x1280", "window system: 720x1280", "[device] class phone (override boot",
        "MILESTONE: ARM64 IMAGE BOOT OK", "device class phone", "BUITENZORG ARM64 READY", "first desktop frame on screen", "background start-up done", "multi-touch 10 contacts", "[touch] edge swipe from the bottom: ", "[shell] active: kebun-saku")
    Write-Host "smoke [phone]: kernel8.img as a Linux arm64 Image on QEMU virt -kernel: ramfb 720x1280 portrait, bz.profile=phone, desktop up, Kebun Saku shell chosen, multi-touch edge swipe handled by the shell"
} else {
    Skip-Step "smoke [phone]: skipped (needs qemu-system-aarch64, dist\kernel8.img and dist\buitenzorg-arm64.img)"
}
# Android phones: the boot.img a phone's bootloader takes with `fastboot boot`
# (see smoke-test.sh): QEMU's tree + a bootloader simple-framebuffer, packed
# with bzimage bootimg, unpacked, and booted with no ramfb and no disk.
$phoneRam = Join-Path $root "dist\buitenzorg-phone-disk.img"
$bzTool = @((Join-Path $root "dist\bzimage.exe"), (Join-Path $root "kernel\target\release\bzimage.exe")) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ((Test-Path $qemuArm) -and (Test-Path $kernel8) -and (Test-Path $phoneRam) -and $bzTool) {
    $work = Join-Path $root "dist\phone-bootimg"
    $log = Join-Path $root "dist\boot-phone-bootimg.log"
    if (Test-Path $work) { Remove-Item $work -Recurse -Force -Confirm:$false }
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    New-Item -ItemType Directory -Force $work | Out-Null
    & $qemuArm -M "virt,gic-version=3,dumpdtb=$work\virt.dtb" -cpu cortex-a72 -smp 2 -m 1G -display none 2>$null | Out-Null
    & $bzTool phone-dtb "$work\virt.dtb" "$work\phone.dtb" --fb 0x7c000000 720x1280
    & $bzTool bootimg --preset qemu --kernel $kernel8 --ramdisk $phoneRam --dtb "$work\phone.dtb" -o "$work\boot.img"
    $unpack = & $bzTool bootimg --unpack "$work\boot.img" "$work\parts"
    Write-Host $unpack
    $cmdline = (Get-Content "$work\parts\cmdline.txt" -Raw).Trim()
    $qargs = @('-M', 'virt,gic-version=3', '-cpu', 'cortex-a72', '-smp', '2', '-m', '1G', '-kernel', "`"$work\parts\Image`"",
               '-initrd', "`"$work\parts\ramdisk.img`"", '-dtb', "`"$work\parts\board.dtb`"", '-append', "`"$cmdline`"",
               '-monitor', 'tcp:127.0.0.1:4493,server=on,wait=off', '-display', 'none', '-serial', "`"file:$log`"", '-no-reboot')
    $p = Start-Process -FilePath $qemuArm -ArgumentList $qargs -PassThru -RedirectStandardError (Join-Path $root "dist\boot-phone-bootimg.err")
    foreach ($i in 1..100) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "background start-up done" -SimpleMatch -Quiet)) { break }
    }
    # the desktop must be in the bootloader's framebuffer: read 64 KiB of it back
    $fbBin = Join-Path $work "fb.bin"
    try {
        $c = New-Object System.Net.Sockets.TcpClient("127.0.0.1", 4493)
        $w = New-Object System.IO.StreamWriter($c.GetStream())
        Start-Sleep -Seconds 1
        $w.Write("pmemsave 0x7c100000 65536 `"$($fbBin -replace '\\','/')`"`n"); $w.Flush()
        Start-Sleep -Seconds 3
        $c.Close()
    } catch { Write-Host "smoke [phone-bootimg]: monitor not reachable ($_)" }
    Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    $painted = 0
    if (Test-Path $fbBin) { $painted = @([System.IO.File]::ReadAllBytes($fbBin) | Where-Object { $_ -ne 0 }).Count }
    Add-Content -Path $log -Value "smoke [phone-bootimg]: $painted of 65536 framebuffer bytes painted"
    if ($painted -gt 16384) { Add-Content -Path $log -Value "framebuffer painted" }
    if (-not ("$unpack" -match "id ok")) { Add-Content -Path $log -Value "boot image id mismatch" }
    Assert-Markers -Log $log -Markers @("[boot] mode: normal", "loader=image", "the bootloader's simple-framebuffer 720x1280", "ramdisk from the loader", "/disk on memory (disk image from the loader)",
        "[device] class phone (override boot", "first desktop frame on screen", "background start-up done", "framebuffer painted")
    Write-Host "smoke [phone-bootimg]: Android boot.img (bzimage bootimg, header v2, Image.gz) unpacked and booted on QEMU virt: bootloader simple-framebuffer, /disk from the ramdisk, phone profile, desktop painted into the framebuffer"
} else {
    Skip-Step "smoke [phone-bootimg]: skipped (needs qemu-system-aarch64, dist\kernel8.img, dist\buitenzorg-phone-disk.img and the bzimage tool)"
}
# Sulur S6/S7: a round 454x454 watch (Bezel shell) and a headless HMI box.
if ((Test-Path $qemuArm) -and (Test-Path $kernel8) -and (Test-Path $armDisk)) {
    foreach ($form in @("watch", "headless", "tablet", "tv")) {
        $log = Join-Path $root "dist\boot-$form.log"
        if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
        $formDisk = Join-Path $root "dist\$form-test.img"
        Copy-Item $armDisk $formDisk -Force
        switch ($form) {
            "watch" { $append = '"bz.profile=watch bz.screen=454x454 bz.round=1"'; $want = "background start-up done" }
            "tablet" { $append = '"bz.profile=tablet bz.screen=1280x800"'; $want = "background start-up done" }
            "tv" { $append = '"bz.profile=tv bz.screen=1280x720"'; $want = "background start-up done" }
            default { $append = '"bz.profile=hmi bz.headless=1"'; $want = "MILESTONE: HEADLESS OK" }
        }
        $qargs = @('-M', 'virt,gic-version=3', '-cpu', 'cortex-a72', '-smp', '2', '-m', '1G', '-kernel', "`"$kernel8`"", '-append', $append, '-device', 'ramfb', '-global', 'virtio-mmio.force-legacy=false',
                   '-drive', "`"id=d0,format=raw,file=$formDisk,if=none`"", '-device', 'virtio-blk-device,drive=d0', '-display', 'none', '-serial', "`"file:$log`"", '-no-reboot')
        $p = Start-Process -FilePath $qemuArm -ArgumentList $qargs -PassThru -RedirectStandardError (Join-Path $root "dist\boot-$form.err")
        foreach ($i in 1..180) {
            Start-Sleep -Seconds 1
            if ((Test-Path $log) -and (Select-String -Path $log -Pattern $want -SimpleMatch -Quiet)) { break }
        }
        Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue
    }
    Assert-Markers -Log (Join-Path $root "dist\boot-watch.log") -Markers @("framebuffer 452x454", "[device] class watch (override boot", "first desktop frame on screen", "[shell] active: bezel")
    Assert-Markers -Log (Join-Path $root "dist\boot-headless.log") -Markers @("[device] class hmi (override boot", "headless mode (bz.headless)", "MILESTONE: HEADLESS OK")
    Assert-Markers -Log (Join-Path $root "dist\boot-tablet.log") -Markers @("framebuffer 1280x800", "[device] class tablet (override boot", "first desktop frame on screen", "[shell] active: kebun-tablet")
    Assert-Markers -Log (Join-Path $root "dist\boot-tv.log") -Markers @("framebuffer 1280x720", "[device] class tv (override boot", "first desktop frame on screen", "[shell] active: layar-lebar")
    Write-Host "smoke [watch]+[headless]+[tablet]+[tv]: round 454x454 watch with the Bezel shell; an HMI box booted headless (serial shell, no compositor); a 1280x800 tablet (Kebun Tablet); a 1280x720 TV (Layar Lebar)"
} else {
    Skip-Step "smoke [watch]: skipped (needs qemu-system-aarch64, dist\kernel8.img and dist\buitenzorg-arm64.img)"
}
# Sulur S6 Mikro: RustCLR runs a .NET watch app on a Cortex-M4 (QEMU
# mps2-an386), no OS. Only when scriptsuild-mikro.ps1 ran.
$mikro = Join-Path $root "userland\mikro\target\thumbv7em-none-eabihf\release\bzmikro"
$qemuM = Join-Path (Split-Path -Parent $qemu) "qemu-system-arm.exe"
if ((Test-Path $qemuM) -and (Test-Path $mikro)) {
    $log = Join-Path $root "dist\boot-mikro.log"
    $p = Start-Process -FilePath $qemuM -ArgumentList @('-M', 'mps2-an386', '-nographic', '-semihosting', '-kernel', "`"$mikro`"") -PassThru -NoNewWindow -RedirectStandardOutput $log -RedirectStandardError (Join-Path $root "dist\boot-mikro.err")
    if (-not $p.WaitForExit(120000)) { Stop-Process -Id $p.Id -Force -Confirm:$false -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers @("Buitenzorg Mikro -- jam", "Mikro: 7 checks, 0 failed", "MILESTONE: MIKRO OK")
    Write-Host "smoke [mikro]: a .NET watch app run by RustCLR on a Cortex-M4 (mps2-an386), no OS"
} else {
    Write-Host "smoke [mikro]: not built (scriptsuild-mikro.ps1) -- not run"
}
} # aarch64

if (Test-Arch "riscv64") {
# RISC-V (multi-arch M4): the RISC-V kernel through Limine on QEMU `virt`
# (OpenSBI -> edk2 in pflash -> Limine; acpi=off so the DTB is handed over).
# Needs qemu-system-riscv64 + share\edk2-riscv-code.fd next to the x86 QEMU.
$qemuRv = Join-Path (Split-Path -Parent $qemu) "qemu-system-riscv64.exe"
$rvFw = Join-Path (Split-Path -Parent $qemu) "share\edk2-riscv-code.fd"
$rvVarsSrc = Join-Path (Split-Path -Parent $qemu) "share\edk2-riscv-vars.fd"
$rvImage = Join-Path $root "dist\buitenzorg-riscv64.img"
if ((Test-Path $qemuRv) -and (Test-Path $rvFw) -and (Test-Path $rvVarsSrc) -and (Test-Path $rvImage)) {
    $log = Join-Path $root "dist\boot-riscv64.log"
    $rvVars = Join-Path $root "dist\riscv64-vars.fd"
    if (Test-Path $log) { Remove-Item $log -Force -Confirm:$false }
    Copy-Item $rvVarsSrc $rvVars -Force
    $qargs = @('-M', 'virt,acpi=off', '-cpu', 'rv64', '-smp', '2', '-m', '512M',
               '-drive', "`"if=pflash,format=raw,unit=0,file=$rvFw,readonly=on`"",
               '-drive', "`"if=pflash,format=raw,unit=1,file=$rvVars`"",
               '-global', 'virtio-mmio.force-legacy=false',
               '-drive', "`"id=d0,format=raw,file=$rvImage,if=none`"", '-device', 'virtio-blk-device,drive=d0',
               '-device', 'virtio-gpu-device', '-device', 'virtio-keyboard-device', '-device', 'virtio-tablet-device',
               '-netdev', 'user,id=n0', '-device', 'virtio-net-device,netdev=n0', '-audiodev', 'none,id=vsnd', '-device', 'virtio-sound-device,audiodev=vsnd', '-device', 'ramfb',
               '-monitor', 'tcp:127.0.0.1:4484,server,nowait', '-display', 'none', '-serial', "file:$log", '-no-reboot')
    $p = Start-Process -FilePath $qemuRv -ArgumentList ($qargs + $selftest) -PassThru
    foreach ($i in 1..420) {
        Start-Sleep -Seconds 1
        if ((Test-Path $log) -and (Select-String -Path $log -Pattern "RISCV READY" -Quiet)) { break }
    }
    # The interactive desktop (shared desktop loop): type + move/click through
    # the virtio keyboard / tablet.
    Start-Sleep -Seconds 3
    Send-VirtioInput -Log $log -Port 4484
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    Assert-Markers -Log $log -Markers @("MILESTONE: HELLO KERNEL OK", "loader=limine", "loader DTB: parsed", "MILESTONE: DTB OK", "MILESTONE: RISCV MEMORY OK", "MILESTONE: MEMORY OK", "MILESTONE: RISCV ASPACE OK", "MILESTONE: RISCV CONTEXT OK", "MILESTONE: RISCV TIMER OK", "Hello from U-mode", "MILESTONE: RISCV UMODE OK", "Hello from Rust on RISC-V", "MILESTONE: RISCV ELF OK", "MILESTONE: RISCV USERMEM OK", "MILESTONE: RISCV MULTIPROC OK", "MILESTONE: RISCV THREAD OK", "MILESTONE: RISCV SYNC OK", "MILESTONE: RISCV PROCESSES OK", "MILESTONE: CRASH REPORT OK", "MILESTONE: DEBUGGER OK", "MILESTONE: APP PROFILER OK", "MILESTONE: CLR OK", "MILESTONE: LLM OK", "MILESTONE: MODEL MANAGER OK", "MILESTONE: ASK OK", "MILESTONE: ARCHIVE OK", "MILESTONE: ARCHIVE SHELL OK", "MILESTONE: PIX SIMD OK", "MILESTONE: APP SANDBOX OK", "MILESTONE: WADAH OK", "MILESTONE: GENART OK", "MILESTONE: VAULT OK", "MILESTONE: LANGBENCH OK (", "MILESTONE: IO SWITCHES OK", "MILESTONE: STARTUP APPS OK", "MILESTONE: REMOTE DESKTOP OK", "MILESTONE: COMPUTE OK (reference", "MILESTONE: CLR GUI OK", "MILESTONE: MANAGED UI OK", "MILESTONE: MANAGED APPS OK", "Studio: 62 checks, 0 failed", "Pemasang: 19 checks, 0 failed", "MILESTONE: TERMINAL TABS OK", "MILESTONE: TOUCHPAD OK", "MILESTONE: SHELL SCRIPT OK", "MILESTONE: MEDIA KEYS OK", "MILESTONE: CLOSE EVENTS OK", "MILESTONE: GAMEPAD OK", "MILESTONE: PAD LAUNCHER OK", "MILESTONE: NOTIFY OK", "MILESTONE: SEARCH OK", "MILESTONE: DEVICE PROFILE OK", "MILESTONE: TOUCH OK", "MILESTONE: OSK OK", "MILESTONE: SHELL PACKAGES OK", "MILESTONE: SHELL SELECT OK", "MILESTONE: SHELL LAYOUTS OK", "MILESTONE: DISPLAY SHELLS OK", "MILESTONE: ROTATION OK", "MILESTONE: HANDHELD OK", "MILESTONE: KIOSK OK", "MILESTONE: VSYNC OK", "MILESTONE: SETTINGS SAVED OK", "MILESTONE: THEME PACKAGES OK", "MILESTONE: ICON PACKS OK", "MILESTONE: DESKTOP SHELL OK", "HelloGui: live clock ticked", "Hello from managed C# on Buitenzorg (RustCLR)!", "checks=2627 failures=", "checks=35 failures=0", "MILESTONE: RISCV SMP OK (2 harts", "MILESTONE: RISCV SMP SCHED OK", "MILESTONE: RISCV RTC OK", "MILESTONE: VIRTIO BLK OK (virtio-mmio", "MILESTONE: RISCV DISK OK", "MILESTONE: RISCV PLIC OK", "user programs from /disk", "MILESTONE: VIRTIO GPU OK", "MILESTONE: SECURITY OK", "MILESTONE: GFX3D OK", "MILESTONE: FONTS OK", "MILESTONE: RISCV POWER OK", "MILESTONE: NETWORK OK", "MILESTONE: VIRTIO NET OK", "MILESTONE: RISCV POLYGLOT OK", "MILESTONE: RISCV PROCCTL OK", "MILESTONE: RISCV GUI OK", "MILESTONE: SURFACE OK", "MILESTONE: RISCV DESKTOP FRAME OK", "MILESTONE: USERS OK", "MILESTONE: TCP OK", "MILESTONE: TCP6 OK", "MILESTONE: DNS OK", "MILESTONE: IPV6 OK", "MILESTONE: FOLDERS OK", "MILESTONE: LONG NAMES OK", "MILESTONE: FILESYSTEMS OK", "MILESTONE: BOOT MANAGER OK", "MILESTONE: JOURNAL OK", "MILESTONE: BZPKG OK", "MILESTONE: PERMISSIONS OK", "MILESTONE: FIREWALL OK", "MILESTONE: REPO OK", "MILESTONE: KEY EVENTS OK", "MILESTONE: MIXER OK", "MILESTONE: BOOT SPLASH OK (", "[desktop] tidied", "MILESTONE: VIRTIO INPUT OK", "MILESTONE: VIRTIO SND OK", "MILESTONE: VIRTIO SND STREAM OK", "MILESTONE: VIRTIO SND CAPTURE OK", "MILESTONE: RISCV BOOT OK", "BUITENZORG RISCV READY")
    Write-Host "smoke [riscv64]: RISC-V kernel via Limine: S-mode under OpenSBI, live DTB, NS16550, Sv48 paging + heap + address spaces, SBI timer, context switch, U-mode programs + ECALL, ELF programs as preemptive processes + threads + futexes, PLIC, Goldfish RTC, virtio-mmio /disk + GPU + input + net, shared syscalls + window system, JS/TS/Python, interactive desktop, 2 harts (SBI HSM)"
    if (Test-Path (Join-Path $root "kernel\target\c\riscv64\POSIX.ELF")) {
        Assert-Markers -Log $log -Markers @("MILESTONE: POSIX OK", "MILESTONE: APP AIO OK")
        Write-Host "smoke: POSIX C runtime (pthreads + sockets) ok on riscv64"
    }
    if (-not (Select-String -Path $log -SimpleMatch "MUSL.ELF not on this image" -Quiet)) {
        Assert-Markers -Log $log -Markers @("MILESTONE: MUSL OK")
    }
    if ((Test-Path (Join-Path $root "kernel\target\doom\riscv64\DOOM.ELF")) -and (Test-Path (Join-Path $root "kernel\target\doom\FREEDOOM.WAD"))) {
        Assert-Markers -Log $log -Markers @("MILESTONE: DOOM OK")
        Write-Host "smoke [riscv64]: DOOM ran through the C runtime"
    }
    # The file the kernel wrote to /disk must be inside the image file.
    # (QEMU must be gone first: it holds the image open.)
    $p.WaitForExit(15000) | Out-Null
    $rvStamp = Select-String -Path $log -Pattern 'RISCV\.TXT = (BZRISCV[^\r\n]*)' | Select-Object -First 1
    if (-not $rvStamp) { Write-Error "SMOKE TEST FAILED: RISC-V boot did not report RISCV.TXT"; exit 1 }
    $needle = $rvStamp.Matches[0].Groups[1].Value
    if (-not [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($rvImage)).Contains($needle)) { Write-Error "SMOKE TEST FAILED: '$needle' not found in $rvImage"; exit 1 }
    Write-Host "smoke [riscv64]: /disk write persisted to the image ($needle)"
} else {
    Skip-Step "smoke [riscv64]: skipped (needs qemu-system-riscv64, edk2-riscv-code.fd/-vars.fd and dist\buitenzorg-riscv64.img)"
}
} # riscv64

# Managed C#: RustCLR's conformance suite (CONFORM.DLL, some 2400 checks) must pass
# every check except "blocked workers do not stall the queue" -- a wall-clock
# assertion (32 tasks sleeping 200 ms must finish within 1 s; ~0.85 s even on
# .NET itself) that QEMU's TCG emulation can miss, because every pool worker
# it starts copies the interpreter, which is slow under emulation. Any other
# failed check fails the smoke test.
foreach ($pair in @(@("x86_64", "boot-ide.log"), @("aarch64", "boot-arm64.log"), @("riscv64", "boot-riscv64.log"))) {
    if (-not (Test-Arch $pair[0])) { continue }
    $f = Join-Path $root ("dist\" + $pair[1])
    if (-not (Test-Path $f)) { continue }
    $bad = Select-String -Path $f -Pattern '^FAIL ' | Where-Object { $_.Line -notmatch '^FAIL blocked workers do not stall the queue' }
    if ($bad) { Write-Error "SMOKE TEST FAILED ($($pair[1])): RustCLR conformance: $($bad[0].Line)"; exit 1 }
}

Write-Host "SMOKE TEST PASSED ($Arch)" -ForegroundColor Green
