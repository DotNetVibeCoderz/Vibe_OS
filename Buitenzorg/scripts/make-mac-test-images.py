"""APFS and HFS+ test images for the kernel's fs.rs self-test, made by macOS
itself. Runs on a Mac (hdiutil, diskutil, ditto; `brew install afsctool` for
LZVN and LZFSE); without one, the workflow .github/workflows/mac-images.yml
runs it on GitHub's and keeps the images as an artifact:

    gh workflow run mac-images.yml        # then: gh run download <id> -n mac-images
    copy *.SPZ to kernel/bzkernel/testdata/fs

    python3 scripts/make-mac-test-images.py OUTDIR

Images (BZSPARSE + zlib, as make-fs-test-images.py writes them):

    APFS     one volume: the usual files, compressed ones, a clone that was
             partly rewritten, links, a snapshot older than the last changes
    APFSCS   case-sensitive APFS
    APFS2    a container with two volumes and an encrypted third
    MACHFS   journaled HFS+ with compressed files
    MACHFSX  the same, case-sensitive (HFSX)
    HFSJ     MACHFS as a crash would leave it: the last changes are in the
             journal and not yet where they belong
"""
import fcntl, os, plistlib, shutil, struct, subprocess, sys, time, zlib

out = os.path.abspath(sys.argv[1])
os.makedirs(out, exist_ok=True)
work = os.path.join(out, "work")
os.makedirs(work, exist_ok=True)
os.chdir(work)


def sh(*cmd, check=True, **kw):
    r = subprocess.run(cmd, capture_output=True, **kw)
    text = (r.stdout + r.stderr).decode(errors="replace").strip()
    print("$", " ".join(cmd), "->", r.returncode, "\n" + text if text and len(text) < 3000 else "", flush=True)
    if check and r.returncode:
        sys.exit("failed")
    return r.stdout


def big(n):
    return bytes(((i * 7) + (i // 4096)) & 0xFF for i in range(n))


def prose(n):
    # compresses, but not to nothing: every line differs
    lines, size, i = [], 0, 0
    while size < n:
        line = b"baris %d: kebun raya Buitenzorg menanam pohon nomor %d di petak %d.\n" % (i, i * 7919 % 10007, i * i % 911)
        lines.append(line)
        size += len(line)
        i += 1
    return b"".join(lines)[:n]


FILES = {
    "Dokumen/Catatan Harian.txt": b"Catatan dari Linux untuk Buitenzorg.\n",
    "Dokumen/Sub Folder/dalam.txt": b"berkas di dalam folder bersarang\n",
    "R\u00e9sum\u00e9 \u2013 Kang.md": b"nama Unicode\n",
    "kosong.txt": b"",
    "besar.bin": big(200000),
}
for i in range(150):
    FILES["Banyak/berkas nomor %03d dengan nama panjang.txt" % i] = b"%d\n" % i


def put(root, name, data):
    p = os.path.join(root, name)
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(data)
    return p


def fill(m, links=True):
    for name, data in FILES.items():
        put(m, name, data)
    with open(os.path.join(m, "jarang.bin"), "wb") as f:
        f.truncate(1048576)
        f.seek(1048576)
        f.write(b"AKHIR")
    # compressed files: 150,000 bytes are three 64 KiB blocks in the resource
    # fork, 3,000 fit the attribute
    src = os.path.join(work, "src")
    shutil.rmtree(src, ignore_errors=True)
    large, small = prose(150000), prose(3000)
    put(src, "ditto besar.txt", large)
    put(src, "ditto kecil.txt", small)
    os.makedirs(os.path.join(m, "Mampat"), exist_ok=True)
    sh("ditto", "--hfsCompression", src, os.path.join(m, "Mampat"))
    for kind in ("ZLIB", "LZVN", "LZFSE"):
        for size, data in (("besar", large), ("kecil", small)):
            p = put(m, "Mampat/%s %s.txt" % (kind.lower(), size), data)
            sh("afsctool", "-c", "-T", kind, p, check=False)
    # bytes that do not compress, in a compressed file: blocks kept as they are
    noise = b"".join(zlib.crc32(struct.pack("<I", i)).to_bytes(4, "little") for i in range(20000))
    p = put(m, "Mampat/acak.bin", noise + large)
    sh("afsctool", "-c", "-T", "LZFSE", p, check=False)
    for n in sorted(os.listdir(os.path.join(m, "Mampat"))):
        p = os.path.join(m, "Mampat", n)
        # what the attribute says, which xattr hides
        libc_read(p)
    if links:
        os.link(os.path.join(m, "Dokumen/Catatan Harian.txt"), os.path.join(m, "Dokumen/tautan keras.txt"))
        os.symlink("Catatan Harian.txt", os.path.join(m, "Dokumen/tautan lunak.txt"))


def libc_read(path):
    import ctypes
    libc = ctypes.CDLL(None, use_errno=True)
    buf = ctypes.create_string_buffer(65536)
    # XATTR_SHOWCOMPRESSION = 0x20
    libc.getxattr.restype = ctypes.c_ssize_t
    n = libc.getxattr(path.encode(), b"com.apple.decmpfs", buf, ctypes.c_size_t(65536), ctypes.c_uint32(0), ctypes.c_int(0x20))
    if n < 16:
        print("  not compressed:", os.path.basename(path))
        return
    magic, kind, size = struct.unpack("<4sIQ", buf.raw[:16])
    r = libc.getxattr(path.encode(), b"com.apple.ResourceFork", None, ctypes.c_size_t(0), ctypes.c_uint32(0), ctypes.c_int(0x20))
    print("  %-20s type %2d size %6d attribute %5d resource fork %6d first byte %s" % (os.path.basename(path), kind, size, n, r, buf.raw[16:17].hex()))


def attach(img, *more):
    p = plistlib.loads(sh("hdiutil", "attach", "-nobrowse", "-owners", "off", "-plist", *more, img))
    return p["system-entities"]


def mounts(ents):
    return [e["mount-point"] for e in ents if e.get("mount-point")]


def detach(ents):
    whole = min((e["dev-entry"] for e in ents), key=len)
    for i in range(10):
        r = subprocess.run(["hdiutil", "detach", whole], capture_output=True)
        if r.returncode == 0:
            return
        time.sleep(2)
    sh("hdiutil", "detach", "-force", whole)


def partition(raw, want):
    # the GPT partition with this type: (first byte, length)
    sector = 512
    table, count, size = struct.unpack_from("<QII", raw, sector + 72)
    for i in range(count):
        e = raw[table * sector + i * size:][:size]
        if e[:16] == want:
            a, b = struct.unpack_from("<QQ", e, 32)
            return a * sector, (b - a + 1) * sector
    sys.exit("no such partition")


APFS_GUID = bytes.fromhex("EF57347C0000AA11AA1100306543ECAC")
HFS_GUID = bytes.fromhex("005346480000AA11AA1100306543ECAC")


def pack(name, img):
    CHUNK = 4096
    img = img + b"\0" * (-len(img) % CHUNK)
    chunks = [(i, img[i * CHUNK:(i + 1) * CHUNK]) for i in range(len(img) // CHUNK)]
    chunks = [(i, c) for i, c in chunks if any(c)]
    blob = b"BZSPARSE" + struct.pack("<QII", len(img), CHUNK, len(chunks))
    blob += b"".join(struct.pack("<I", i) + c for i, c in chunks)
    packed = zlib.compress(blob, 9)
    with open(os.path.join(out, name + ".SPZ"), "wb") as f:
        f.write(packed)
    print(name, len(img), "->", len(packed), "bytes", flush=True)


def fresh(name, fs, size="24m"):
    for ext in (".dmg",):
        if os.path.exists(name + ext):
            os.remove(name + ext)
    sh("hdiutil", "create", "-size", size, "-fs", fs, "-volname", name, "-type", "UDIF", "-layout", "GPTSPUD", name + ".dmg")
    return name + ".dmg"


def flush(path):
    fd = os.open(path, os.O_RDONLY)
    fcntl.fcntl(fd, 51)  # F_FULLFSYNC
    os.close(fd)


sh("sw_vers")

# --- APFS -------------------------------------------------------------------
for name, fs in (("BZAPFS", "APFS"), ("BZAPFSCS", "Case-sensitive APFS")):
    img = fresh(name, fs)
    ents = attach(img)
    m = mounts(ents)[0]
    fill(m)
    if name == "BZAPFS":
        # a clone shares its extents until one of the two is written
        sh("cp", "-c", os.path.join(m, "besar.bin"), os.path.join(m, "klona.bin"))
        with open(os.path.join(m, "klona.bin"), "r+b") as f:
            f.seek(100000)
            f.write(b"DIUBAH SETELAH DIKLONA")
        # names a case-insensitive volume hashes
        for i in range(400):
            put(m, "Ratusan/Berkas \u00c5\u00e9 %04d.dat" % i, b"%d" % (i * i))
        os.makedirs(os.path.join(m, "Terhapus"))
        for i in range(60):
            put(m, "Terhapus/%d.tmp" % i, b"x" * 5000)
        shutil.rmtree(os.path.join(m, "Terhapus"))
    else:
        put(m, "Beda.txt", b"huruf besar\n")
        put(m, "beda.txt", b"huruf kecil\n")
    flush(m)
    detach(ents)
    raw = open(img, "rb").read()
    a, n = partition(raw, APFS_GUID)
    sh("hdiutil", "attach", "-nomount", img)
    sh("hdiutil", "detach", min((l.split()[0] for l in sh("hdiutil", "info").decode().splitlines() if l.startswith("/dev/disk")), key=len, default="/dev/none"), check=False)
    pack({"BZAPFS": "APFS", "BZAPFSCS": "APFSCS"}[name], raw[a:a + n])

# a container may hold one volume for every 512 MB
img = fresh("BZDUA", "APFS", "1100m")
ents = attach(img)
m = mounts(ents)[0]
fill(m)
container = [e["dev-entry"] for e in ents if e.get("content-hint", "").startswith("EF57347C")]
container = container[0] if container else sorted((e["dev-entry"] for e in ents), key=len)[0]
sh("diskutil", "apfs", "addVolume", container, "APFS", "BZKEDUA")
put("/Volumes/BZKEDUA", "di volume kedua.txt", b"isi volume kedua\n")
flush("/Volumes/BZKEDUA")
sh("diskutil", "apfs", "addVolume", container, "APFS", "BZRAHASIA", "-passphrase", "bukan-rahasia")
put("/Volumes/BZRAHASIA", "rahasia.txt", b"tidak terbaca tanpa sandi\n")
flush("/Volumes/BZRAHASIA")
sh("diskutil", "apfs", "list")
detach(ents)
raw = open(img, "rb").read()
a, n = partition(raw, APFS_GUID)
pack("APFS2", raw[a:a + n])


# --- HFS+ -------------------------------------------------------------------
def journal(vol):
    """The transactions a crash would leave to replay: (where, bytes) in order."""
    block, = struct.unpack_from(">I", vol, 1024 + 0x28)
    info, = struct.unpack_from(">I", vol, 1024 + 0x0C)
    flags, = struct.unpack_from(">I", vol, info * block)
    at, size = struct.unpack_from(">QQ", vol, info * block + 36)
    e = "<" if vol[at:at + 4] == b"xLNJ" else ">"
    magic, endian, start, end, jsize, blhdr, ck, hdr = struct.unpack_from(e + "IIQQQIII", vol, at)
    seq, = struct.unpack_from(e + "I", vol, at + 44)
    print("journal: flags %#x at %d size %d start %d end %d list header %d header %d sequence %d" % (flags, at, jsize, start, end, blhdr, hdr, seq))

    def take(pos, n):
        got = b""
        while n:
            if pos >= jsize:
                pos = hdr + pos - jsize
            k = min(n, jsize - pos)
            got += vol[at + pos:at + pos + k]
            pos, n = pos + k, n - k
        return got, pos

    found = []
    pos = start
    while pos != end:
        head, data = take(pos, blhdr)
        most, count, used, ck, more = struct.unpack_from(e + "HHIII", head)
        print("  list at %d: %d of %d blocks, %d bytes, flags %#x, sequence %d" % (pos, count, most, used, more, struct.unpack_from(e + "I", head, 28)[0]))
        for i in range(1, count):
            where, n, _ = struct.unpack_from(e + "QII", head, 16 + 16 * i)
            piece, data = take(data, n)
            if where != 0xFFFFFFFFFFFFFFFF:
                found.append((where * hdr, piece))
        _, pos = take(pos, used)
    head, _ = take(pos, 32)
    print("  after the end:", struct.unpack(e + "HHIII", head[:16]), struct.unpack(e + "QII", head[16:]))
    return found


for name, fs, target in (("BZMACHFS", "Journaled HFS+", "MACHFS"), ("BZMACHFSX", "Case-sensitive Journaled HFS+", "MACHFSX")):
    img = fresh(name, fs)
    ents = attach(img)
    m = mounts(ents)[0]
    fill(m)
    if target == "MACHFSX":
        put(m, "Beda.txt", b"huruf besar\n")
        put(m, "beda.txt", b"huruf kecil\n")
    flush(m)
    detach(ents)
    raw = open(img, "rb").read()
    a, n = partition(raw, HFS_GUID)
    pack(target, raw[a:a + n])
    if target != "MACHFS":
        continue
    # Now a crash. The changes below are flushed, so the journal has them,
    # and the image is copied while it is mounted.
    ents = attach(img)
    m = mounts(ents)[0]
    time.sleep(3)
    flush(m)
    before = open(img, "rb").read()[a:a + n]
    for i in range(30):
        put(m, "Jurnal/hanya di jurnal %02d.txt" % i, b"transaksi %d\n" % i)
    os.rename(os.path.join(m, "kosong.txt"), os.path.join(m, "Jurnal/kosong pindah.txt"))
    os.remove(os.path.join(m, "Mampat/acak.bin"))
    flush(os.path.join(m, "Jurnal/hanya di jurnal 29.txt"))
    after = bytearray(open(img, "rb").read()[a:a + n])
    detach(ents)
    steps = journal(bytes(after))
    print("journal:", len(steps), "blocks to replay")
    # Where they belong may already have been written; a crash a moment
    # earlier would have left it as it was.
    changed = 0
    for where, piece in steps:
        old = before[where:where + len(piece)]
        changed += bytes(after[where:where + len(piece)]) != old
        after[where:where + len(piece)] = old
    print("put back:", changed)
    pack("HFSJ", bytes(after))
    # macOS has to agree that this is a disk that needs its journal, and has
    # the files once it has been replayed
    whole = open(img, "rb").read()
    with open("crash.dmg", "wb") as f:
        f.write(whole[:a] + bytes(after) + whole[a + n:])
    ents = attach("crash.dmg")
    j = os.path.join(mounts(ents)[0], "Jurnal")
    print("macOS finds", len(os.listdir(j)), "files in Jurnal after its replay")
    detach(ents)
    sh("hdiutil", "attach", "-nomount", "-plist", "crash.dmg")
shutil.rmtree(work, ignore_errors=True)
