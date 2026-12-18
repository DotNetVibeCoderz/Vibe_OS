"""UDF test images Linux cannot make, converted from ones it did make.

1. UDFMETA.SPZ -- turn the UDF 2.01 test image (UDF.SPZ, made and filled by Linux's mkudffs
and udf driver) into a UDF 2.50 image whose file entries live in a metadata
partition: kernel/bzkernel/testdata/fs/UDFMETA.SPZ.

Linux's mkudffs (udftools 2.3) writes no metadata partition for any media
type it can fill (2.50 is offered only for BD-R, and then only with a VAT),
and Linux mounts UDF > 2.01 read-only, so the image is converted here:

  * the Logical Volume Descriptor gains a second partition map, type 2
    "*UDF Metadata Partition" over partition 0, and says UDF 2.50;
  * a Metadata File (file entry, file type 250) and its Mirror (251) are
    written into two free blocks at the end of the partition; their
    allocation descriptors map metadata block m to physical block
    m - SHIFT, in two extents, so a reader that ignores the map reads
    the wrong blocks;
  * every reference to a file entry (the FSD in the LVD, the root in the
    FSD, every FID) becomes partition reference 1 with block + SHIFT;
  * the short allocation descriptors of those entries (a folder's FIDs, a
    file's data) refer to the partition of their entry -- now the metadata
    partition -- so their positions also get + SHIFT and resolve back to
    the same physical blocks through the metadata file. (UDF 2.50 wants
    file data in the physical partition through long_ads; resolving short_ads
    through the entry's own partition is what readers, Linux included, do.)

The result reads correctly only if the reader maps every ICB through the
metadata file, and file data through the partition of its file entry.

2. UDFSPR.SPZ -- the CD-RW image (UDFRW.SPZ: sparable partition, filled by
   Linux) with one packet "spared": the packet holding the start of
   besar.bin is copied to the first free spare packet, both sparing tables
   map it there, and the original place is zeroed. It reads right only if
   the reader applies the sparing table.

    python -I scripts/make-udf-test-images.py
"""
import os
import struct
import sys
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FS = os.path.join(ROOT, "kernel", "bzkernel", "testdata", "fs")
BS = 2048  # found from the anchor in main()
SHIFT = 7  # metadata block m = physical block m - SHIFT


def load(path):
    b = zlib.decompress(open(path, "rb").read())
    assert b[:8] == b"BZSPARSE"
    size, chunk, n = struct.unpack_from("<QII", b, 8)
    img = bytearray(size)
    at = 24
    for _ in range(n):
        (i,) = struct.unpack_from("<I", b, at)
        img[i * chunk:(i + 1) * chunk] = b[at + 4:at + 4 + chunk]
        at += 4 + chunk
    return img


def save(img, path, chunk=4096):
    chunks = [(i, bytes(img[i * chunk:(i + 1) * chunk])) for i in range(len(img) // chunk)]
    chunks = [(i, c) for i, c in chunks if any(c)]
    blob = b"BZSPARSE" + struct.pack("<QII", len(img), chunk, len(chunks))
    blob += b"".join(struct.pack("<I", i) + c for i, c in chunks)
    open(path, "wb").write(zlib.compress(blob, 9))


def crc16(data):
    crc = 0
    for byte in data:
        crc ^= byte << 8
        for _ in range(8):
            crc = ((crc << 1) ^ 0x1021) & 0xFFFF if crc & 0x8000 else (crc << 1) & 0xFFFF
    return crc


def seal(img, at, length):
    """Recompute a descriptor's CRC over `length` bytes after its tag, and the
    tag checksum."""
    struct.pack_into("<H", img, at + 10, length)
    struct.pack_into("<H", img, at + 8, crc16(img[at + 16:at + 16 + length]))
    img[at + 4] = 0
    img[at + 4] = sum(img[at + i] for i in range(16) if i != 4) & 0xFF


def spare():
    img = load(os.path.join(FS, "UDFRW.SPZ"))
    bs = 2048
    vds_len, vds_loc = struct.unpack_from("<II", img, 256 * bs + 16)
    lvd = pd = None
    for i in range(vds_len // bs):
        at = (vds_loc + i) * bs
        t = struct.unpack_from("<H", img, at)[0]
        pd = at if t == 5 and pd is None else pd
        lvd = at if t == 6 and lvd is None else lvd
        if t == 8:
            break
    pstart = struct.unpack_from("<I", img, pd + 188)[0]
    m = img[lvd + 440:lvd + 440 + 64]
    assert m[0] == 2 and m[5:28].startswith(b"*UDF Sparable Partition"), m[:30]
    packet, ntables, tsize = struct.unpack_from("<HBxI", m, 40)
    locs = struct.unpack_from("<%dI" % ntables, m, 48)
    # the packet with besar.bin's first bytes (0, 7, 14, ... see fs.rs big_pattern)
    pattern = bytes((i * 7) & 0xFF for i in range(64))
    at = img.find(pattern, pstart * bs)
    assert at > 0, "besar.bin's data not found"
    orig = ((at // bs) - pstart) // packet * packet
    src = (pstart + orig) * bs
    mapped = None
    for loc in locs:
        t = loc * bs
        n = struct.unpack_from("<H", img, t + 48)[0]
        for e in range(n):
            o, mp = struct.unpack_from("<II", img, t + 56 + 8 * e)
            if o >= 0xFFFFFFF0:
                mapped = mp if mapped is None else mapped
                if mp == mapped:
                    struct.pack_into("<I", img, t + 56 + 8 * e, orig)
                    break
        seal(img, t, 56 + 8 * n - 16)
    assert mapped is not None, "no free spare packet"
    img[mapped * bs:(mapped + packet) * bs] = img[src:src + packet * bs]
    img[src:src + packet * bs] = bytes(packet * bs)
    save(img, os.path.join(FS, "UDFSPR.SPZ"))
    print("UDFSPR.SPZ: packet at partition block %d (%d blocks) spared to device block %d" % (orig, packet, mapped))


def main():
    spare()
    global BS
    img = load(os.path.join(FS, "UDF.SPZ"))
    BS = next(bs for bs in (512, 1024, 2048, 4096)
              if struct.unpack_from("<H", img, 256 * bs)[0] == 2 and struct.unpack_from("<I", img, 256 * bs + 12)[0] == 256)
    anchor = 256 * BS
    vds_len, vds_loc = struct.unpack_from("<II", img, anchor + 16)
    lvd = pd = None
    for i in range(vds_len // BS):
        at = (vds_loc + i) * BS
        tag = struct.unpack_from("<H", img, at)[0]
        if tag == 5 and pd is None:
            pd = at
        if tag == 6 and lvd is None:
            lvd = at
        if tag == 8:
            break
    pstart, plen = struct.unpack_from("<II", img, pd + 188)
    part = lambda b: (pstart + b) * BS  # noqa: E731

    # two free blocks at the end of the partition for the metadata file + mirror
    free = [b for b in range(plen - 1, plen - 200, -1) if not any(img[part(b):part(b) + BS])][:2]
    assert len(free) == 2, "no free blocks at the end of the partition"
    meta_fe, mirror_fe = free[1], free[0]

    # ---- every file entry reachable from the root ----
    fsd_block = struct.unpack_from("<I", img, lvd + 252)[0]
    fsd = part(fsd_block)
    root = struct.unpack_from("<I", img, fsd + 404)[0]
    entries, folders, continued = [], [], []

    def visit(block):
        e = part(block)
        tag = struct.unpack_from("<H", img, e)[0]
        assert tag in (261, 266), tag
        ea_at = 168 if tag == 261 else 208
        l_ea, l_ad = struct.unpack_from("<II", img, e + ea_at)
        ad_type = struct.unpack_from("<H", img, e + 16 + 18)[0] & 7
        entries.append((block, tag, ea_at, l_ea, l_ad, ad_type))
        if img[e + 16 + 11] != 4:
            return
        # folder: its FIDs, in the folder's extents (short_ad) or embedded
        ads = e + ea_at + 8 + l_ea
        size = struct.unpack_from("<Q", img, e + 56)[0]
        spans = []
        if ad_type == 3:
            spans.append((ads, size))
        else:
            width = 8 if ad_type == 0 else 16
            at, count = ads, l_ad // width
            while count:
                ln, pos = struct.unpack_from("<II", img, at)
                count -= 1
                at += width
                if ln >> 30 == 3:
                    # the list goes on in an Allocation Extent Descriptor
                    aed = part(pos)
                    continued.append(aed)
                    at, count = aed + 24, struct.unpack_from("<I", img, aed + 20)[0] // width
                elif ln & 0x3FFFFFFF:
                    spans.append((part(pos), ln & 0x3FFFFFFF))
        folders.append(spans)
        # the folder's bytes as one buffer: a FID may straddle two extents
        where = [p for at0, ln in spans for p in range(at0, at0 + ln)][:size]
        buf = bytearray(img[p] for p in where)
        at, kids = 0, []
        while at + 38 <= len(buf) and struct.unpack_from("<H", buf, at)[0] == 257:
            ch, l_fi = buf[at + 18], buf[at + 19]
            icb = struct.unpack_from("<I", buf, at + 24)[0]
            l_iu = struct.unpack_from("<H", buf, at + 36)[0]
            # point the FID at the entry through the metadata partition
            struct.pack_into("<IH", buf, at + 24, icb + SHIFT, 1)
            seal(buf, at, 38 + l_iu + l_fi - 16)
            if not ch & 0x08 and l_fi:
                kids.append(icb)
            at += (38 + l_iu + l_fi + 3) & ~3
        for p, v in zip(where, buf):
            img[p] = v
        for icb in kids:
            visit(icb)

    visit(root)
    from collections import Counter
    print("allocation descriptor types:", dict(Counter(e[5] for e in entries)), "AED blocks:", len(continued))

    # file entries: short_ad positions now resolve through the metadata
    # partition, so add SHIFT; the tag location is metadata-relative
    for block, tag, ea_at, l_ea, l_ad, ad_type in entries:
        e = part(block)
        if ad_type == 0:
            ads = e + ea_at + 8 + l_ea
            for k in range(l_ad // 8):
                ln, pos = struct.unpack_from("<II", img, ads + 8 * k)
                if ln & 0x3FFFFFFF and ln >> 30 == 0:
                    struct.pack_into("<I", img, ads + 8 * k + 4, pos + SHIFT)
        elif ad_type == 1:
            pass  # long_ads name their partition (0): data stays physical
        struct.pack_into("<I", img, e + 12, block + SHIFT)
        seal(img, e, ea_at + 8 + l_ea + l_ad - 16)

    # the FSD lives in the metadata partition too; its root ICB as well
    struct.pack_into("<IH", img, fsd + 404, root + SHIFT, 1)
    struct.pack_into("<I", img, fsd + 12, fsd_block + SHIFT)
    seal(img, fsd, 512 - 16)

    # the metadata file and its mirror: metadata blocks [SHIFT, SHIFT+plen)
    # -> physical [0, plen), as two extents; blocks 0..SHIFT not recorded
    half = plen // 2
    for fe_block, ftype in ((meta_fe, 250), (mirror_fe, 251)):
        e = part(fe_block)
        fe = bytearray(BS)
        ads = struct.pack("<II", (2 << 30) | SHIFT * BS, 0)            # not recorded
        ads += struct.pack("<II", half * BS, 0)                         # m SHIFT.. -> p 0..
        ads += struct.pack("<II", (plen - half) * BS, half)              # -> p half..
        struct.pack_into("<HHBxHI", fe, 0, 261, 3, 0, 0, fe_block)
        struct.pack_into("<IHHHBBHB", fe, 16, 0, 4, 0, 1, 0, ftype, 0, 0)  # ICB tag: strategy 4, file type
        struct.pack_into("<H", fe, 16 + 18, 0)                           # short_ad
        struct.pack_into("<IIIHBB", fe, 36, 0xFFFFFFFF, 0xFFFFFFFF, 0, 0, 0, 0)
        struct.pack_into("<Q", fe, 56, (SHIFT + plen) * BS)
        struct.pack_into("<Q", fe, 64, plen)
        struct.pack_into("<II", fe, 168, 0, len(ads))
        fe[176:176 + len(ads)] = ads
        img[e:e + BS] = fe
        seal(img, e, 176 + len(ads) - 16)

    # the LVD: UDF 2.50, a second map
    mtl, nmaps = struct.unpack_from("<II", img, lvd + 264)
    assert nmaps == 1
    m = bytearray(64)
    m[0], m[1] = 2, 64
    m[5:5 + 23] = b"*UDF Metadata Partition"
    struct.pack_into("<H", m, 28, 0x0250)
    struct.pack_into("<HHIIIIHB", m, 36, 1, 0, meta_fe, mirror_fe, 0xFFFFFFFF, 32, 1, 0)
    img[lvd + 440 + mtl:lvd + 440 + mtl + 64] = m
    struct.pack_into("<II", img, lvd + 264, mtl + 64, 2)
    struct.pack_into("<H", img, lvd + 216 + 24, 0x0250)  # domain: UDF revision
    struct.pack_into("<IIH", img, lvd + 248, BS, fsd_block + SHIFT, 1)
    seal(img, lvd, 440 + mtl + 64 - 16)

    out = os.path.join(FS, "UDFMETA.SPZ")
    save(img, out)
    print("UDFMETA.SPZ: %d file entries, %d folders, metadata file at %d, mirror at %d"
          % (len(entries), len(folders), meta_fe, mirror_fe))


if __name__ == "__main__":
    sys.exit(main())
