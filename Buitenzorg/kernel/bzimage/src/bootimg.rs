//! Android boot images for phones (`bzimage bootimg`), and the Device Tree
//! edit that lets QEMU stand in for a phone's bootloader (`bzimage phone-dtb`).
//!
//! A phone's bootloader (Qualcomm LK / lk2nd, ABL) takes one `boot.img`
//! through `fastboot boot` and runs it from RAM: a header page, then the
//! kernel (`kernel8.img` is a Linux arm64 Image, optionally gzip'd with the
//! board's Device Tree appended), the ramdisk (Buitenzorg's /disk as a FAT
//! image) and, from header version 2, the Device Tree as its own section.
//! Layout after AOSP `mkbootimg` (header versions 0 and 2).
//!
//! `bootimg --unpack` reverses it, which is how the smoke test boots the same
//! image's parts under QEMU `virt` (`-kernel` / `-initrd` / `-dtb` / `-append`).

use std::path::Path;

/// Load addresses (physical; base + offsets, as in pmOS `deviceinfo`).
#[derive(Clone, Copy)]
pub struct Layout {
    pub header: u32,
    pub page: u32,
    pub base: u64,
    pub kernel: u64,
    pub ramdisk: u64,
    pub second: u64,
    pub tags: u64,
    pub dtb: u64,
    pub gzip: bool,
}

/// Starting points per SoC family. MSM8916 (lk2nd): Image.gz with the tree
/// appended, header 0. The ramdisk goes 256 MiB above the base, past the
/// modem / TrustZone regions MSM8916 reserves at +96..+200 MiB (a /disk image
/// is ~70 MB; the usual +16 MiB would overlap them). SDM845 (ABL): header 2
/// with the tree in its own section; ABL places the parts itself.
pub fn preset(name: &str) -> Option<Layout> {
    Some(match name {
        "msm8916" => Layout { header: 0, page: 2048, base: 0x8000_0000, kernel: 0x0008_0000, ramdisk: 0x1000_0000, second: 0x00f0_0000, tags: 0x01e0_0000, dtb: 0, gzip: true },
        "sdm845" => Layout { header: 2, page: 4096, base: 0, kernel: 0x0000_8000, ramdisk: 0x0100_0000, second: 0x00f0_0000, tags: 0x0000_0100, dtb: 0x01f0_0000, gzip: true },
        // what QEMU virt would use (RAM at 1 GiB); the smoke test unpacks it anyway
        "qemu" => Layout { header: 2, page: 4096, base: 0x4000_0000, kernel: 0x0008_0000, ramdisk: 0x0800_0000, second: 0, tags: 0x0010_0000, dtb: 0x0010_0000, gzip: true },
        _ => return None,
    })
}

fn pad(out: &mut Vec<u8>, page: usize) {
    let n = out.len().div_ceil(page) * page;
    out.resize(n, 0);
}

/// Build a boot image. `dtb` is appended to the kernel (header 0) or put in
/// its own section (header 2).
pub fn pack(l: &Layout, kernel: &[u8], ramdisk: &[u8], dtb: Option<&[u8]>, cmdline: &str, name: &str) -> Result<Vec<u8>, String> {
    if &kernel.get(56..60).unwrap_or(&[]) != b"ARMd" {
        return Err("the kernel is not a Linux arm64 Image (no ARMd magic at 56)".into());
    }
    if l.header != 0 && l.header != 2 {
        return Err("header version must be 0 or 2".into());
    }
    if cmdline.len() > 512 + 1024 - 2 {
        return Err("command line longer than 1534 bytes".into());
    }
    let mut k = if l.gzip { gzip(kernel) } else { kernel.to_vec() };
    let mut dtb_section: &[u8] = &[];
    if let Some(d) = dtb {
        if d.get(0..4) != Some(&[0xd0, 0x0d, 0xfe, 0xed]) {
            return Err("the Device Tree has no FDT magic".into());
        }
        if l.header == 0 {
            k.extend_from_slice(d);
        } else {
            dtb_section = d;
        }
    }
    let page = l.page as usize;
    let mut h = vec![0u8; if l.header == 2 { 1660 } else { 1632 }];
    let put32 = |h: &mut Vec<u8>, at: usize, v: u32| h[at..at + 4].copy_from_slice(&v.to_le_bytes());
    h[0..8].copy_from_slice(b"ANDROID!");
    put32(&mut h, 8, k.len() as u32);
    put32(&mut h, 12, (l.base + l.kernel) as u32);
    put32(&mut h, 16, ramdisk.len() as u32);
    put32(&mut h, 20, (l.base + l.ramdisk) as u32);
    put32(&mut h, 24, 0);
    put32(&mut h, 28, (l.base + l.second) as u32);
    put32(&mut h, 32, (l.base + l.tags) as u32);
    put32(&mut h, 36, l.page);
    put32(&mut h, 40, l.header);
    put32(&mut h, 44, 0);
    let n = name.as_bytes();
    h[48..48 + n.len().min(15)].copy_from_slice(&n[..n.len().min(15)]);
    let c = cmdline.as_bytes();
    let first = c.len().min(511);
    h[64..64 + first].copy_from_slice(&c[..first]);
    if c.len() > first {
        h[608..608 + c.len() - first].copy_from_slice(&c[first..]);
    }
    // id = SHA-1 over each section and its size (mkbootimg)
    let mut sha = Sha1::new();
    for bytes in [&k[..], ramdisk, &[][..]] {
        sha.update(bytes);
        sha.update(&(bytes.len() as u32).to_le_bytes());
    }
    if l.header == 2 {
        sha.update(&[]); // recovery dtbo (none)
        sha.update(&0u32.to_le_bytes());
        sha.update(dtb_section);
        sha.update(&(dtb_section.len() as u32).to_le_bytes());
    }
    h[576..596].copy_from_slice(&sha.finish());
    if l.header == 2 {
        put32(&mut h, 1632, 0); // recovery dtbo size
        h[1636..1644].copy_from_slice(&0u64.to_le_bytes()); // recovery dtbo offset
        put32(&mut h, 1644, 1660); // header size
        put32(&mut h, 1648, dtb_section.len() as u32);
        h[1652..1660].copy_from_slice(&(l.base + l.dtb).to_le_bytes());
    }
    let mut out = h;
    pad(&mut out, page);
    out.extend_from_slice(&k);
    pad(&mut out, page);
    out.extend_from_slice(ramdisk);
    pad(&mut out, page);
    if l.header == 2 && !dtb_section.is_empty() {
        out.extend_from_slice(dtb_section);
        pad(&mut out, page);
    }
    Ok(out)
}

/// The parts of a boot image (kernel un-gzip'd, appended tree split off).
pub struct Parts {
    pub kernel: Vec<u8>,
    pub ramdisk: Vec<u8>,
    pub dtb: Option<Vec<u8>>,
    pub cmdline: String,
    pub header: u32,
    pub page: u32,
    pub gzip: bool,
    pub id_ok: bool,
}

pub fn unpack(img: &[u8]) -> Result<Parts, String> {
    if img.get(0..8) != Some(b"ANDROID!") {
        return Err("not an Android boot image (no ANDROID! magic)".into());
    }
    let u32at = |at: usize| u32::from_le_bytes(img[at..at + 4].try_into().unwrap());
    let (ksize, rsize, ssize, page, header) = (u32at(8) as usize, u32at(16) as usize, u32at(24) as usize, u32at(36) as usize, u32at(40));
    if page == 0 || page % 512 != 0 {
        return Err(format!("bad page size {page}"));
    }
    let up = |n: usize| n.div_ceil(page) * page;
    let hsize = if header >= 2 { u32at(1644) as usize } else { 1632 };
    let mut at = up(hsize.max(1632));
    let slice = |at: usize, n: usize| img.get(at..at + n).ok_or_else(|| "boot image is truncated".to_string());
    let kpart = slice(at, ksize)?.to_vec();
    at += up(ksize);
    let ramdisk = slice(at, rsize)?.to_vec();
    at += up(rsize);
    let second = slice(at, ssize)?.to_vec();
    at += up(ssize);
    let mut dtb = None;
    let mut dtb_section = Vec::new();
    if header == 2 {
        let rec = u32at(1632) as usize;
        at += up(rec);
        let dsize = u32at(1648) as usize;
        dtb_section = slice(at, dsize)?.to_vec();
        if dsize > 0 {
            dtb = Some(dtb_section.clone());
        }
    }
    // an appended tree: the last FDT in the kernel part whose size reaches its end
    let mut kbytes = &kpart[..];
    if dtb.is_none() {
        let mut o = 0;
        while o + 8 <= kpart.len() {
            if kpart[o..o + 4] == [0xd0, 0x0d, 0xfe, 0xed] && u32::from_be_bytes(kpart[o + 4..o + 8].try_into().unwrap()) as usize == kpart.len() - o {
                dtb = Some(kpart[o..].to_vec());
                kbytes = &kpart[..o];
                break;
            }
            o += 1; // a gzip stream ends anywhere, not on a 4-byte boundary
        }
    }
    let gz = kbytes.starts_with(&[0x1f, 0x8b]);
    let kernel = if gz { gunzip(kbytes)? } else { kbytes.to_vec() };
    let mut c = img[64..64 + 512].to_vec();
    c.extend_from_slice(&img[608..608 + 1024]);
    let s = String::from_utf8_lossy(&c[..c.iter().position(|&b| b == 0).unwrap_or(c.len())]).to_string();
    let mut sha = Sha1::new();
    for bytes in [&kpart[..], &ramdisk[..], &second[..]] {
        sha.update(bytes);
        sha.update(&(bytes.len() as u32).to_le_bytes());
    }
    if header == 2 {
        sha.update(&0u32.to_le_bytes());
        sha.update(&dtb_section);
        sha.update(&(dtb_section.len() as u32).to_le_bytes());
    }
    let id_ok = sha.finish() == img[576..596];
    Ok(Parts { kernel, ramdisk, dtb, cmdline: s, header, page: page as u32, gzip: gz, id_ok })
}

// ---- gzip (RFC 1952) over miniz_oxide's raw deflate ------------------------

pub fn crc32(data: &[u8]) -> u32 {
    let mut table = [0u32; 256];
    for i in 0..256u32 {
        let mut c = i;
        for _ in 0..8 {
            c = if c & 1 != 0 { 0xEDB8_8320 ^ (c >> 1) } else { c >> 1 };
        }
        table[i as usize] = c;
    }
    !data.iter().fold(!0u32, |c, &b| table[((c ^ b as u32) & 0xFF) as usize] ^ (c >> 8))
}

pub fn gzip(data: &[u8]) -> Vec<u8> {
    let mut out = vec![0x1f, 0x8b, 8, 0, 0, 0, 0, 0, 0, 3];
    out.extend_from_slice(&miniz_oxide::deflate::compress_to_vec(data, 9));
    out.extend_from_slice(&crc32(data).to_le_bytes());
    out.extend_from_slice(&(data.len() as u32).to_le_bytes());
    out
}

pub fn gunzip(gz: &[u8]) -> Result<Vec<u8>, String> {
    if gz.len() < 18 || gz[0..3] != [0x1f, 0x8b, 8] {
        return Err("not a gzip stream".into());
    }
    let flags = gz[3];
    let mut p = 10;
    if flags & 4 != 0 {
        p += 2 + u16::from_le_bytes([gz[10], gz[11]]) as usize;
    }
    for bit in [8u8, 16] {
        if flags & bit != 0 {
            p += gz[p..].iter().position(|&b| b == 0).ok_or("bad gzip name")? + 1;
        }
    }
    if flags & 2 != 0 {
        p += 2;
    }
    let data = miniz_oxide::inflate::decompress_to_vec(&gz[p..gz.len() - 8]).map_err(|e| format!("inflate: {e:?}"))?;
    let want = u32::from_le_bytes(gz[gz.len() - 8..gz.len() - 4].try_into().unwrap());
    if crc32(&data) != want {
        return Err("gzip CRC mismatch".into());
    }
    Ok(data)
}

// ---- SHA-1 (FIPS 180-4), for the boot image id -----------------------------

struct Sha1 {
    h: [u32; 5],
    buf: Vec<u8>,
    len: u64,
}

impl Sha1 {
    fn new() -> Self {
        Self { h: [0x6745_2301, 0xEFCD_AB89, 0x98BA_DCFE, 0x1032_5476, 0xC3D2_E1F0], buf: Vec::new(), len: 0 }
    }
    fn update(&mut self, d: &[u8]) {
        self.len += d.len() as u64;
        self.buf.extend_from_slice(d);
        let whole = self.buf.len() / 64 * 64;
        let blocks: Vec<u8> = self.buf.drain(..whole).collect();
        for b in blocks.chunks_exact(64) {
            self.block(b);
        }
    }
    fn block(&mut self, b: &[u8]) {
        let mut w = [0u32; 80];
        for i in 0..16 {
            w[i] = u32::from_be_bytes(b[i * 4..i * 4 + 4].try_into().unwrap());
        }
        for i in 16..80 {
            w[i] = (w[i - 3] ^ w[i - 8] ^ w[i - 14] ^ w[i - 16]).rotate_left(1);
        }
        let [mut a, mut bb, mut c, mut d, mut e] = self.h;
        for (i, &wi) in w.iter().enumerate() {
            let (f, k) = match i {
                0..=19 => ((bb & c) | (!bb & d), 0x5A82_7999),
                20..=39 => (bb ^ c ^ d, 0x6ED9_EBA1),
                40..=59 => ((bb & c) | (bb & d) | (c & d), 0x8F1B_BCDC),
                _ => (bb ^ c ^ d, 0xCA62_C1D6),
            };
            let t = a.rotate_left(5).wrapping_add(f).wrapping_add(e).wrapping_add(k).wrapping_add(wi);
            e = d;
            d = c;
            c = bb.rotate_left(30);
            bb = a;
            a = t;
        }
        for (h, v) in self.h.iter_mut().zip([a, bb, c, d, e]) {
            *h = h.wrapping_add(v);
        }
    }
    fn finish(mut self) -> [u8; 20] {
        let bits = self.len * 8;
        let mut tail = vec![0x80u8];
        while (self.buf.len() + tail.len()) % 64 != 56 {
            tail.push(0);
        }
        tail.extend_from_slice(&bits.to_be_bytes());
        let len = self.len;
        self.update(&tail);
        self.len = len;
        let mut out = [0u8; 20];
        for (i, h) in self.h.iter().enumerate() {
            out[i * 4..i * 4 + 4].copy_from_slice(&h.to_be_bytes());
        }
        out
    }
}

// ---- Device Tree editing (for `phone-dtb`) ---------------------------------

struct Node {
    name: String,
    props: Vec<(String, Vec<u8>)>,
    children: Vec<Node>,
}

struct Fdt {
    rsv: Vec<(u64, u64)>,
    boot_cpu: u32,
    root: Node,
}

fn be32(b: &[u8], o: usize) -> u32 {
    u32::from_be_bytes(b[o..o + 4].try_into().unwrap())
}

fn parse(b: &[u8]) -> Result<Fdt, String> {
    if b.len() < 40 || be32(b, 0) != 0xd00d_feed {
        return Err("not a flattened Device Tree".into());
    }
    let (st, strs, rsv) = (be32(b, 8) as usize, be32(b, 12) as usize, be32(b, 16) as usize);
    let mut rs = Vec::new();
    let mut o = rsv;
    loop {
        let a = ((be32(b, o) as u64) << 32) | be32(b, o + 4) as u64;
        let n = ((be32(b, o + 8) as u64) << 32) | be32(b, o + 12) as u64;
        if a == 0 && n == 0 {
            break;
        }
        rs.push((a, n));
        o += 16;
    }
    let mut p = st;
    let mut stack: Vec<Node> = Vec::new();
    let mut root = None;
    loop {
        let t = be32(b, p);
        p += 4;
        match t {
            1 => {
                let len = b[p..].iter().position(|&c| c == 0).ok_or("bad node name")?;
                stack.push(Node { name: String::from_utf8_lossy(&b[p..p + len]).into(), props: Vec::new(), children: Vec::new() });
                p = (p + len + 4) & !3;
            }
            2 => {
                let n = stack.pop().ok_or("unbalanced tree")?;
                match stack.last_mut() {
                    Some(parent) => parent.children.push(n),
                    None => root = Some(n),
                }
            }
            3 => {
                let (len, nameoff) = (be32(b, p) as usize, be32(b, p + 4) as usize);
                let name = &b[strs + nameoff..];
                let name = String::from_utf8_lossy(&name[..name.iter().position(|&c| c == 0).unwrap_or(0)]).into();
                stack.last_mut().ok_or("property outside a node")?.props.push((name, b[p + 8..p + 8 + len].to_vec()));
                p = (p + 8 + len + 3) & !3;
            }
            4 => {}
            9 => break,
            _ => return Err(format!("bad token {t:#x}")),
        }
    }
    Ok(Fdt { rsv: rs, boot_cpu: be32(b, 28), root: root.ok_or("empty tree")? })
}

fn serialize(f: &Fdt) -> Vec<u8> {
    let mut st = Vec::new();
    let mut strs: Vec<u8> = Vec::new();
    fn walk(n: &Node, st: &mut Vec<u8>, strs: &mut Vec<u8>) {
        st.extend_from_slice(&1u32.to_be_bytes());
        st.extend_from_slice(n.name.as_bytes());
        st.push(0);
        while st.len() % 4 != 0 {
            st.push(0);
        }
        for (name, v) in &n.props {
            let mut key = name.as_bytes().to_vec();
            key.push(0);
            let off = strs.windows(key.len()).position(|w| w == &key[..]).unwrap_or_else(|| {
                let o = strs.len();
                strs.extend_from_slice(&key);
                o
            });
            st.extend_from_slice(&3u32.to_be_bytes());
            st.extend_from_slice(&(v.len() as u32).to_be_bytes());
            st.extend_from_slice(&(off as u32).to_be_bytes());
            st.extend_from_slice(v);
            while st.len() % 4 != 0 {
                st.push(0);
            }
        }
        for c in &n.children {
            walk(c, st, strs);
        }
        st.extend_from_slice(&2u32.to_be_bytes());
    }
    walk(&f.root, &mut st, &mut strs);
    st.extend_from_slice(&9u32.to_be_bytes());
    let rsv_off = 40usize;
    let mut rsv = Vec::new();
    for (a, n) in f.rsv.iter().chain([(0u64, 0u64)].iter()) {
        rsv.extend_from_slice(&a.to_be_bytes());
        rsv.extend_from_slice(&n.to_be_bytes());
    }
    let st_off = rsv_off + rsv.len();
    let strs_off = st_off + st.len();
    let total = strs_off + strs.len();
    let mut out = Vec::with_capacity(total);
    for v in [0xd00d_feedu32, total as u32, st_off as u32, strs_off as u32, rsv_off as u32, 17, 16, f.boot_cpu, strs.len() as u32, st.len() as u32] {
        out.extend_from_slice(&v.to_be_bytes());
    }
    out.extend_from_slice(&rsv);
    out.extend_from_slice(&st);
    out.extend_from_slice(&strs);
    out
}

fn cells(v: &[u64]) -> Vec<u8> {
    v.iter().flat_map(|&x| [((x >> 32) as u32).to_be_bytes(), (x as u32).to_be_bytes()].concat()).collect()
}
fn u32p(v: u32) -> Vec<u8> {
    v.to_be_bytes().to_vec()
}
fn strp(s: &str) -> Vec<u8> {
    let mut v = s.as_bytes().to_vec();
    v.push(0);
    v
}

/// Make QEMU's `virt` tree look like a phone's after its bootloader: a
/// `no-map` reservation holding a framebuffer and a `simple-framebuffer`
/// node under /chosen describing it (what lk2nd / ABL hand over).
pub fn phone_dtb(input: &[u8], fb: u64, w: u32, h: u32, format: &str) -> Result<Vec<u8>, String> {
    let mut f = parse(input)?;
    let bpp = if format == "r8g8b8" { 3 } else { 4 };
    let stride = w * bpp;
    let size = ((stride as u64 * h as u64) + 0xFFF) & !0xFFF;
    let unit = format!("{fb:x}");
    let rm = Node {
        name: "reserved-memory".into(),
        props: vec![("#address-cells".into(), u32p(2)), ("#size-cells".into(), u32p(2)), ("ranges".into(), Vec::new())],
        children: vec![Node { name: format!("framebuffer@{unit}"), props: vec![("reg".into(), cells(&[fb, size])), ("no-map".into(), Vec::new())], children: Vec::new() }],
    };
    f.root.children.retain(|c| c.name != "reserved-memory");
    f.root.children.push(rm);
    let chosen = match f.root.children.iter_mut().position(|c| c.name == "chosen") {
        Some(i) => &mut f.root.children[i],
        None => {
            f.root.children.push(Node { name: "chosen".into(), props: Vec::new(), children: Vec::new() });
            f.root.children.last_mut().unwrap()
        }
    };
    for (k, v) in [("#address-cells", u32p(2)), ("#size-cells", u32p(2)), ("ranges", Vec::new())] {
        if !chosen.props.iter().any(|p| p.0 == k) {
            chosen.props.push((k.into(), v));
        }
    }
    chosen.children.retain(|c| !c.name.starts_with("framebuffer"));
    chosen.children.push(Node {
        name: format!("framebuffer@{unit}"),
        props: vec![
            ("compatible".into(), strp("simple-framebuffer")),
            ("reg".into(), cells(&[fb, size])),
            ("width".into(), u32p(w)),
            ("height".into(), u32p(h)),
            ("stride".into(), u32p(stride)),
            ("format".into(), strp(format)),
            ("status".into(), strp("okay")),
        ],
        children: Vec::new(),
    });
    Ok(serialize(&f))
}

/// `bzimage bootimg ...` / `bzimage phone-dtb ...`.
pub fn command(args: &[String]) -> Result<(), String> {
    let val = |flag: &str| args.iter().position(|a| a == flag).and_then(|i| args.get(i + 1)).cloned();
    let has = |flag: &str| args.iter().any(|a| a == flag);
    match args.first().map(String::as_str) {
        Some("phone-dtb") => {
            let (input, output) = (args.get(1).ok_or("phone-dtb IN OUT --fb ADDR WxH")?, args.get(2).ok_or("phone-dtb IN OUT --fb ADDR WxH")?);
            let i = args.iter().position(|a| a == "--fb").ok_or("--fb ADDR WxH")?;
            let addr = args.get(i + 1).ok_or("--fb ADDR")?;
            let addr = u64::from_str_radix(addr.trim_start_matches("0x"), 16).map_err(|e| e.to_string())?;
            let (w, h) = args.get(i + 2).and_then(|s| s.split_once('x')).ok_or("--fb ADDR WxH")?;
            let (w, h) = (w.parse().map_err(|_| "width")?, h.parse().map_err(|_| "height")?);
            let format = val("--format").unwrap_or_else(|| "a8r8g8b8".into());
            let blob = std::fs::read(input).map_err(|e| format!("{input}: {e}"))?;
            let out = phone_dtb(&blob, addr, w, h, &format)?;
            parse(&out)?; // round trip
            std::fs::write(output, &out).map_err(|e| e.to_string())?;
            println!("phone-dtb: {output}: simple-framebuffer {w}x{h} {format} at {addr:#x} (no-map reservation)");
            Ok(())
        }
        Some("bootimg") if has("--unpack") => {
            let file = val("--unpack").ok_or("--unpack FILE DIR")?;
            let i = args.iter().position(|a| a == "--unpack").unwrap();
            let dir = args.get(i + 2).cloned().unwrap_or_else(|| ".".into());
            let img = std::fs::read(&file).map_err(|e| format!("{file}: {e}"))?;
            let p = unpack(&img)?;
            let dir = Path::new(&dir);
            std::fs::create_dir_all(dir).map_err(|e| e.to_string())?;
            std::fs::write(dir.join("Image"), &p.kernel).map_err(|e| e.to_string())?;
            std::fs::write(dir.join("ramdisk.img"), &p.ramdisk).map_err(|e| e.to_string())?;
            if let Some(d) = &p.dtb {
                std::fs::write(dir.join("board.dtb"), d).map_err(|e| e.to_string())?;
            }
            std::fs::write(dir.join("cmdline.txt"), &p.cmdline).map_err(|e| e.to_string())?;
            println!(
                "bootimg: header v{}, page {}, kernel {} bytes{}, ramdisk {} bytes, tree {}, id {}, cmdline \"{}\"",
                p.header,
                p.page,
                p.kernel.len(),
                if p.gzip { " (gzip)" } else { "" },
                p.ramdisk.len(),
                p.dtb.as_ref().map(|d| format!("{} bytes", d.len())).unwrap_or_else(|| "none".into()),
                if p.id_ok { "ok" } else { "MISMATCH" },
                p.cmdline
            );
            if !p.id_ok {
                return Err("SHA-1 id does not match the contents".into());
            }
            Ok(())
        }
        Some("bootimg") => {
            let mut l = preset(&val("--preset").unwrap_or_else(|| "msm8916".into())).ok_or("--preset msm8916|sdm845|qemu")?;
            if let Some(h) = val("--header") {
                l.header = h.parse().map_err(|_| "--header 0|2")?;
            }
            if let Some(p) = val("--pagesize") {
                l.page = p.parse().map_err(|_| "--pagesize")?;
            }
            for (flag, slot) in [("--base", &mut l.base), ("--kernel-offset", &mut l.kernel), ("--ramdisk-offset", &mut l.ramdisk), ("--tags-offset", &mut l.tags), ("--dtb-offset", &mut l.dtb)] {
                if let Some(v) = val(flag) {
                    *slot = u64::from_str_radix(v.trim_start_matches("0x"), 16).map_err(|_| format!("{flag} HEX"))?;
                }
            }
            if has("--raw") {
                l.gzip = false;
            }
            if has("--gzip") {
                l.gzip = true;
            }
            let kernel_path = val("--kernel").unwrap_or_else(|| "dist/kernel8.img".into());
            let kernel = std::fs::read(&kernel_path).map_err(|e| format!("{kernel_path}: {e}"))?;
            let ramdisk = if has("--no-ramdisk") {
                Vec::new()
            } else {
                let r = val("--ramdisk").unwrap_or_else(|| "dist/buitenzorg-phone-disk.img".into());
                std::fs::read(&r).map_err(|e| format!("{r}: {e}"))?
            };
            let dtb = match val("--dtb") {
                Some(d) => Some(std::fs::read(&d).map_err(|e| format!("{d}: {e}"))?),
                None => {
                    eprintln!("bootimg: no --dtb: a phone's bootloader needs the board's Device Tree");
                    None
                }
            };
            let cmdline = val("--cmdline").unwrap_or_else(|| "bz.profile=phone".into());
            let out = val("-o").unwrap_or_else(|| "dist/buitenzorg-phone-boot.img".into());
            let img = pack(&l, &kernel, &ramdisk, dtb.as_deref(), &cmdline, "buitenzorg")?;
            std::fs::write(&out, &img).map_err(|e| format!("{out}: {e}"))?;
            println!("bootimg: {out} ({} MiB, header v{}, page {}, {}, cmdline \"{cmdline}\")", img.len() >> 20, l.header, l.page, if l.gzip { "Image.gz" } else { "Image" });
            Ok(())
        }
        _ => Err("usage: bzimage bootimg [--preset msm8916|sdm845|qemu] --dtb BOARD.dtb [-o OUT] | bzimage bootimg --unpack IMG DIR | bzimage phone-dtb IN OUT --fb ADDR WxH".into()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sha1_vectors() {
        let mut s = Sha1::new();
        s.update(b"abc");
        assert_eq!(s.finish()[..4], [0xa9, 0x99, 0x3e, 0x36]);
        let mut s = Sha1::new();
        s.update(&vec![b'a'; 1_000_000]);
        assert_eq!(s.finish()[..4], [0x34, 0xaa, 0x97, 0x3c]);
    }

    #[test]
    fn pack_unpack_round_trip() {
        let mut kernel = vec![0u8; 5000];
        kernel[56..60].copy_from_slice(b"ARMd");
        kernel[100] = 7;
        let dtb = phone_dtb(&serialize(&Fdt { rsv: vec![], boot_cpu: 0, root: Node { name: String::new(), props: vec![], children: vec![] } }), 0x5000_0000, 720, 1280, "a8r8g8b8").unwrap();
        for preset_name in ["msm8916", "sdm845"] {
            let l = preset(preset_name).unwrap();
            let img = pack(&l, &kernel, b"RAMDISK!", Some(&dtb), "bz.profile=phone", "t").unwrap();
            let p = unpack(&img).unwrap();
            assert_eq!(p.kernel, kernel);
            assert_eq!(p.ramdisk, b"RAMDISK!");
            assert_eq!(p.dtb.as_deref(), Some(&dtb[..]));
            assert_eq!(p.cmdline, "bz.profile=phone");
            assert!(p.id_ok);
        }
    }
}
