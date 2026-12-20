//! TKIP pieces a Wi-Fi station needs to *receive* group traffic of a
//! network whose group cipher is TKIP (mixed WPA/WPA2 routers): the Michael
//! MIC (IEEE 802.11-2020 12.5.2.3) checked on every decrypted MSDU, and the
//! phase-1 key mixing (12.5.2.5) that Intel firmware wants with the key
//! (`tkip_rx_ttak`). Generic, integer only. Sending never uses TKIP: our
//! unicast frames go out with the CCMP pairwise key.

/// Michael over `data` with an 8-byte key; returns the 8-byte MIC.
pub fn michael(key: &[u8; 8], data: &[u8]) -> [u8; 8] {
    let mut l = u32::from_le_bytes([key[0], key[1], key[2], key[3]]);
    let mut r = u32::from_le_bytes([key[4], key[5], key[6], key[7]]);
    let block = |m: u32, l: &mut u32, r: &mut u32| {
        *l ^= m;
        *r ^= l.rotate_left(17);
        *l = l.wrapping_add(*r);
        *r ^= ((*l & 0xff00_ff00) >> 8) | ((*l & 0x00ff_00ff) << 8);
        *l = l.wrapping_add(*r);
        *r ^= l.rotate_left(3);
        *l = l.wrapping_add(*r);
        *r ^= l.rotate_right(2);
        *l = l.wrapping_add(*r);
    };
    let mut chunks = data.chunks_exact(4);
    for c in &mut chunks {
        block(u32::from_le_bytes([c[0], c[1], c[2], c[3]]), &mut l, &mut r);
    }
    // padding: 0x5a, then zeros to a whole word, then one more zero word
    let rest = chunks.remainder();
    let mut last = [0u8; 4];
    last[..rest.len()].copy_from_slice(rest);
    last[rest.len()] = 0x5a;
    block(u32::from_le_bytes(last), &mut l, &mut r);
    block(0, &mut l, &mut r);
    let mut out = [0u8; 8];
    out[..4].copy_from_slice(&l.to_le_bytes());
    out[4..].copy_from_slice(&r.to_le_bytes());
    out
}

/// The Michael MIC of an MSDU: DA, SA, priority, three zero bytes, data.
pub fn msdu_mic(key: &[u8; 8], da: &[u8; 6], sa: &[u8; 6], priority: u8, data: &[u8]) -> [u8; 8] {
    let mut m = alloc::vec::Vec::with_capacity(16 + data.len());
    m.extend_from_slice(da);
    m.extend_from_slice(sa);
    m.extend_from_slice(&[priority, 0, 0, 0]);
    m.extend_from_slice(data);
    michael(key, &m)
}

/// The AES S-box entry `x` (computed: multiplicative inverse in GF(2^8),
/// then the affine map).
fn aes_sbox(x: u8) -> u8 {
    let mul = |mut a: u8, mut b: u8| -> u8 {
        let mut p = 0u8;
        while b != 0 {
            if b & 1 != 0 {
                p ^= a;
            }
            let hi = a & 0x80;
            a <<= 1;
            if hi != 0 {
                a ^= 0x1b;
            }
            b >>= 1;
        }
        p
    };
    // x^254 = x^-1 (0 stays 0)
    let mut inv = 1u8;
    let mut base = x;
    let mut e = 254u32;
    while e != 0 {
        if e & 1 != 0 {
            inv = mul(inv, base);
        }
        base = mul(base, base);
        e >>= 1;
    }
    if x == 0 {
        inv = 0;
    }
    inv ^ inv.rotate_left(1) ^ inv.rotate_left(2) ^ inv.rotate_left(3) ^ inv.rotate_left(4) ^ 0x63
}

/// TKIP's 16-bit S-box: (2*S[v] << 8) | 3*S[v], applied to both bytes.
fn tkip_s(v: u16) -> u16 {
    let t = |i: u8| -> u16 {
        let s = aes_sbox(i);
        let s2 = (s << 1) ^ if s & 0x80 != 0 { 0x1b } else { 0 };
        (s2 as u16) << 8 | (s2 ^ s) as u16
    };
    t(v as u8) ^ t((v >> 8) as u8).swap_bytes()
}

/// Phase-1 key mixing: the five 16-bit words (P1K / TTAK) of temporal key
/// `tk`, transmitter address `ta` and the upper 32 bits of the TSC.
pub fn phase1(tk: &[u8], ta: &[u8; 6], iv32: u32) -> [u16; 5] {
    let w = |o: usize| u16::from_le_bytes([tk[o], tk[o + 1]]);
    let mut p = [
        iv32 as u16,
        (iv32 >> 16) as u16,
        u16::from_le_bytes([ta[0], ta[1]]),
        u16::from_le_bytes([ta[2], ta[3]]),
        u16::from_le_bytes([ta[4], ta[5]]),
    ];
    for i in 0..8u16 {
        let j = 2 * (i as usize & 1);
        p[0] = p[0].wrapping_add(tkip_s(p[4] ^ w(j)));
        p[1] = p[1].wrapping_add(tkip_s(p[0] ^ w(4 + j)));
        p[2] = p[2].wrapping_add(tkip_s(p[1] ^ w(8 + j)));
        p[3] = p[3].wrapping_add(tkip_s(p[2] ^ w(12 + j)));
        p[4] = p[4].wrapping_add(tkip_s(p[3] ^ w(j))).wrapping_add(i);
    }
    p
}

/// The upper 32 bits of the TSC from a TKIP IV header (8 bytes after the
/// MAC header), and its key id.
pub fn iv32_of(iv: &[u8]) -> Option<(u32, u8)> {
    if iv.len() < 8 || iv[3] & 0x20 == 0 {
        return None;
    }
    Some((u32::from_le_bytes([iv[4], iv[5], iv[6], iv[7]]), iv[3] >> 6))
}

/// IEEE 802.11 Michael test vectors (Annex J) and a phase-1 vector.
pub fn self_test() -> Result<(), alloc::string::String> {
    let h8 = |s: &str| -> [u8; 8] { core::array::from_fn(|i| u8::from_str_radix(&s[2 * i..2 * i + 2], 16).unwrap()) };
    let chain = [
        ("0000000000000000", "", "82925c1ca1d130b8"),
        ("82925c1ca1d130b8", "M", "434721ca40639b3f"),
        ("434721ca40639b3f", "Mi", "e8f9becae97e5d29"),
        ("e8f9becae97e5d29", "Mic", "90038fc6cf13c1db"),
        ("90038fc6cf13c1db", "Mich", "d55e100510128986"),
        ("d55e100510128986", "Michael", "0a942b124ecaa546"),
    ];
    let mic_ok = chain.iter().all(|(k, m, out)| michael(&h8(k), m.as_bytes()) == h8(out));
    let tk: [u8; 16] = core::array::from_fn(|i| i as u8);
    let p1 = phase1(&tk, &[0x10, 0x22, 0x33, 0x44, 0x55, 0x66], 0);
    let p1_ok = p1 == [0x3DD2, 0x016E, 0x76F4, 0x8697, 0xB2E8];
    if mic_ok && p1_ok {
        Ok(())
    } else {
        Err(alloc::format!("michael {} phase1 {} ({:04x?})", mic_ok, p1_ok, p1))
    }
}
