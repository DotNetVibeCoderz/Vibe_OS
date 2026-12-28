//! Pure-Rust HTTP/HTTPS (TLS 1.3 via rustls + rustls-rustcrypto + webpki-roots) & local file fetcher.

use std::sync::Arc;
use std::time::Duration;

pub fn fetch_url(url: &str) -> Result<String, String> {
    let trimmed = url.trim();
    if let Some(path) = trimmed.strip_prefix("file://") {
        return std::fs::read_to_string(path).map_err(|e| format!("file read error: {e}"));
    }

    let _ = rustls::crypto::CryptoProvider::install_default(rustls_rustcrypto::provider());

    let tls = ureq::tls::TlsConfig::builder()
        .provider(ureq::tls::TlsProvider::Rustls)
        .root_certs(ureq::tls::RootCerts::WebPki)
        .build();

    let cfg = ureq::config::Config::builder()
        .tls_config(tls)
        .timeout_global(Some(Duration::from_secs(12)))
        .user_agent("PerambanServo/1.0 (Buitenzorg OS; Servo Stylo/0.26; VelloCPU/0.5)")
        .build();

    let agent = ureq::Agent::new_with_config(cfg);
    let mut resp = agent
        .get(trimmed)
        .call()
        .map_err(|e| format!("HTTP/TLS error: {e}"))?;

    resp.body_mut()
        .read_to_string()
        .map_err(|e| format!("Body read error: {e}"))
}

#[allow(dead_code)]
pub fn crypto_ready() -> Arc<rustls::crypto::CryptoProvider> {
    Arc::new(rustls_rustcrypto::provider())
}
