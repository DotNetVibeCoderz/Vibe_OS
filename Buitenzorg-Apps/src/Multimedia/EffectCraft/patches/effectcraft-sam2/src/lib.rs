//! The part of effectcraft-sam2 that the engine calls, without the network.

pub mod mask {
    use std::sync::Arc;

    use effectcraft_segment::{MaskModel, ModelInfo, SAM2_TINY};

    /// No size of the network runs here.
    pub const SIZES: [&ModelInfo; 0] = [];

    pub fn load(_weights: &[u8]) -> Result<Arc<dyn MaskModel>, String> {
        Err("trained models are not available on Buitenzorg OS".into())
    }

    pub fn recommended() -> &'static ModelInfo {
        &SAM2_TINY
    }

    pub fn hint(_id: &str) -> Option<String> {
        None
    }
}
