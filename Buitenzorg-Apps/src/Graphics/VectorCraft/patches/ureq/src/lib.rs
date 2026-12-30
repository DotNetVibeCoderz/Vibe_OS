//! Offline stand-in for `ureq`.
//!
//! `craft-font-store` can download fonts. This port draws with the fonts built into it and never asks for one, but
//! the real `ureq` would bring rustls and `aws-lc-sys` (C and assembly) into the program. This crate has the part
//! of the API that the font store calls; a request fails with [`Error::Offline`].

use std::fmt;
use std::time::Duration;

pub use http;

#[derive(Debug)]
pub enum Error {
    StatusCode(u16),
    Timeout(Duration),
    Offline,
}

impl fmt::Display for Error {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::StatusCode(code) => write!(f, "http status: {code}"),
            Self::Timeout(_) => f.write_str("timeout"),
            Self::Offline => f.write_str("font downloads are not part of this build"),
        }
    }
}

impl std::error::Error for Error {}

/// Would be a proxy server. There is none to make.
#[derive(Clone, Debug)]
pub enum Proxy {}

/// Settings of an [`Agent`]; none of them matters without requests.
#[derive(Clone, Debug, Default)]
pub struct Config;

#[derive(Clone, Debug, Default)]
pub struct ConfigBuilder;

macro_rules! ignored {
    ($($name:ident: $ty:ty),* $(,)?) => {
        $(pub fn $name(self, _: $ty) -> Self { self })*
    };
}

impl ConfigBuilder {
    ignored! {
        https_only: bool,
        user_agent: &str,
        timeout_connect: Option<Duration>,
        timeout_recv_response: Option<Duration>,
        timeout_global: Option<Duration>,
        max_redirects: u32,
        http_status_as_error: bool,
        proxy: Option<Proxy>,
    }

    pub fn build(self) -> Config {
        Config
    }
}

#[derive(Clone, Debug, Default)]
pub struct Agent;

impl Agent {
    pub fn config_builder() -> ConfigBuilder {
        ConfigBuilder
    }

    pub fn new_with_config(_: Config) -> Self {
        Self
    }

    pub fn get(&self, _url: &str) -> Request {
        Request
    }
}

pub struct Request;

impl Request {
    pub fn call(self) -> Result<Response, Error> {
        Err(Error::Offline)
    }
}

/// An answer. No request succeeds, so there is never one.
pub struct Response(Body);

impl Response {
    pub fn body(&self) -> &Body {
        &self.0
    }

    pub fn body_mut(&mut self) -> &mut Body {
        &mut self.0
    }
}

pub enum Body {}

impl Body {
    pub fn content_length(&self) -> Option<u64> {
        match *self {}
    }

    pub fn with_config(&mut self) -> BodyConfig<'_> {
        BodyConfig(self)
    }
}

pub struct BodyConfig<'a>(&'a mut Body);

impl<'a> BodyConfig<'a> {
    pub fn limit(self, _: u64) -> Self {
        self
    }

    pub fn reader(self) -> std::io::Empty {
        match *self.0 {}
    }
}
