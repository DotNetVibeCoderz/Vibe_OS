# Needs an administrator (it attaches virtual disks). See
# .github/workflows/ntfs-windows.yml.
param([int[]]$Seeds = @(1, 2, 3), [string]$Tool = "$PSScriptRoot/target/debug/fshost.exe")
$ErrorActionPreference = 'Stop'
$failed = 0

function Invoke-DiskScript([string[]]$Lines) {
    $file = New-TemporaryFile
    $Lines | Set-Content $file
    $out = diskpart.exe /s $file
    if ($LASTEXITCODE) { $out; throw "diskpart failed" }
}

foreach ($seed in $Seeds) {
    $vhd = Join-Path ([IO.Path]::GetTempPath()) "bz$seed.vhd"
    if (Test-Path $vhd) { Remove-Item $vhd }
    # clusters of 4 KiB, then of 64 KiB (larger than an index block), then 1 KiB
    $unit = @(4096, 65536, 1024)[($seed - 1) % 3]
    Invoke-DiskScript "create vdisk file=`"$vhd`" maximum=256 type=fixed", "attach vdisk", "create partition primary", "format fs=ntfs quick label=BZWIN unit=$unit", "assign letter=T"
    # folders as Windows makes them, with DOS names next to the long ones
    fsutil 8dot3name set T: 0 | Out-Null
    foreach ($n in 40, 1500) {
        New-Item -ItemType Directory "T:\Windows $n" | Out-Null
        foreach ($i in 1..$n) { [IO.File]::WriteAllText("T:\Windows $n\Berkas panjang nomor $($i * 7919 % 10007).txt", "windows $i`n") }
    }
    New-Item -ItemType Directory "T:\Tetap" | Out-Null
    [IO.File]::WriteAllText("T:\Tetap\asal.txt", "tetap ada`n")
    Invoke-DiskScript "select vdisk file=`"$vhd`"", "detach vdisk"

    & $Tool ntfs-fill $vhd $seed
    if ($LASTEXITCODE) { $failed++; Write-Host "::error::seed ${seed}: the driver failed"; continue }

    Invoke-DiskScript "select vdisk file=`"$vhd`"", "attach vdisk"
    Start-Sleep 3
    $letter = (Get-Volume -FileSystemLabel BZWIN).DriveLetter
    if (-not $letter) { Invoke-DiskScript "select vdisk file=`"$vhd`"", "select partition 1", "assign letter=T"; $letter = 'T' }
    # read-only: 0 = nothing wrong
    $out = chkdsk "${letter}:"
    $code = $LASTEXITCODE
    Write-Host "seed $seed, clusters of ${unit}: chkdsk says $code"
    if ($code -ne 0) { $failed++; $out | Write-Host; Write-Host "::error::seed ${seed}: chkdsk is not satisfied" }
    # and the same files
    $crc = Add-Type -PassThru -Name "Crc$seed" -MemberDefinition @'
public static uint Of(byte[] d) { uint c = ~0u; foreach (byte b in d) { c ^= b; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320u : c >> 1; } return ~c; }
'@
    $root = "${letter}:\"
    # not into System Volume Information, which is closed to administrators too
    $top = Get-ChildItem -LiteralPath $root -Force | Where-Object { $_.Name -notmatch '^(System Volume Information|\$RECYCLE\.BIN)$' }
    $all = @($top) + @($top | Where-Object PSIsContainer | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Recurse -Force })
    $mine = $all | ForEach-Object {
        $path = $_.FullName.Substring(3).Replace('\', '/')
        if ($_.PSIsContainer) { "d $path" } else {
            $b = [IO.File]::ReadAllBytes($_.FullName)
            "f {0} {1:x8} {2}" -f $b.Length, $crc::Of($b), $path
        }
    }
    $theirs = [IO.File]::ReadAllLines("$vhd.txt")
    $diff = Compare-Object ($mine | Sort-Object) ($theirs | Sort-Object)
    Write-Host "seed ${seed}: $($theirs.Count) files and folders, $(@($diff).Count) differences"
    if ($diff) { $failed++; $diff | Select-Object -First 20 | Out-String | Write-Host; Write-Host "::error::seed ${seed}: Windows reads something else" }
    # Windows can go on from there
    [IO.File]::WriteAllText("${root}Acak A\dari Windows.txt", "bisa`n")
    Remove-Item -Recurse -Force "${root}Acak B"
    $out = chkdsk "${letter}:"
    if ($LASTEXITCODE) { $failed++; $out | Write-Host; Write-Host "::error::seed ${seed}: chkdsk is not satisfied after Windows wrote" }
    Invoke-DiskScript "select vdisk file=`"$vhd`"", "detach vdisk"
    Remove-Item $vhd
}
if ($failed) { throw "$failed failures" }
