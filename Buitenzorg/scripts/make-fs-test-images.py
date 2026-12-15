"""Filesystem test images for the kernel's fs.rs self-test, made by Linux's
own tools (mkfs.ext2/ext4, mkfs.exfat, mkntfs + ntfs-3g, xorriso): boot
Alpine Linux (virt ISO, SHA-256 pinned) in QEMU, hand it a payload tar on a
second disk, take the images back as a tar on a third, and write them as
sparse files (BZSPARSE, zlib-compressed) to kernel/bzkernel/testdata/fs/*.SPZ,
which bzimage inflates onto /disk/FSTEST/*.SPI.

    python -I scripts/make-fs-test-images.py

Needs QEMU (env QEMU or C:\\Program Files\\qemu) and network access (the ISO,
then Alpine's package mirror inside the VM). Work files go to
kernel/target/fsimages."""
import hashlib, io, zlib, os, shutil, socket, struct, subprocess, sys, tarfile, time, urllib.request

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
d = os.path.join(root, "kernel", "target", "fsimages")
os.makedirs(d, exist_ok=True)
ISO_URL = "https://dl-cdn.alpinelinux.org/alpine/v3.25/releases/x86_64/alpine-virt-3.25.0-x86_64.iso"
ISO_SHA = "185c413aa9120a3a44caa6a63f8591fd4780f20a551fd3f9a7c96851f3c83360"
iso = os.path.join(d, "alpine-virt.iso")
if not os.path.exists(iso) or hashlib.sha256(open(iso, "rb").read()).hexdigest() != ISO_SHA:
    print("downloading", ISO_URL)
    urllib.request.urlretrieve(ISO_URL, iso)
    if hashlib.sha256(open(iso, "rb").read()).hexdigest() != ISO_SHA:
        sys.exit("Alpine ISO checksum mismatch")
qemu = os.environ.get("QEMU") or shutil.which("qemu-system-x86_64") or r"C:\Program Files\qemu\qemu-system-x86_64.exe"


def big(n):
    return bytes(((i * 7) + (i // 4096)) & 0xFF for i in range(n))


files = {
    "Dokumen/Catatan Harian.txt": b"Catatan dari Linux untuk Buitenzorg.\n",
    "Dokumen/Sub Folder/dalam.txt": b"berkas di dalam folder bersarang\n",
    "R\u00e9sum\u00e9 \u2013 Kang.md": b"nama Unicode\n",
    "kosong.txt": b"",
    "besar.bin": big(200000),
}
for i in range(150):
    files["Banyak/berkas nomor %03d dengan nama panjang.txt" % i] = b"%d\n" % i

payload = io.BytesIO()
with tarfile.open(fileobj=payload, mode="w", format=tarfile.GNU_FORMAT) as t:
    for name, data in files.items():
        info = tarfile.TarInfo(name)
        info.size = len(data)
        info.mtime = 1765000000
        t.addfile(info, io.BytesIO(data))
raw = payload.getvalue()
raw += b"\0" * (-len(raw) % (1 << 20) + (1 << 20))
open(os.path.join(d, "payload.img"), "wb").write(raw)
open(os.path.join(d, "out.img"), "wb").write(b"\0" * (64 << 20))

script = r"""
ifconfig eth0 up; udhcpc -i eth0 -q
V=$(cut -d. -f1,2 /etc/alpine-release)
printf 'http://dl-cdn.alpinelinux.org/alpine/v%s/main\nhttp://dl-cdn.alpinelinux.org/alpine/v%s/community\n' $V $V > /etc/apk/repositories
apk update -q && apk add -q e2fsprogs exfatprogs ntfs-3g ntfs-3g-progs xorriso fuse
modprobe ext4; modprobe exfat; modprobe fuse; modprobe loop
mkdir -p /p /w /m && cd /p && tar xf /dev/vda
cd /w
fill() { cp -r /p/. /m/; dd if=/dev/zero of=/m/jarang.bin bs=1 count=0 seek=1048576 2>/dev/null; printf AKHIR >> /m/jarang.bin; sync; }
truncate -s 2M ext2.img && mkfs.ext2 -q -b 1024 -N 512 -L BZEXT2 ext2.img && mount -o loop ext2.img /m && fill && umount /m
truncate -s 8M ext4.img && mkfs.ext4 -q -b 4096 -L BZEXT4 ext4.img && mount -o loop ext4.img /m && fill && umount /m
truncate -s 8M exfat.img && mkfs.exfat -L BZEXFAT exfat.img >/dev/null && mount -o loop exfat.img /m && fill && umount /m
truncate -s 8M ntfs.img && mkntfs -q -F -f -L BZNTFS ntfs.img && ntfs-3g ntfs.img /m && fill && umount /m
xorriso -as mkisofs -quiet -J -R -V BZISO -o iso.img /p
xorriso -as mkisofs -quiet -R -V BZRR -o rr.img /p
fsck.exfat -n exfat.img; e2fsck -fn ext4.img; e2fsck -fn ext2.img
ls -la /w
tar cf /dev/vdb ext2.img ext4.img exfat.img ntfs.img iso.img rr.img && sync && echo ALL-IMAGES-DONE
poweroff
"""

port = 4497
q = subprocess.Popen([
    qemu, "-m", "512", "-nographic", "-monitor", "none",
    "-serial", "tcp:127.0.0.1:%d,server=on,wait=on" % port,
    "-cdrom", iso, "-boot", "d",
    "-drive", "file=%s,format=raw,if=virtio" % os.path.join(d, "payload.img"),
    "-drive", "file=%s,format=raw,if=virtio" % os.path.join(d, "out.img"),
    "-netdev", "user,id=n0", "-device", "virtio-net-pci,netdev=n0",
], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
time.sleep(1.5)
s = socket.create_connection(("127.0.0.1", port))
s.settimeout(1)
log = open(os.path.join(d, "alpine.log"), "wb")
buf = b""


def wait(pat, secs):
    global buf
    end = time.time() + secs
    while time.time() < end:
        try:
            c = s.recv(65536)
            if not c:
                break
            buf += c
            log.write(c); log.flush()
        except socket.timeout:
            pass
        if pat in buf:
            buf = buf[buf.index(pat) + len(pat):]
            return True
    return False


if not wait(b"login:", 240):
    print("no login prompt"); q.kill(); sys.exit(1)
s.sendall(b"root\n")
wait(b"#", 30)
s.sendall(b"export PS1='BZP''> '\n")
wait(b"BZP> ", 30)
ok = False
for line in script.strip().splitlines():
    if line.startswith("poweroff"):
        break
    s.sendall(line.encode() + b"\n")
    if not wait(b"BZP> ", 900):
        print("timeout at", line); break
ok = b"ALL-IMAGES-DONE" in open(os.path.join(d, "alpine.log"), "rb").read()
s.sendall(b"poweroff\n")
try:
    wait(b"reboot: Power down", 60)
except OSError:
    pass
q.wait(timeout=60) if q.poll() is None else None
if q.poll() is None:
    q.kill()
print("images:", ok)
if not ok:
    sys.exit("the VM did not finish; see " + os.path.join(d, "alpine.log"))
out = os.path.join(root, "kernel", "bzkernel", "testdata", "fs")
os.makedirs(out, exist_ok=True)
CHUNK = 4096
with tarfile.open(os.path.join(d, "out.img")) as t:
    for m in t.getmembers():
        img = t.extractfile(m).read()
        chunks = [(i, img[i * CHUNK:(i + 1) * CHUNK]) for i in range(len(img) // CHUNK)]
        chunks = [(i, c) for i, c in chunks if any(c)]
        blob = b"BZSPARSE" + struct.pack("<QII", len(img), CHUNK, len(chunks))
        blob += b"".join(struct.pack("<I", i) + c for i, c in chunks)
        # zlib in git (NTFS's $LogFile alone is 2 MiB of 0xFF); bzimage
        # inflates it to /disk/FSTEST/<NAME>.SPI
        name = m.name.split(".")[0].upper() + ".SPZ"
        packed = zlib.compress(blob, 9)
        open(os.path.join(out, name), "wb").write(packed)
        print(name, len(img), "->", len(packed), "bytes")
