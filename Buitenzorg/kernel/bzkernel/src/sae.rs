//! WPA3-Personal: SAE (Simultaneous Authentication of Equals, IEEE Std
//! 802.11-2020 12.4) on group 19 (NIST P-256), the way hostapd's
//! `src/common/sae.c` does it.
//!
//! * **PWE.** Hunting-and-pecking (`pwe_hnp`): pwd-seed = HMAC-SHA256(MAX(a, b)
//!   || MIN(a, b), password || counter), pwd-value = KDF-256(pwd-seed, "SAE
//!   Hunting and Pecking", p), the first value below p whose x^3 - 3x + b is a
//!   square; y takes pwd-seed's parity. Always at least 40 rounds, like
//!   hostapd. Hash-to-element (`pt` + `pwe_from_pt`): pwd-seed =
//!   HKDF-Extract(ssid, password [|| identifier]), u1 / u2 from HKDF-Expand
//!   ("SAE Hash to Element u1 P1" / "u2 P2", 48 bytes) mod p, PT = SSWU(u1) +
//!   SSWU(u2) (simplified SWU, Z = -10), PWE = (H(0^32, MAX || MIN) mod (q-1)
//!   + 1) * PT.
//! * **Commit.** scalar = (rand + mask) mod q, element = -(mask * PWE).
//! * **Keys.** K = rand * (peer-scalar * PWE + PEER-ELEMENT), k = K.x,
//!   keyseed = HMAC-SHA256(0^32, k), KCK || PMK = KDF-512(keyseed, "SAE KCK
//!   and PMK", (scalar + peer-scalar) mod q), PMKID = the first 16 bytes of
//!   that sum.
//! * **Confirm.** HMAC-SHA256(KCK, send-confirm || scalar || element ||
//!   peer-scalar || peer-element).
//!
//! Field arithmetic is `p256::FieldElement`, points `ProjectivePoint`;
//! everything is integer code (the kernel is soft-float). Not constant time:
//! the hunting loop always runs its 40 rounds, but the field and point code
//! makes no timing promises beyond what the p256 crate gives.
//! `self_test` checks IEEE 802.11-2020 Annex J.10 (as hostapd's
//! `sae_tests`): the commit for a fixed rand / mask, KCK, PMK and PMKID from
//! the peer's commit, and the H2E PT -> PWE with a password identifier.

use alloc::vec::Vec;
use hmac::{Hmac, Mac};
use p256::elliptic_curve::bigint::{Encoding, NonZero, U256, U512};
use p256::elliptic_curve::group::Group;
use p256::elliptic_curve::sec1::{FromEncodedPoint, ToEncodedPoint};
use p256::elliptic_curve::PrimeField;
use p256::{AffinePoint, EncodedPoint, FieldBytes, FieldElement, ProjectivePoint, Scalar};
use sha2::Sha256;

type HmacSha256 = Hmac<Sha256>;

/// The finite cyclic group SAE uses here (IANA 19 = 256-bit random ECP).
pub const GROUP: u16 = 19;
/// Status code 126: SAE hash-to-element ("SAE_HASH_TO_ELEMENT") in the
/// authentication frame of an H2E commit.
pub const STATUS_H2E: u16 = 126;
/// Status code 76: the AP wants an anti-clogging token.
pub const STATUS_TOKEN: u16 = 76;

const P_HEX: &str = "ffffffff00000001000000000000000000000000ffffffffffffffffffffffff";
const Q_HEX: &str = "ffffffff00000000ffffffffffffffffbce6faada7179e84f3b9cac2fc632551";

fn hmac256(key: &[u8], parts: &[&[u8]]) -> [u8; 32] {
    let mut m = <HmacSha256 as Mac>::new_from_slice(key).expect("any key length");
    for p in parts {
        m.update(p);
    }
    m.finalize().into_bytes().into()
}

/// IEEE 802.11 KDF-Hash-Length with SHA-256 (12.7.1.6.2): blocks of
/// HMAC(key, i (LE16) || label || context || length in bits (LE16)).
pub fn kdf256(key: &[u8], label: &str, context: &[u8], bits: usize) -> Vec<u8> {
    let bytes = (bits + 7) / 8;
    let mut out = Vec::with_capacity(bytes + 32);
    let len = (bits as u16).to_le_bytes();
    let mut i: u16 = 1;
    while out.len() < bytes {
        out.extend_from_slice(&hmac256(key, &[&i.to_le_bytes(), label.as_bytes(), context, &len]));
        i += 1;
    }
    out.truncate(bytes);
    if bits % 8 != 0 {
        let last = out.len() - 1;
        out[last] &= 0xFFu8 << (8 - bits % 8);
    }
    out
}

/// RFC 5869 HKDF-Expand with SHA-256.
fn hkdf_expand(prk: &[u8], info: &str, len: usize) -> Vec<u8> {
    let mut out = Vec::with_capacity(len + 32);
    let mut t: Vec<u8> = Vec::new();
    let mut i: u8 = 1;
    while out.len() < len {
        let block = hmac256(prk, &[&t, info.as_bytes(), &[i]]);
        t = block.to_vec();
        out.extend_from_slice(&block);
        i += 1;
    }
    out.truncate(len);
    out
}

fn max_min(a: &[u8; 6], b: &[u8; 6]) -> [u8; 12] {
    let (hi, lo) = if a > b { (a, b) } else { (b, a) };
    let mut k = [0u8; 12];
    k[..6].copy_from_slice(hi);
    k[6..].copy_from_slice(lo);
    k
}

fn fe(b: &[u8]) -> Option<FieldElement> {
    let mut fb = FieldBytes::default();
    fb.copy_from_slice(b);
    Option::from(FieldElement::from_bytes(&fb))
}

fn curve_b() -> FieldElement {
    fe(&hex("5ac635d8aa3a93e7b3ebbd55769886bc651d06b0cc53b0f63bce3c3e27d2604b")).expect("b < p")
}

/// y^2 = x^3 - 3x + b
fn y_squared(x: &FieldElement) -> FieldElement {
    let three = FieldElement::from_u64(3);
    x.square() * x - three * x + curve_b()
}

fn point(x: &FieldElement, y: &FieldElement) -> Option<ProjectivePoint> {
    let ep = EncodedPoint::from_affine_coordinates(&x.to_bytes(), &y.to_bytes(), false);
    let a: Option<AffinePoint> = Option::from(AffinePoint::from_encoded_point(&ep));
    a.map(ProjectivePoint::from)
}

/// x || y of a point (64 bytes); None for the identity.
pub fn point_bytes(p: &ProjectivePoint) -> Option<[u8; 64]> {
    if bool::from(p.is_identity()) {
        return None;
    }
    let ep = p.to_affine().to_encoded_point(false);
    let mut out = [0u8; 64];
    out[..32].copy_from_slice(ep.x()?);
    out[32..].copy_from_slice(ep.y()?);
    Some(out)
}

fn point_from_bytes(b: &[u8]) -> Option<ProjectivePoint> {
    if b.len() != 64 {
        return None;
    }
    point(&fe(&b[..32])?, &fe(&b[32..])?)
}

fn scalar(b: &[u8]) -> Option<Scalar> {
    let mut fb = FieldBytes::default();
    fb.copy_from_slice(b);
    Option::from(Scalar::from_repr(fb))
}

/// A big-endian number of any length below 2^512, reduced modulo `m`.
fn reduce(b: &[u8], m: &U256) -> U256 {
    let mut wide = [0u8; 64];
    wide[64 - b.len()..].copy_from_slice(b);
    let v = U512::from_be_bytes(wide);
    let mut mw = [0u8; 64];
    mw[32..].copy_from_slice(&m.to_be_bytes());
    let modulus = NonZero::new(U512::from_be_bytes(mw)).unwrap();
    let r = v.rem(&modulus).to_be_bytes();
    U256::from_be_slice(&r[32..])
}

/// Hunting-and-pecking PWE.
pub fn pwe_hnp(addr1: &[u8; 6], addr2: &[u8; 6], password: &[u8]) -> Option<ProjectivePoint> {
    let key = max_min(addr1, addr2);
    let p = U256::from_be_hex(P_HEX).to_be_bytes();
    let mut found: Option<(FieldElement, bool)> = None;
    let mut counter: u8 = 1;
    while counter <= 40 || found.is_none() {
        if counter > 200 {
            return None;
        }
        let seed = hmac256(&key, &[password, &[counter]]);
        let value = kdf256(&seed, "SAE Hunting and Pecking", &p, 256);
        if found.is_none() && value[..] < p[..] {
            if let Some(x) = fe(&value) {
                if bool::from(y_squared(&x).sqrt().is_some()) {
                    found = Some((x, seed[31] & 1 == 1));
                }
            }
        }
        counter += 1;
    }
    let (x, odd) = found?;
    let mut y: FieldElement = Option::from(y_squared(&x).sqrt())?;
    if bool::from(y.is_odd()) != odd {
        y = -y;
    }
    point(&x, &y)
}

/// Simplified SWU for P-256 with Z = -10 (RFC 9380 6.6.2, hostapd `sswu`).
fn sswu(u: &FieldElement) -> Option<ProjectivePoint> {
    let a = -FieldElement::from_u64(3);
    let b = curve_b();
    let z = -FieldElement::from_u64(10);
    let u2 = u.square();
    let t1 = z * u2;
    let m = t1.square() + t1; // z^2 u^4 + z u^2
    let x1 = if bool::from(m.is_zero()) {
        b * Option::<FieldElement>::from((z * a).invert())? // b / (z a)
    } else {
        let t: FieldElement = Option::from(m.invert())?;
        (-b) * Option::<FieldElement>::from(a.invert())? * (FieldElement::ONE + t)
    };
    let gx1 = x1.square() * x1 + a * x1 + b;
    let x2 = t1 * x1;
    let gx2 = x2.square() * x2 + a * x2 + b;
    let (x, v) = if bool::from(gx1.sqrt().is_some()) { (x1, gx1) } else { (x2, gx2) };
    let mut y: FieldElement = Option::from(v.sqrt())?;
    if bool::from(y.is_odd()) != bool::from(u.is_odd()) {
        y = -y;
    }
    point(&x, &y)
}

/// The password element's base PT (hash-to-element), independent of the
/// two addresses, so it can be computed once per network.
pub fn pt(ssid: &[u8], password: &[u8], identifier: Option<&[u8]>) -> Option<ProjectivePoint> {
    let seed = match identifier {
        Some(id) => hmac256(ssid, &[password, id]),
        None => hmac256(ssid, &[password]),
    };
    let p = U256::from_be_hex(P_HEX);
    let mut sum = ProjectivePoint::IDENTITY;
    for info in ["SAE Hash to Element u1 P1", "SAE Hash to Element u2 P2"] {
        let value = hkdf_expand(&seed, info, 48); // olen(p) + ceil(olen(p) / 2)
        let u = fe(&reduce(&value, &p).to_be_bytes())?;
        sum += sswu(&u)?;
    }
    Some(sum)
}

/// PWE from PT for one pair of addresses.
pub fn pwe_from_pt(pt: &ProjectivePoint, addr1: &[u8; 6], addr2: &[u8; 6]) -> Option<ProjectivePoint> {
    let h = hmac256(&[0u8; 32], &[&max_min(addr1, addr2)]);
    let q1 = U256::from_be_hex(Q_HEX).wrapping_sub(&U256::ONE);
    let val = reduce(&h, &q1).wrapping_add(&U256::ONE);
    let s = scalar(&val.to_be_bytes())?;
    let pwe = *pt * s;
    if bool::from(pwe.is_identity()) { None } else { Some(pwe) }
}

/// One side of an SAE exchange.
pub struct Sae {
    pwe: ProjectivePoint,
    rand: Scalar,
    pub scalar: Scalar,
    pub element: ProjectivePoint,
    /// hash-to-element (status 126) rather than hunting-and-pecking
    pub h2e: bool,
    peer_scalar: Option<Scalar>,
    peer_element: Option<ProjectivePoint>,
    pub kck: [u8; 32],
    pub pmk: [u8; 32],
    pub pmkid: [u8; 16],
    send_confirm: u16,
}

fn random_scalar() -> Scalar {
    loop {
        let mut b = [0u8; 32];
        crate::rng::fill(&mut b);
        if let Some(s) = scalar(&b) {
            if s != Scalar::ZERO && s != Scalar::ONE {
                return s;
            }
        }
    }
}

impl Sae {
    /// A commit from fixed rand / mask (the test vectors); `None` if the
    /// scalar comes out below 2.
    pub fn with(pwe: ProjectivePoint, h2e: bool, rand: Scalar, mask: Scalar) -> Option<Sae> {
        let s = rand + mask;
        if s == Scalar::ZERO || s == Scalar::ONE {
            return None;
        }
        Some(Sae {
            pwe,
            rand,
            scalar: s,
            element: -(pwe * mask),
            h2e,
            peer_scalar: None,
            peer_element: None,
            kck: [0; 32],
            pmk: [0; 32],
            pmkid: [0; 16],
            send_confirm: 0,
        })
    }

    /// A commit with fresh random rand and mask (`dragonfly_generate_scalar`).
    pub fn new(pwe: ProjectivePoint, h2e: bool) -> Sae {
        loop {
            if let Some(s) = Sae::with(pwe, h2e, random_scalar(), random_scalar()) {
                return s;
            }
        }
    }

    /// The commit authentication body (after algorithm / sequence /
    /// status): group, [token], scalar, element, [H2E token container].
    pub fn commit(&self, token: Option<&[u8]>) -> Vec<u8> {
        let mut b = Vec::with_capacity(2 + 96 + 8);
        b.extend_from_slice(&GROUP.to_le_bytes());
        if let (Some(t), false) = (token, self.h2e) {
            b.extend_from_slice(t);
        }
        b.extend_from_slice(&self.scalar.to_repr());
        b.extend_from_slice(&point_bytes(&self.element).unwrap_or([0; 64]));
        if let (Some(t), true) = (token, self.h2e) {
            b.push(255); // element ID extension
            b.push(1 + t.len() as u8);
            b.push(93); // anti-clogging token container
            b.extend_from_slice(t);
        }
        b
    }

    /// Takes the peer's commit body and derives KCK / PMK / PMKID.
    pub fn peer_commit(&mut self, body: &[u8]) -> Result<(), &'static str> {
        if body.len() < 2 + 96 {
            return Err("SAE commit too short");
        }
        if u16::from_le_bytes([body[0], body[1]]) != GROUP {
            return Err("SAE group not supported (only 19)");
        }
        let ps = scalar(&body[2..34]).ok_or("SAE peer scalar out of range")?;
        if ps == Scalar::ZERO || ps == Scalar::ONE {
            return Err("SAE peer scalar out of range");
        }
        let pe = point_from_bytes(&body[34..98]).ok_or("SAE peer element not on the curve")?;
        if ps == self.scalar && pe == self.element {
            return Err("SAE reflection attack");
        }
        let k = (self.pwe * ps + pe) * self.rand;
        let kx = point_bytes(&k).ok_or("SAE K is the point at infinity")?;
        let keyseed = hmac256(&[0u8; 32], &[&kx[..32]]);
        let sum = (self.scalar + ps).to_repr();
        let keys = kdf256(&keyseed, "SAE KCK and PMK", &sum, 512);
        self.kck.copy_from_slice(&keys[..32]);
        self.pmk.copy_from_slice(&keys[32..64]);
        self.pmkid.copy_from_slice(&sum[..16]);
        self.peer_scalar = Some(ps);
        self.peer_element = Some(pe);
        Ok(())
    }

    fn cn(&self, sc: &[u8; 2], s1: &Scalar, e1: &ProjectivePoint, s2: &Scalar, e2: &ProjectivePoint) -> [u8; 32] {
        let e1b = point_bytes(e1).unwrap_or([0; 64]);
        let e2b = point_bytes(e2).unwrap_or([0; 64]);
        hmac256(&self.kck, &[sc, &s1.to_repr(), &e1b, &s2.to_repr(), &e2b])
    }

    /// The confirm authentication body (send-confirm + 32-byte confirm).
    pub fn confirm(&mut self) -> Vec<u8> {
        if self.send_confirm < 0xFFFF {
            self.send_confirm += 1;
        }
        let sc = self.send_confirm.to_le_bytes();
        let (ps, pe) = (self.peer_scalar.unwrap_or(Scalar::ZERO), self.peer_element.unwrap_or(ProjectivePoint::IDENTITY));
        let c = self.cn(&sc, &self.scalar, &self.element, &ps, &pe);
        let mut b = sc.to_vec();
        b.extend_from_slice(&c);
        b
    }

    /// Checks the peer's confirm body.
    pub fn check_confirm(&self, body: &[u8]) -> bool {
        let (Some(ps), Some(pe)) = (self.peer_scalar, self.peer_element) else { return false };
        if body.len() < 34 {
            return false;
        }
        let v = self.cn(&[body[0], body[1]], &ps, &pe, &self.scalar, &self.element);
        // compare without an early exit
        v.iter().zip(&body[2..34]).fold(0u8, |a, (x, y)| a | (x ^ y)) == 0
    }
}

fn hex(s: &str) -> Vec<u8> {
    (0..s.len() / 2).map(|i| u8::from_str_radix(&s[2 * i..2 * i + 2], 16).unwrap()).collect()
}

/// IEEE 802.11-2020 Annex J.10 (hostapd `sae_tests`) plus a full exchange
/// between two instances and a wrong password.
pub fn self_test() -> bool {
    let addr1 = [0x4d, 0x3f, 0x2f, 0xff, 0xe3, 0x87];
    let addr2 = [0xa5, 0xd8, 0xaa, 0x95, 0x8e, 0x3c];
    let pw = b"mekmitasdigoat";
    let rand = scalar(&hex("992465fd3daa3c60aa6565b7f62a2a7f2e12dd12f198faf4fbed89d7ff1ace94"));
    let mask = scalar(&hex("9507a90f777a044d6a0830b91ea3d5dd70bece44e1acffb86983b5e1bf9fb322"));
    let local_commit = hex(concat!(
        "13002e2c0f0db52440ad146d967114ce005ce1eab0aa2c2e5c2871b774f6c2575c65d5ad9e00829707aa36ba8b859738",
        "fc961d08243505f47c035376d7ac4bc8d7b95083bf43827d0fc31ed778dd3671fd21a46d1091d64b6f9a1e1272621325dbe1"
    ));
    let peer_commit = hex(concat!(
        "1300591b96f3397fb945100848e7b550543b6720d88337ee93fc49fd6df7e08b5223e71b9bb048d3873f20556953a96c",
        "91536fd8ee6ca9b4a68a148b056a909be03e83ae208f60f8ef5537858074db06687032399862999b511e0a1552a5fea317c2"
    ));
    let kck = hex("1e733f6d9bd53256287304338831b09a39406d121017073a5c30db36f36cb81a");
    let pmk = hex("4e4dfab1a2dd8ac1a91790f953faaa452ae5c6873ab75b63605ba663f8a7fe59");
    let pmkid = hex("8747a600eea3f9f22475df58ca1e5498");

    let mut hnp = false;
    let mut keys = false;
    if let (Some(pwe), Some(rand), Some(mask)) = (pwe_hnp(&addr1, &addr2, pw), rand, mask) {
        if let Some(mut sae) = Sae::with(pwe, false, rand, mask) {
            hnp = sae.commit(None) == local_commit;
            keys = sae.peer_commit(&peer_commit).is_ok() && sae.kck[..] == kck[..] && sae.pmk[..] == pmk[..] && sae.pmkid[..] == pmkid[..];
        }
    }
    // hash-to-element with a password identifier
    let a1b = [0x00, 0x09, 0x5b, 0x66, 0xec, 0x1e];
    let a2b = [0x00, 0x0b, 0x6b, 0xd9, 0x02, 0x46];
    let want = hex(concat!(
        "c93049b9e64000f848201649e999f2b5c22dea69b5632c9df4d633b8aa1f6c1e",
        "73634e94b53d82e7383a8d258199d9dc1a5ee8269d060382ccbf33e614ff59a0"
    ));
    let h2e = pt(b"byteme", pw, Some(b"psk4internet"))
        .and_then(|t| pwe_from_pt(&t, &a1b, &a2b))
        .and_then(|p| point_bytes(&p))
        .is_some_and(|b| b[..] == want[..]);
    // two parties, random scalars: same PMK, confirms verify; a wrong password does not
    let sta = [2, 0, 0, 0, 0, 1];
    let ap = [2, 0, 0, 0, 0, 2];
    let exchange = |pw_a: &[u8], pw_b: &[u8], h2e: bool| -> Option<bool> {
        let (pa, pb) = if h2e {
            (pwe_from_pt(&pt(b"Kebun", pw_a, None)?, &sta, &ap)?, pwe_from_pt(&pt(b"Kebun", pw_b, None)?, &ap, &sta)?)
        } else {
            (pwe_hnp(&sta, &ap, pw_a)?, pwe_hnp(&ap, &sta, pw_b)?)
        };
        let (mut a, mut b) = (Sae::new(pa, h2e), Sae::new(pb, h2e));
        let (ca, cb) = (a.commit(None), b.commit(None));
        a.peer_commit(&cb).ok()?;
        b.peer_commit(&ca).ok()?;
        let (fa, fb) = (a.confirm(), b.confirm());
        Some(a.check_confirm(&fb) && b.check_confirm(&fa) && a.pmk == b.pmk && a.pmkid == b.pmkid)
    };
    let pair = exchange(b"rahasia kebun", b"rahasia kebun", false) == Some(true) && exchange(b"rahasia kebun", b"rahasia kebun", true) == Some(true);
    let wrong = exchange(b"rahasia kebun", b"salah", false) == Some(false);
    let all = hnp && keys && h2e && pair && wrong;
    if all {
        crate::println!("[kernel] MILESTONE: WPA3 SAE OK (IEEE 802.11-2020 J.10: hunting-and-pecking commit, KCK/PMK/PMKID, hash-to-element PWE; STA-AP exchange, wrong password refused)");
    } else {
        crate::println!("[sae] self-test FAILED: commit {} keys {} h2e {} exchange {} wrong-password {}", hnp, keys, h2e, pair, wrong);
    }
    all
}
