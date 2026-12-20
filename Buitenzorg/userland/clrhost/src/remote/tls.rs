//! TLS for RDP: rustls (no std, unbuffered API) over the kernel's TCP.
//!
//! The server's certificate is a self-signed ECDSA P-256 one made on the
//! first start and kept in the secret vault (`remote/rdp-tls` = key hex `:`
//! certificate hex), so a client sees the same fingerprint every time. The
//! self-test's client accepts any certificate (it tests the protocol, not the
//! trust).

use alloc::string::String;
use alloc::sync::Arc;
use alloc::vec::Vec;

use p256::ecdsa::{signature::Signer, Signature, SigningKey};
use rustls::client::UnbufferedClientConnection;
use rustls::pki_types::{CertificateDer, PrivateKeyDer, PrivatePkcs8KeyDer, ServerName, UnixTime};
use rustls::server::UnbufferedServerConnection;
use rustls::unbuffered::{ConnectionState, EncodeError, EncryptError};

use super::Conn;

const SECRET: &str = "remote/rdp-tls";

#[derive(Debug)]
struct Clock;
impl rustls::time_provider::TimeProvider for Clock {
    fn current_time(&self) -> Option<UnixTime> {
        let ms = crate::sys::unix_millis();
        (ms > 0).then(|| UnixTime::since_unix_epoch(core::time::Duration::from_millis(ms as u64)))
    }
}

fn hex(b: &[u8]) -> String {
    b.iter().map(|x| alloc::format!("{:02x}", x)).collect()
}

fn unhex(s: &str) -> Option<Vec<u8>> {
    if s.len() % 2 != 0 {
        return None;
    }
    (0..s.len()).step_by(2).map(|i| u8::from_str_radix(&s[i..i + 2], 16).ok()).collect()
}

// --- DER ------------------------------------------------------------------------

fn der(tag: u8, body: &[u8]) -> Vec<u8> {
    let mut out = alloc::vec![tag];
    let n = body.len();
    if n < 0x80 {
        out.push(n as u8);
    } else if n < 0x100 {
        out.extend_from_slice(&[0x81, n as u8]);
    } else {
        out.extend_from_slice(&[0x82, (n >> 8) as u8, n as u8]);
    }
    out.extend_from_slice(body);
    out
}

fn seq(parts: &[&[u8]]) -> Vec<u8> {
    der(0x30, &parts.concat())
}

const OID_EC_PUBLIC_KEY: &[u8] = &[0x06, 0x07, 0x2a, 0x86, 0x48, 0xce, 0x3d, 0x02, 0x01];
const OID_P256: &[u8] = &[0x06, 0x08, 0x2a, 0x86, 0x48, 0xce, 0x3d, 0x03, 0x01, 0x07];
const OID_ECDSA_SHA256: &[u8] = &[0x06, 0x08, 0x2a, 0x86, 0x48, 0xce, 0x3d, 0x04, 0x03, 0x02];

/// PKCS #8 of a P-256 private key.
fn pkcs8(scalar: &[u8]) -> Vec<u8> {
    let ec = seq(&[&[0x02, 0x01, 0x01], &der(0x04, scalar)]);
    seq(&[&[0x02, 0x01, 0x00], &seq(&[OID_EC_PUBLIC_KEY, OID_P256]), &der(0x04, &ec)])
}

/// A self-signed certificate for `key`, "CN=Buitenzorg OS", valid 2025-2049.
fn certificate(key: &SigningKey) -> Vec<u8> {
    let mut serial = [0u8; 8];
    super::random(&mut serial);
    serial[0] &= 0x7F;
    serial[0] |= 0x40;
    let name = seq(&[&der(0x31, &seq(&[&[0x06, 0x03, 0x55, 0x04, 0x03], &der(0x0C, b"Buitenzorg OS")]))]);
    let validity = seq(&[&der(0x17, b"250101000000Z"), &der(0x17, b"491231235959Z")]);
    let point = key.verifying_key().to_encoded_point(false);
    let mut bits = alloc::vec![0u8];
    bits.extend_from_slice(point.as_bytes());
    let spki = seq(&[&seq(&[OID_EC_PUBLIC_KEY, OID_P256]), &der(0x03, &bits)]);
    let alg = seq(&[OID_ECDSA_SHA256]);
    // extensions: basicConstraints CA:false, extendedKeyUsage serverAuth
    let bc = seq(&[&[0x06, 0x03, 0x55, 0x1d, 0x13], &der(0x04, &seq(&[]))]);
    let eku = seq(&[&[0x06, 0x03, 0x55, 0x1d, 0x25], &der(0x04, &seq(&[&[0x06, 0x08, 0x2b, 0x06, 0x01, 0x05, 0x05, 0x07, 0x03, 0x01]]))]);
    let exts = der(0xA3, &seq(&[&bc, &eku]));
    let tbs = seq(&[&der(0xA0, &[0x02, 0x01, 0x02]), &der(0x02, &serial), &alg, &name, &validity, &name, &spki, &exts]);
    let sig: Signature = key.sign(&tbs);
    let sig_der = sig.to_der();
    let mut sbits = alloc::vec![0u8];
    sbits.extend_from_slice(sig_der.as_bytes());
    seq(&[&tbs, &alg, &der(0x03, &sbits)])
}

/// The key and certificate (made and stored on the first start).
fn identity() -> Option<(Vec<u8>, Vec<u8>)> {
    if let Some(v) = super::secret(SECRET) {
        if let Some((k, c)) = v.split_once(':') {
            if let (Some(k), Some(c)) = (unhex(k), unhex(c)) {
                return Some((k, c));
            }
        }
    }
    let key = loop {
        let mut b = [0u8; 32];
        super::random(&mut b);
        if let Ok(k) = SigningKey::from_slice(&b) {
            break k;
        }
    };
    let scalar = key.to_bytes();
    let cert = certificate(&key);
    let k = pkcs8(&scalar);
    if !super::set_secret(SECRET, &alloc::format!("{}:{}", hex(&k), hex(&cert))) {
        crate::sys::print("[remote] RDP: the certificate could not be stored (a new one next time)\n");
    }
    Some((k, cert))
}

pub fn server_config() -> Option<Arc<rustls::ServerConfig>> {
    let (key, cert) = identity()?;
    let c = rustls::ServerConfig::builder_with_details(Arc::new(rustls_rustcrypto::provider()), Arc::new(Clock))
        .with_safe_default_protocol_versions()
        .ok()?
        .with_no_client_auth()
        .with_single_cert(alloc::vec![CertificateDer::from(cert)], PrivateKeyDer::Pkcs8(PrivatePkcs8KeyDer::from(key)));
    match c {
        Ok(c) => Some(Arc::new(c)),
        Err(e) => {
            crate::sys::print(&alloc::format!("[remote] RDP: TLS setup failed: {}\n", e));
            None
        }
    }
}

/// Fingerprint (SHA-256 of the certificate), to compare with what a client shows.
pub fn fingerprint() -> String {
    use sha2::Digest;
    identity().map(|(_, c)| hex(&sha2::Sha256::digest(&c)[..8])).unwrap_or_default()
}

#[derive(Debug)]
struct AnyCert;
impl rustls::client::danger::ServerCertVerifier for AnyCert {
    fn verify_server_cert(
        &self,
        _: &CertificateDer<'_>,
        _: &[CertificateDer<'_>],
        _: &ServerName<'_>,
        _: &[u8],
        _: UnixTime,
    ) -> Result<rustls::client::danger::ServerCertVerified, rustls::Error> {
        Ok(rustls::client::danger::ServerCertVerified::assertion())
    }
    fn verify_tls12_signature(
        &self,
        m: &[u8],
        c: &CertificateDer<'_>,
        d: &rustls::DigitallySignedStruct,
    ) -> Result<rustls::client::danger::HandshakeSignatureValid, rustls::Error> {
        rustls::crypto::verify_tls12_signature(m, c, d, &rustls_rustcrypto::provider().signature_verification_algorithms)
    }
    fn verify_tls13_signature(
        &self,
        m: &[u8],
        c: &CertificateDer<'_>,
        d: &rustls::DigitallySignedStruct,
    ) -> Result<rustls::client::danger::HandshakeSignatureValid, rustls::Error> {
        rustls::crypto::verify_tls13_signature(m, c, d, &rustls_rustcrypto::provider().signature_verification_algorithms)
    }
    fn supported_verify_schemes(&self) -> Vec<rustls::SignatureScheme> {
        rustls_rustcrypto::provider().signature_verification_algorithms.supported_schemes()
    }
}

// --- one TLS stream ---------------------------------------------------------------

enum Side {
    Server(UnbufferedServerConnection),
    Client(UnbufferedClientConnection),
}

struct St {
    incoming: Vec<u8>,
    plain_out: Vec<u8>,
    open: bool,
    failed: Option<String>,
}

pub struct Tls {
    side: Side,
    st: St,
}

macro_rules! drive {
    ($conn:expr, $t:expr, $tcp:expr, $plain_in:expr) => {{
        let mut rounds = 0;
        loop {
            rounds += 1;
            if rounds > 128 {
                break;
            }
            let status = $conn.process_tls_records(&mut $t.incoming);
            let mut discard = status.discard;
            let mut stop = false;
            match status.state {
                Err(e) => {
                    $t.failed = Some(alloc::format!("{}", e));
                    $t.incoming.drain(..discard.min($t.incoming.len()));
                    break;
                }
                Ok(ConnectionState::ReadTraffic(mut r)) => {
                    while let Some(rec) = r.next_record() {
                        match rec {
                            Ok(rec) => {
                                discard += rec.discard;
                                $plain_in.extend_from_slice(rec.payload);
                            }
                            Err(_) => break,
                        }
                    }
                }
                Ok(ConnectionState::EncodeTlsData(mut e)) => {
                    let mut out = alloc::vec![0u8; 4096];
                    loop {
                        match e.encode(&mut out) {
                            Ok(n) => {
                                $tcp.out.extend_from_slice(&out[..n]);
                                break;
                            }
                            Err(EncodeError::InsufficientSize(s)) => out.resize(s.required_size, 0),
                            Err(_) => break,
                        }
                    }
                }
                Ok(ConnectionState::TransmitTlsData(t)) => {
                    $tcp.flush();
                    t.done();
                }
                Ok(ConnectionState::BlockedHandshake) => stop = true,
                Ok(ConnectionState::WriteTraffic(mut w)) => {
                    $t.open = true;
                    if !$t.plain_out.is_empty() {
                        let data = core::mem::take(&mut $t.plain_out);
                        for chunk in data.chunks(16 * 1024) {
                            let mut out = alloc::vec![0u8; chunk.len() + 1024];
                            loop {
                                match w.encrypt(chunk, &mut out) {
                                    Ok(n) => {
                                        $tcp.out.extend_from_slice(&out[..n]);
                                        break;
                                    }
                                    Err(EncryptError::InsufficientSize(s)) => out.resize(s.required_size, 0),
                                    Err(e) => {
                                        $t.failed = Some(alloc::format!("{}", e));
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    stop = true;
                }
                Ok(ConnectionState::PeerClosed) | Ok(ConnectionState::Closed) => {
                    $t.failed = Some(String::from("TLS ditutup"));
                    stop = true;
                }
                Ok(_) => stop = true,
            }
            $t.incoming.drain(..discard.min($t.incoming.len()));
            if stop {
                break;
            }
        }
    }};
}

impl Tls {
    pub fn server(cfg: Arc<rustls::ServerConfig>) -> Option<Tls> {
        let c = UnbufferedServerConnection::new(cfg).ok()?;
        Some(Tls { side: Side::Server(c), st: St { incoming: Vec::new(), plain_out: Vec::new(), open: false, failed: None } })
    }

    pub fn client() -> Option<Tls> {
        let cfg = rustls::ClientConfig::builder_with_details(Arc::new(rustls_rustcrypto::provider()), Arc::new(Clock))
            .with_safe_default_protocol_versions()
            .ok()?
            .dangerous()
            .with_custom_certificate_verifier(Arc::new(AnyCert))
            .with_no_client_auth();
        let name = ServerName::try_from("buitenzorg").ok()?;
        let c = UnbufferedClientConnection::new(Arc::new(cfg), name).ok()?;
        Some(Tls { side: Side::Client(c), st: St { incoming: Vec::new(), plain_out: Vec::new(), open: false, failed: None } })
    }

    /// Feed bytes from the wire; decrypted bytes are appended to `plain_in`,
    /// records to send go into `tcp`.
    pub fn pump(&mut self, wire_in: &mut Vec<u8>, tcp: &mut Conn, plain_in: &mut Vec<u8>) {
        self.st.incoming.append(wire_in);
        let t = &mut self.st;
        match &mut self.side {
            Side::Server(c) => drive!(c, t, tcp, plain_in),
            Side::Client(c) => drive!(c, t, tcp, plain_in),
        }
        tcp.flush();
    }

    /// Queue plaintext (sent at the next pump once the handshake is done).
    pub fn write(&mut self, data: &[u8]) {
        self.st.plain_out.extend_from_slice(data);
    }

    pub fn pending(&self) -> bool {
        !self.st.plain_out.is_empty()
    }

    pub fn open(&self) -> bool {
        self.st.open
    }

    pub fn failed(&self) -> Option<&str> {
        self.st.failed.as_deref()
    }
}
