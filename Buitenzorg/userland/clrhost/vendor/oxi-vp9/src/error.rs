//! The errors the decoder reports (oximedia-codec's `CodecError` without
//! `thiserror`/`std::io`).

use crate::prelude::*;
use core::fmt;

#[derive(Debug)]
pub enum CodecError {
    InvalidBitstream(String),
    UnsupportedFeature(String),
    NeedMoreData,
    BufferTooSmall { needed: usize, have: usize },
    InvalidParameter(String),
    Internal(String),
    Eof,
    DecoderError(String),
    /// The header ran out of bits.
    Core(crate::bits::OutOfBits),
    InvalidData(String),
}

impl fmt::Display for CodecError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Self::InvalidBitstream(s) => write!(f, "Invalid bitstream: {s}"),
            Self::UnsupportedFeature(s) => write!(f, "Unsupported feature: {s}"),
            Self::NeedMoreData => write!(f, "Need more data"),
            Self::BufferTooSmall { needed, have } => write!(f, "Buffer too small: need {needed}, have {have}"),
            Self::InvalidParameter(s) => write!(f, "Invalid parameter: {s}"),
            Self::Internal(s) => write!(f, "Internal error: {s}"),
            Self::Eof => write!(f, "End of stream"),
            Self::DecoderError(s) => write!(f, "Decoder error: {s}"),
            Self::Core(_) => write!(f, "VP9 header truncated"),
            Self::InvalidData(s) => write!(f, "Invalid data: {s}"),
        }
    }
}

pub type CodecResult<T> = Result<T, CodecError>;
