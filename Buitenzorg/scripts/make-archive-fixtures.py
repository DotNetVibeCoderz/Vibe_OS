"""Reference archives for clrhost's archive self-test (archcmd.rs).

Each one is made by another program, so the device checks that it reads
real-world archives and not only its own:

  REF7Z.7Z    7-Zip            7z, LZMA2, solid, a folder
  REFZIP.ZIP  7-Zip            zip, deflate
  REFBZ2.TBZ  bsdtar (Windows) tar.bz2
  REFLZX.CAB  makecab          cab, LZX (window 2^16)
  REFXZ.XZ    Python lzma      xz, CRC32 check
  REFRAR.RAR  this script      RAR 5, members stored (no tool here writes RAR;
                               bsdtar and 7-Zip read it back identically)

Contents: kebun.txt (CRC-32 6fb19004) and sub/angka.bin (8c4d4cc5).
Needs Windows (makecab, tar.exe) and 7-Zip in "C:/Program Files/7-Zip".

    python -I scripts/make-archive-fixtures.py
"""
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import zlib
import lzma

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'userland', 'clrhost', 'testdata', 'archive')
SEVEN = r'C:\Program Files\7-Zip\7z.exe'


def vint(v):
    out = b''
    while True:
        b = v & 0x7F
        v >>= 7
        out += bytes([b | (0x80 if v else 0)])
        if not v:
            return out


def blk5(body):
    hs = vint(len(body))
    return struct.pack('<I', zlib.crc32(hs + body)) + hs + body


def main():
    work = tempfile.mkdtemp()
    src = os.path.join(work, 'in')
    os.makedirs(os.path.join(src, 'sub'))
    text = ''.join('Baris %d: bibit, tunas, dahan, daun, bunga, buah di Kebun Raya.\n' % i for i in range(120))
    with open(os.path.join(src, 'kebun.txt'), 'w', newline='\n') as f:
        f.write(text)
    with open(os.path.join(src, 'sub', 'angka.bin'), 'wb') as f:
        f.write(bytes((i * 7 + i // 13) % 256 for i in range(3000)))
    run = lambda *a: subprocess.run(a, cwd=src, check=True, stdout=subprocess.DEVNULL)
    run(SEVEN, 'a', '-t7z', '-mx=9', os.path.join(work, 'REF7Z.7Z'), 'kebun.txt', 'sub')
    run(SEVEN, 'a', '-tzip', os.path.join(work, 'REFZIP.ZIP'), 'kebun.txt', 'sub')
    run(r'C:\Windows\System32\tar.exe', '-cjf', os.path.join(work, 'REFBZ2.TBZ'), 'kebun.txt', 'sub')
    with open(os.path.join(work, 'd.ddf'), 'w') as f:
        f.write('.Set CabinetNameTemplate=REFLZX.CAB\n.Set DiskDirectoryTemplate=..\n'
                '.Set CompressionType=LZX\n.Set CompressionMemory=16\nkebun.txt\nsub\\angka.bin\n')
    run(r'C:\Windows\System32\makecab.exe', '/F', os.path.join(work, 'd.ddf'))
    with open(os.path.join(work, 'REFXZ.XZ'), 'wb') as f:
        f.write(lzma.compress(text.encode(), check=lzma.CHECK_CRC32))
    r = b'Rar!\x1a\x07\x01\x00' + blk5(vint(1) + vint(0) + vint(0))
    for name in ['kebun.txt', 'sub/angka.bin']:
        data = open(os.path.join(src, name), 'rb').read()
        nb = name.encode()
        r += blk5(vint(2) + vint(2) + vint(len(data)) + vint(6) + vint(len(data)) + vint(0x1A4)
                  + struct.pack('<I', 1700000000) + struct.pack('<I', zlib.crc32(data))
                  + vint(0) + vint(1) + vint(len(nb)) + nb) + data
    r += blk5(vint(5) + vint(0) + vint(0))
    with open(os.path.join(work, 'REFRAR.RAR'), 'wb') as f:
        f.write(r)
    os.makedirs(OUT, exist_ok=True)
    for n in ['REF7Z.7Z', 'REFZIP.ZIP', 'REFBZ2.TBZ', 'REFLZX.CAB', 'REFXZ.XZ', 'REFRAR.RAR']:
        shutil.copy(os.path.join(work, n), os.path.join(OUT, n))
        print(n, os.path.getsize(os.path.join(OUT, n)))
    shutil.rmtree(work)


if __name__ == '__main__':
    sys.exit(main())
