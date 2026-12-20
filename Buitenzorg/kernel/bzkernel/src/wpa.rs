//! WPA2/WPA3-Personal on the host side (IEEE 802.11-2016 12.7): the 4-way
//! handshake and the group-key handshake of a supplicant, for Wi-Fi chips
//! whose firmware has no supplicant of its own (Intel iwlmvm). AKM PSK
//! (00-0F-AC:2) with key descriptor version 2 (HMAC-SHA1 MIC, PRF-SHA1 PTK);
//! AKM SAE (00-0F-AC:8, WPA3, PMK from `sae.rs`) with the AKM-defined
//! descriptor version 0 (AES-128-CMAC MIC, KDF-SHA256 PTK) and management
//! frame protection (the IGTK KDE is handed out with the GTK). Pairwise CCMP,
//! AES key wrap. Generic code: no hardware here.
//!
//! The driver hands every EAPOL frame it receives to `Supplicant::on_eapol`
//! and sends back what it returns; when the 4-way handshake ends it installs
//! the pairwise key (TK) and the group key it was given.

use alloc::string::String;
use alloc::vec::Vec;

use hmac::{Hmac, Mac};

type HmacSha1 = Hmac<sha1::Sha1>;

pub const OUI: [u8; 3] = [0x00, 0x0F, 0xAC];
pub const CIPHER_CCMP: u8 = 4;
#[allow(dead_code)]
pub const CIPHER_TKIP: u8 = 2;
pub const AKM_PSK: u8 = 2;
pub const AKM_SAE: u8 = 8;
/// BIP-CMAC-128, the group management cipher of a network with MFP.
pub const CIPHER_BIP_CMAC: u8 = 6;

/// The PMK of a passphrase network: PBKDF2-HMAC-SHA1(passphrase, SSID, 4096, 256 bits).
pub fn psk(ssid: &str, pass: &str) -> [u8; 32] {
    let mut k = [0u8; 32];
    pbkdf2::pbkdf2_hmac::<sha1::Sha1>(pass.as_bytes(), ssid.as_bytes(), 4096, &mut k);
    k
}

fn hmac_sha1(key: &[u8], parts: &[&[u8]]) -> [u8; 20] {
    let mut m = <HmacSha1 as Mac>::new_from_slice(key).expect("HMAC takes any key length");
    for p in parts {
        m.update(p);
    }
    let mut out = [0u8; 20];
    out.copy_from_slice(&m.finalize().into_bytes());
    out
}

/// PRF-n of IEEE 802.11 (12.7.1.2): HMAC-SHA1(K, A || 0 || B || i), i = 0, 1, ...
pub fn prf(key: &[u8], label: &[u8], data: &[u8], out: &mut [u8]) {
    let mut i = 0u8;
    let mut at = 0;
    while at < out.len() {
        let h = hmac_sha1(key, &[label, &[0], data, &[i]]);
        let n = (out.len() - at).min(20);
        out[at..at + n].copy_from_slice(&h[..n]);
        at += n;
        i += 1;
    }
}

#[derive(Clone, Copy)]
pub struct Ptk {
    pub kck: [u8; 16],
    pub kek: [u8; 16],
    pub tk: [u8; 16],
}

pub fn derive_ptk(pmk: &[u8; 32], aa: &[u8; 6], spa: &[u8; 6], anonce: &[u8; 32], snonce: &[u8; 32]) -> Ptk {
    let mut d = Vec::with_capacity(76);
    let (lo, hi) = if aa < spa { (aa, spa) } else { (spa, aa) };
    d.extend_from_slice(lo);
    d.extend_from_slice(hi);
    let (lo, hi) = if anonce < snonce { (anonce, snonce) } else { (snonce, anonce) };
    d.extend_from_slice(lo);
    d.extend_from_slice(hi);
    let mut p = [0u8; 48];
    prf(pmk, b"Pairwise key expansion", &d, &mut p);
    let mut k = Ptk { kck: [0; 16], kek: [0; 16], tk: [0; 16] };
    k.kck.copy_from_slice(&p[..16]);
    k.kek.copy_from_slice(&p[16..32]);
    k.tk.copy_from_slice(&p[32..48]);
    k
}

/// RFC 3394 AES key unwrap (128-bit KEK). None = integrity check failed.
pub fn aes_unwrap(kek: &[u8; 16], c: &[u8]) -> Option<Vec<u8>> {
    use aes::cipher::{BlockDecrypt, KeyInit};
    if c.len() < 24 || c.len() % 8 != 0 {
        return None;
    }
    let cipher = aes::Aes128::new_from_slice(kek).unwrap();
    let n = c.len() / 8 - 1;
    let mut a = [0u8; 8];
    a.copy_from_slice(&c[..8]);
    let mut r: Vec<[u8; 8]> = (0..n).map(|i| c[8 + i * 8..16 + i * 8].try_into().unwrap()).collect();
    for j in (0..6).rev() {
        for i in (0..n).rev() {
            let t = (n * j + i + 1) as u64;
            let mut b = [0u8; 16];
            let x = u64::from_be_bytes(a) ^ t;
            b[..8].copy_from_slice(&x.to_be_bytes());
            b[8..].copy_from_slice(&r[i]);
            cipher.decrypt_block(aes::Block::from_mut_slice(&mut b));
            a.copy_from_slice(&b[..8]);
            r[i].copy_from_slice(&b[8..]);
        }
    }
    if a != [0xA6; 8] {
        return None;
    }
    Some(r.concat())
}

/// RFC 3394 AES key wrap (the self-test's authenticator uses it).
pub fn aes_wrap(kek: &[u8; 16], p: &[u8]) -> Vec<u8> {
    use aes::cipher::{BlockEncrypt, KeyInit};
    let cipher = aes::Aes128::new_from_slice(kek).unwrap();
    let n = p.len() / 8;
    let mut a = [0xA6u8; 8];
    let mut r: Vec<[u8; 8]> = (0..n).map(|i| p[i * 8..i * 8 + 8].try_into().unwrap()).collect();
    for j in 0..6 {
        for i in 0..n {
            let mut b = [0u8; 16];
            b[..8].copy_from_slice(&a);
            b[8..].copy_from_slice(&r[i]);
            cipher.encrypt_block(aes::Block::from_mut_slice(&mut b));
            let t = (n * j + i + 1) as u64;
            a = (u64::from_be_bytes(b[..8].try_into().unwrap()) ^ t).to_be_bytes();
            r[i].copy_from_slice(&b[8..]);
        }
    }
    let mut out = a.to_vec();
    for x in r {
        out.extend_from_slice(&x);
    }
    out
}

/// The RSN element a supplicant sends: version 1, the network's group
/// cipher, pairwise CCMP, AKM PSK, no capabilities (no MFP).
pub fn rsn_ie(group: u8) -> [u8; 22] {
    [
        0x30, 20, 1, 0, // id, length, version
        0x00, 0x0F, 0xAC, group, // group cipher
        1, 0, 0x00, 0x0F, 0xAC, CIPHER_CCMP, // one pairwise suite
        1, 0, 0x00, 0x0F, 0xAC, AKM_PSK, // one AKM suite
        0, 0, // RSN capabilities
    ]
}

/// The RSN element for an AKM: PSK without MFP (`rsn_ie`), or SAE with
/// MFP capable (+ required when the network requires it), no PMKID and the
/// BIP-CMAC-128 group management cipher.
pub fn rsn_ie_for(group: u8, akm: u8, mfp_required: bool) -> Vec<u8> {
    if akm != AKM_SAE {
        return rsn_ie(group).to_vec();
    }
    let caps: u16 = (1 << 7) | if mfp_required { 1 << 6 } else { 0 };
    let mut ie = alloc::vec![0x30, 26, 1, 0, 0x00, 0x0F, 0xAC, group, 1, 0, 0x00, 0x0F, 0xAC, CIPHER_CCMP, 1, 0, 0x00, 0x0F, 0xAC, AKM_SAE];
    ie.extend_from_slice(&caps.to_le_bytes());
    ie.extend_from_slice(&[0, 0, 0x00, 0x0F, 0xAC, CIPHER_BIP_CMAC]); // no PMKIDs, group management cipher
    ie
}

/// What a network's RSN element (body, after id + length) offers.
#[derive(Clone, Copy, Debug, Default)]
pub struct Rsn {
    pub group: u8,
    pub ccmp: bool,
    pub psk: bool,
    /// AKM 8 (SAE) offered (alone = WPA3-only; with PSK = transition mode)
    pub sae: bool,
    pub sae_only: bool,
    pub mfp_capable: bool,
    pub mfp_required: bool,
}

impl Rsn {
    /// The AKM a supplicant should use: SAE when it is the only choice or
    /// when `prefer_sae` (WPA3 transition networks), else PSK.
    pub fn akm(&self, prefer_sae: bool) -> u8 {
        if self.sae && (self.sae_only || prefer_sae) { AKM_SAE } else { AKM_PSK }
    }
}

pub fn parse_rsn(b: &[u8]) -> Option<Rsn> {
    if b.len() < 2 || u16::from_le_bytes([b[0], b[1]]) != 1 {
        return None;
    }
    let mut r = Rsn { group: CIPHER_CCMP, ccmp: true, psk: true, ..Rsn::default() };
    let mut p = 2;
    if b.len() >= p + 4 {
        if b[p..p + 3] == OUI {
            r.group = b[p + 3];
        }
        p += 4;
    } else {
        return Some(r);
    }
    if b.len() >= p + 2 {
        let n = u16::from_le_bytes([b[p], b[p + 1]]) as usize;
        p += 2;
        r.ccmp = (0..n).any(|i| b.get(p + 4 * i..p + 4 * i + 4) == Some(&[0x00, 0x0F, 0xAC, CIPHER_CCMP]));
        p += 4 * n;
    }
    if b.len() >= p + 2 {
        let n = u16::from_le_bytes([b[p], b[p + 1]]) as usize;
        p += 2;
        let akm = |s: u8| (0..n).any(|i| b.get(p + 4 * i..p + 4 * i + 4) == Some(&[0x00, 0x0F, 0xAC, s]));
        r.psk = akm(AKM_PSK);
        r.sae = akm(AKM_SAE);
        r.sae_only = !r.psk && r.sae;
        p += 4 * n;
    }
    if b.len() >= p + 2 {
        let caps = u16::from_le_bytes([b[p], b[p + 1]]);
        r.mfp_required = caps & (1 << 6) != 0;
        r.mfp_capable = caps & (1 << 7) != 0;
    }
    Some(r)
}

/// The PTK of AKM SAE (and other SHA-256 AKMs): KDF-SHA256(PMK, "Pairwise
/// key expansion", MIN(AA, SPA) || MAX(AA, SPA) || MIN(ANonce, SNonce) ||
/// MAX(ANonce, SNonce), 384 bits).
pub fn derive_ptk_sha256(pmk: &[u8; 32], aa: &[u8; 6], spa: &[u8; 6], anonce: &[u8; 32], snonce: &[u8; 32]) -> Ptk {
    let mut ctx = Vec::with_capacity(76);
    let (a1, a2) = if aa < spa { (aa, spa) } else { (spa, aa) };
    let (n1, n2) = if anonce < snonce { (anonce, snonce) } else { (snonce, anonce) };
    ctx.extend_from_slice(a1);
    ctx.extend_from_slice(a2);
    ctx.extend_from_slice(n1);
    ctx.extend_from_slice(n2);
    let k = crate::sae::kdf256(pmk, "Pairwise key expansion", &ctx, 384);
    let mut p = Ptk { kck: [0; 16], kek: [0; 16], tk: [0; 16] };
    p.kck.copy_from_slice(&k[..16]);
    p.kek.copy_from_slice(&k[16..32]);
    p.tk.copy_from_slice(&k[32..48]);
    p
}

/// AES-128-CMAC (RFC 4493).
pub fn aes_cmac(key: &[u8; 16], msg: &[u8]) -> [u8; 16] {
    use aes::cipher::{BlockEncrypt, KeyInit};
    let c = aes::Aes128::new(key.into());
    let enc = |b: &mut [u8; 16]| {
        let mut blk = aes::Block::from(*b);
        c.encrypt_block(&mut blk);
        b.copy_from_slice(&blk);
    };
    let dbl = |b: &[u8; 16]| -> [u8; 16] {
        let mut o = [0u8; 16];
        let mut carry = 0u8;
        for i in (0..16).rev() {
            o[i] = (b[i] << 1) | carry;
            carry = b[i] >> 7;
        }
        if b[0] & 0x80 != 0 {
            o[15] ^= 0x87;
        }
        o
    };
    let mut l = [0u8; 16];
    enc(&mut l);
    let k1 = dbl(&l);
    let k2 = dbl(&k1);
    let n = if msg.is_empty() { 1 } else { (msg.len() + 15) / 16 };
    let complete = !msg.is_empty() && msg.len() % 16 == 0;
    let mut x = [0u8; 16];
    for i in 0..n {
        let mut blk = [0u8; 16];
        let part = &msg[16 * i..(16 * i + 16).min(msg.len())];
        blk[..part.len()].copy_from_slice(part);
        if i == n - 1 {
            if complete {
                for j in 0..16 {
                    blk[j] ^= k1[j];
                }
            } else {
                blk[part.len()] = 0x80;
                for j in 0..16 {
                    blk[j] ^= k2[j];
                }
            }
        }
        for j in 0..16 {
            x[j] ^= blk[j];
        }
        enc(&mut x);
    }
    x
}

// key information bits
const KI_VERSION_2: u16 = 2;
/// AKM-defined descriptor version (SAE): CMAC MIC, AES key wrap.
const KI_VERSION_0: u16 = 0;
const KI_PAIRWISE: u16 = 1 << 3;
const KI_INSTALL: u16 = 1 << 6;
const KI_ACK: u16 = 1 << 7;
const KI_MIC: u16 = 1 << 8;
const KI_SECURE: u16 = 1 << 9;
const KI_ENCRYPTED: u16 = 1 << 12;

/// An EAPOL-Key frame (from the 802.1X version byte on).
struct Key<'a> {
    version: u8,
    info: u16,
    replay: [u8; 8],
    nonce: [u8; 32],
    data: &'a [u8],
}

fn parse_key(f: &[u8]) -> Option<Key<'_>> {
    // version, type 3 = Key, body length, descriptor type 2 = RSN
    if f.len() < 99 || f[1] != 3 || f[4] != 2 {
        return None;
    }
    let body = u16::from_be_bytes([f[2], f[3]]) as usize;
    let dlen = u16::from_be_bytes([f[97], f[98]]) as usize;
    if 4 + body > f.len() || 99 + dlen > f.len() {
        return None;
    }
    Some(Key {
        version: f[0],
        info: u16::from_be_bytes([f[5], f[6]]),
        replay: f[9..17].try_into().ok()?,
        nonce: f[17..49].try_into().ok()?,
        data: &f[99..99 + dlen],
    })
}

fn mic(akm: u8, kck: &[u8; 16], f: &[u8]) -> [u8; 16] {
    if akm == AKM_SAE {
        aes_cmac(kck, f)
    } else {
        let m = hmac_sha1(kck, &[f]);
        let mut o = [0u8; 16];
        o.copy_from_slice(&m[..16]);
        o
    }
}

fn mic_ok(kck: &[u8; 16], f: &[u8]) -> bool {
    mic_ok_akm(AKM_PSK, kck, f)
}

fn mic_ok_akm(akm: u8, kck: &[u8; 16], f: &[u8]) -> bool {
    let mut c = f.to_vec();
    c[81..97].fill(0);
    let m = mic(akm, kck, &c);
    let mut d = 0u8;
    for i in 0..16 {
        d |= m[i] ^ f[81 + i];
    }
    d == 0
}

/// Build an EAPOL-Key frame and sign it with `kck` (HMAC-SHA1, AKM PSK).
fn build_key(version: u8, info: u16, replay: &[u8; 8], nonce: &[u8; 32], data: &[u8], kck: &[u8; 16]) -> Vec<u8> {
    build_key_akm(AKM_PSK, version, info, replay, nonce, data, kck)
}

/// Build an EAPOL-Key frame and sign it with `kck` the way `akm` wants.
fn build_key_akm(akm: u8, version: u8, info: u16, replay: &[u8; 8], nonce: &[u8; 32], data: &[u8], kck: &[u8; 16]) -> Vec<u8> {
    let body = 95 + data.len();
    let mut f = Vec::with_capacity(4 + body);
    f.push(version);
    f.push(3);
    f.extend_from_slice(&(body as u16).to_be_bytes());
    f.push(2);
    f.extend_from_slice(&info.to_be_bytes());
    f.extend_from_slice(&0u16.to_be_bytes()); // key length
    f.extend_from_slice(replay);
    f.extend_from_slice(nonce);
    f.extend_from_slice(&[0; 16 + 8 + 8 + 16]); // IV, RSC, reserved, MIC
    f.extend_from_slice(&(data.len() as u16).to_be_bytes());
    f.extend_from_slice(data);
    let m = mic(akm, kck, &f);
    f[81..97].copy_from_slice(&m);
    f
}

/// The IGTK KDE (dd len 00-0F-AC:9: key id, IPN, IGTK) in unwrapped key data.
fn find_igtk(data: &[u8]) -> Option<(u16, [u8; 6], Vec<u8>)> {
    let mut p = 0;
    while p + 2 <= data.len() {
        let (id, len) = (data[p], data[p + 1] as usize);
        if id == 0xDD && len == 0 {
            break;
        }
        let v = data.get(p + 2..p + 2 + len)?;
        if id == 0xDD && len >= 4 + 8 + 16 && v[..3] == OUI && v[3] == 9 {
            let ipn: [u8; 6] = v[6..12].try_into().ok()?;
            return Some((u16::from_le_bytes([v[4], v[5]]), ipn, v[12..].to_vec()));
        }
        p += 2 + len;
    }
    None
}

/// The GTK key data element (KDE dd len 00-0F-AC:1) in unwrapped key data.
fn find_gtk(data: &[u8]) -> Option<(u8, Vec<u8>)> {
    let mut p = 0;
    while p + 2 <= data.len() {
        let (id, len) = (data[p], data[p + 1] as usize);
        if id == 0xDD && len == 0 {
            break; // padding
        }
        let v = data.get(p + 2..p + 2 + len)?;
        if id == 0xDD && len >= 6 && v[..3] == OUI && v[3] == 1 {
            return Some((v[4] & 3, v[6..].to_vec()));
        }
        p += 2 + len;
    }
    None
}

/// What to do after an EAPOL frame.
#[derive(Default)]
pub struct Step {
    /// EAPOL frame to send to the authenticator.
    pub reply: Option<Vec<u8>>,
    /// Install this pairwise TK (after the reply has been sent).
    pub ptk: Option<[u8; 16]>,
    /// Install this group key (key id, key) after the reply.
    pub gtk: Option<(u8, Vec<u8>)>,
    /// Install this integrity group key (key id, IPN, key) after the reply (MFP).
    pub igtk: Option<(u16, [u8; 6], Vec<u8>)>,
    /// The 4-way handshake just completed.
    pub done: bool,
    pub error: Option<String>,
}

pub struct Supplicant {
    pmk: [u8; 32],
    aa: [u8; 6],
    spa: [u8; 6],
    group: u8,
    snonce: [u8; 32],
    ptk: Option<Ptk>,
    replay: Option<u64>,
    akm: u8,
    /// the RSN element sent in the association request (repeated in message 2)
    ie: Vec<u8>,
    pub complete: bool,
}

impl Supplicant {
    pub fn new(pmk: [u8; 32], aa: [u8; 6], spa: [u8; 6], group: u8) -> Self {
        let mut snonce = [0u8; 32];
        crate::rng::fill(&mut snonce);
        Supplicant { pmk, aa, spa, group, snonce, ptk: None, replay: None, akm: AKM_PSK, ie: rsn_ie(group).to_vec(), complete: false }
    }

    /// A supplicant for `akm` (PSK or SAE) that sent `ie` in its association request.
    pub fn new_akm(pmk: [u8; 32], aa: [u8; 6], spa: [u8; 6], group: u8, akm: u8, ie: Vec<u8>) -> Self {
        let mut s = Supplicant::new(pmk, aa, spa, group);
        s.akm = akm;
        s.ie = ie;
        s
    }

    /// Handle one EAPOL frame from the authenticator.
    pub fn on_eapol(&mut self, f: &[u8]) -> Step {
        let mut s = Step::default();
        let Some(k) = parse_key(f) else { return s };
        let want = if self.akm == AKM_SAE { KI_VERSION_0 } else { KI_VERSION_2 };
        if k.info & 7 != want {
            s.error = Some(alloc::format!("key descriptor version {} (expected {} for AKM {})", k.info & 7, want, self.akm));
            return s;
        }
        let akm = self.akm;
        if k.info & KI_ACK == 0 {
            return s;
        }
        let rc = u64::from_be_bytes(k.replay);
        // message 1 may repeat with the same counter; the others must grow
        if let Some(last) = self.replay {
            if rc < last || (rc == last && k.info & KI_MIC != 0) {
                return s;
            }
        }
        let pairwise = k.info & KI_PAIRWISE != 0;
        if pairwise && k.info & KI_MIC == 0 {
            // message 1: ANonce -> PTK, answer with message 2 (SNonce + our RSN element)
            let ptk = if akm == AKM_SAE {
                derive_ptk_sha256(&self.pmk, &self.aa, &self.spa, &k.nonce, &self.snonce)
            } else {
                derive_ptk(&self.pmk, &self.aa, &self.spa, &k.nonce, &self.snonce)
            };
            self.ptk = Some(ptk);
            self.replay = Some(rc);
            s.reply = Some(build_key_akm(akm, k.version, want | KI_PAIRWISE | KI_MIC, &k.replay, &self.snonce, &self.ie, &ptk.kck));
            return s;
        }
        let Some(ptk) = self.ptk else { return s };
        if !mic_ok_akm(akm, &ptk.kck, f) {
            s.error = Some(String::from("MIC salah (kata sandi salah?)"));
            return s;
        }
        self.replay = Some(rc);
        let data = if k.info & KI_ENCRYPTED != 0 {
            match aes_unwrap(&ptk.kek, k.data) {
                Some(d) => d,
                None => {
                    s.error = Some(String::from("key data does not unwrap"));
                    return s;
                }
            }
        } else {
            k.data.to_vec()
        };
        if pairwise {
            // message 3: install the PTK and the GTK, answer with message 4
            if k.info & KI_INSTALL == 0 {
                return s;
            }
            s.reply = Some(build_key_akm(akm, k.version, want | KI_PAIRWISE | KI_MIC | KI_SECURE, &k.replay, &[0; 32], &[], &ptk.kck));
            s.ptk = Some(ptk.tk);
            s.gtk = find_gtk(&data);
            s.igtk = find_igtk(&data);
            if s.gtk.is_none() {
                s.error = Some(String::from("message 3 carries no group key"));
            }
            self.complete = true;
            s.done = true;
        } else {
            // group key handshake message 1: new GTK, answer with message 2
            s.gtk = find_gtk(&data);
            s.igtk = find_igtk(&data);
            s.reply = Some(build_key_akm(akm, k.version, want | KI_MIC | KI_SECURE, &k.replay, &[0; 32], &[], &ptk.kck));
        }
        s
    }
}

/// The PRF against Python's hmac/hashlib, RFC 3394's key-wrap vector, and a
/// whole 4-way + group handshake against an authenticator built here.
pub fn self_test() -> bool {
    let hex = |s: &str| -> Vec<u8> { (0..s.len() / 2).map(|i| u8::from_str_radix(&s[2 * i..2 * i + 2], 16).unwrap()).collect() };
    let pmk: [u8; 32] = hex("0dc0d6eb90555ed6419756b9a15ec3e3209b63df707dd508d14581f8982721af").try_into().unwrap();
    let aa = [0xa0, 0xa1, 0xa1, 0xa3, 0xa4, 0xa5];
    let spa = [0xb0, 0xb1, 0xb2, 0xb3, 0xb4, 0xb5];
    let an: [u8; 32] = core::array::from_fn(|i| 0xe0 + i as u8);
    let sn: [u8; 32] = core::array::from_fn(|i| 0xc0 + i as u8);
    let p = derive_ptk(&pmk, &aa, &spa, &an, &sn);
    let prf_ok = p.kck[..] == hex("e79498d36bd81b9b41819b48f3c97f96")[..]
        && p.kek[..] == hex("6e620972f3d263238df571d65fa2b8fa")[..]
        && p.tk[..] == hex("d503e8b5891f81c74422468fc2d4dd39")[..];
    let kek: [u8; 16] = core::array::from_fn(|i| i as u8);
    let plain = hex("00112233445566778899aabbccddeeff");
    let wrapped = hex("1fa68b0a8112b447aef34bd8fb5a7b829d3e862371d2cfe5");
    let wrap_ok = aes_wrap(&kek, &plain) == wrapped
        && aes_unwrap(&kek, &wrapped).as_deref() == Some(&plain[..])
        && aes_unwrap(&kek, &{
            let mut w = wrapped.clone();
            w[5] ^= 1;
            w
        })
        .is_none();

    // the handshake: we play the access point
    let mut sup = Supplicant::new(pmk, aa, spa, CIPHER_CCMP);
    let m1 = build_key(2, KI_VERSION_2 | KI_PAIRWISE | KI_ACK, &1u64.to_be_bytes(), &an, &[], &[0; 16]);
    let st = sup.on_eapol(&m1);
    let Some(m2) = st.reply else { return report(prf_ok, wrap_ok, "no message 2") };
    let Some(k2) = parse_key(&m2) else { return report(prf_ok, wrap_ok, "message 2 unparsable") };
    let ptk = derive_ptk(&pmk, &aa, &spa, &an, &k2.nonce);
    if !mic_ok(&ptk.kck, &m2) || k2.data != rsn_ie(CIPHER_CCMP) {
        return report(prf_ok, wrap_ok, "message 2 MIC or RSN element wrong");
    }
    let gtk: [u8; 16] = core::array::from_fn(|i| 0x50 + i as u8);
    let mut kde = alloc::vec![0xDD, 22, 0x00, 0x0F, 0xAC, 1, 1, 0];
    kde.extend_from_slice(&gtk);
    kde.extend_from_slice(&[0xDD, 0, 0, 0, 0, 0, 0, 0]); // pad to a multiple of 8
    let m3 = build_key(
        2,
        KI_VERSION_2 | KI_PAIRWISE | KI_INSTALL | KI_ACK | KI_MIC | KI_SECURE | KI_ENCRYPTED,
        &2u64.to_be_bytes(),
        &an,
        &aes_wrap(&ptk.kek, &kde),
        &ptk.kck,
    );
    // a forged message 3 (wrong key) must be refused
    let forged = build_key(2, KI_VERSION_2 | KI_PAIRWISE | KI_INSTALL | KI_ACK | KI_MIC | KI_SECURE, &2u64.to_be_bytes(), &an, &[], &[7; 16]);
    let refused = sup.on_eapol(&forged).error.is_some();
    let st = sup.on_eapol(&m3);
    let four_ok = st.done
        && st.ptk == Some(ptk.tk)
        && st.gtk.as_ref().map(|(i, k)| (*i, &k[..])) == Some((1, &gtk[..]))
        && st.reply.as_ref().is_some_and(|m4| mic_ok(&ptk.kck, m4) && parse_key(m4).is_some_and(|k| k.info & KI_SECURE != 0));
    // group rekey
    let gtk2: [u8; 16] = [0x99; 16];
    let mut kde = alloc::vec![0xDD, 22, 0x00, 0x0F, 0xAC, 1, 2, 0];
    kde.extend_from_slice(&gtk2);
    kde.extend_from_slice(&[0xDD, 0, 0, 0, 0, 0, 0, 0]);
    let g1 = build_key(2, KI_VERSION_2 | KI_ACK | KI_MIC | KI_SECURE | KI_ENCRYPTED, &3u64.to_be_bytes(), &[0; 32], &aes_wrap(&ptk.kek, &kde), &ptk.kck);
    let st = sup.on_eapol(&g1);
    let group_ok = st.gtk.as_ref().map(|(i, k)| (*i, &k[..])) == Some((2, &gtk2[..])) && st.reply.is_some();
    // a replayed message is ignored
    let replay_ok = sup.on_eapol(&g1).reply.is_none();
    // AKM 8 (SAE): RFC 4493 CMAC, the KDF-SHA256 PTK (checked against
    // Python's hmac), and a 4-way handshake with version 0 + an IGTK KDE
    let k4493: [u8; 16] = hex("2b7e151628aed2a6abf7158809cf4f3c").try_into().unwrap();
    let cmac_ok = aes_cmac(&k4493, &[]) [..] == hex("bb1d6929e95937287fa37d129b756746")[..]
        && aes_cmac(&k4493, &hex("6bc1bee22e409f96e93d7e117393172a"))[..] == hex("070a16b46b4d4144f79bdd9dd04a287c")[..]
        && aes_cmac(&k4493, &hex("6bc1bee22e409f96e93d7e117393172aae2d8a571e03ac9c9eb76fac45af8e5130c81c46a35ce411"))[..] == hex("dfa66747de9ae63030ca32611497c827")[..];
    let p2 = derive_ptk_sha256(&pmk, &aa, &spa, &an, &sn);
    let sha256_ok = p2.kck[..] == hex("3c44f9489459f98a8a43f4302959f054")[..]
        && p2.kek[..] == hex("71687a3c8ab375588cf660a02e239f4c")[..]
        && p2.tk[..] == hex("641cb9823e053cc85d116c5fefb210d0")[..];
    let sae_ok = (|| -> Option<bool> {
        let ie = rsn_ie_for(CIPHER_CCMP, AKM_SAE, true);
        let mut sup = Supplicant::new_akm(pmk, aa, spa, CIPHER_CCMP, AKM_SAE, ie.clone());
        let m1 = build_key_akm(AKM_SAE, 2, KI_PAIRWISE | KI_ACK, &1u64.to_be_bytes(), &an, &[], &[0; 16]);
        let m2 = sup.on_eapol(&m1).reply?;
        let k2 = parse_key(&m2)?;
        let ptk = derive_ptk_sha256(&pmk, &aa, &spa, &an, &k2.nonce);
        if !mic_ok_akm(AKM_SAE, &ptk.kck, &m2) || k2.data != &ie[..] || k2.info & 7 != 0 {
            return Some(false);
        }
        let gtk: [u8; 16] = [0x31; 16];
        let igtk: [u8; 16] = [0x42; 16];
        let mut kde = alloc::vec![0xDD, 22, 0x00, 0x0F, 0xAC, 1, 1, 0];
        kde.extend_from_slice(&gtk);
        kde.extend_from_slice(&[0xDD, 28, 0x00, 0x0F, 0xAC, 9, 4, 0, 1, 0, 0, 0, 0, 0]);
        kde.extend_from_slice(&igtk);
        while kde.len() % 8 != 0 {
            kde.push(if kde.len() % 8 == 2 { 0xDD } else { 0 });
        }
        let m3 = build_key_akm(AKM_SAE, 2, KI_PAIRWISE | KI_INSTALL | KI_ACK | KI_MIC | KI_SECURE | KI_ENCRYPTED, &2u64.to_be_bytes(), &an, &aes_wrap(&ptk.kek, &kde), &ptk.kck);
        // a PSK-style (HMAC-SHA1) message 3 must not pass on an SAE association
        let wrong = build_key(2, KI_VERSION_2 | KI_PAIRWISE | KI_INSTALL | KI_ACK | KI_MIC | KI_SECURE, &2u64.to_be_bytes(), &an, &[], &ptk.kck);
        let refused = sup.on_eapol(&wrong).reply.is_none();
        let st = sup.on_eapol(&m3);
        Some(refused
            && st.done
            && st.ptk == Some(ptk.tk)
            && st.gtk.as_ref().map(|(i, k)| (*i, &k[..])) == Some((1, &gtk[..]))
            && st.igtk.as_ref().map(|(i, n, k)| (*i, n[0], &k[..])) == Some((4, 1, &igtk[..]))
            && st.reply.as_ref().is_some_and(|m4| mic_ok_akm(AKM_SAE, &ptk.kck, m4)))
    })() == Some(true);
    let tkip = crate::tkip::self_test();
    if let Err(e) = &tkip {
        crate::println!("[wpa] TKIP: {}", e);
    }
    let tkip_ok = tkip.is_ok();
    let all = prf_ok && wrap_ok && refused && four_ok && group_ok && replay_ok && cmac_ok && sha256_ok && sae_ok && tkip_ok;
    if all {
        crate::println!("[kernel] MILESTONE: WPA2 OK (PTK PRF, AES key wrap, 4-way + group handshake, forged/replayed refused; AKM 8: CMAC, KDF-SHA256 PTK, IGTK; TKIP Michael + phase 1)");
    } else {
        crate::println!(
            "[wpa] self-test FAILED: prf {} wrap {} forged-refused {} 4-way {} group {} replay {} cmac {} ptk-sha256 {} sae-4way {} tkip {}",
            prf_ok, wrap_ok, refused, four_ok, group_ok, replay_ok, cmac_ok, sha256_ok, sae_ok, tkip_ok
        );
    }
    all
}

fn report(prf: bool, wrap: bool, what: &str) -> bool {
    crate::println!("[wpa] self-test FAILED: prf {} wrap {}: {}", prf, wrap, what);
    false
}
