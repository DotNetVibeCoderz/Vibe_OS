//! `craft-bz-ui` — Shared native Rust Ribbon & Multi-Device Responsive UI Chrome
//! for Buitenzorg OS Wave 14 Craft Suite applications.
//!
//! Zero external crate dependencies: operates directly on straight RGBA8 framebuffers
//! while delegating glyph rasterization through [`TextPainter`] so apps powered by
//! Vello CPU (`WordCraft`) or `fontdue` (`GridCraft`, `DeckCraft`, `PdfCraft`, ...)
//! share the exact same authentic Multi-Tab Office Ribbon and responsive layouts
//! across Phone, Tablet, Desktop PC, and 10-foot TV screens.

pub mod canvas;
pub mod files;
pub mod icons;
pub mod ribbon;
pub mod win;

pub use canvas::{FrameBuf, Rect, TextPainter};
pub use files::save_document;
pub use icons::Icon;
pub use ribbon::{
    ChromeMetrics, CraftPalette, DeviceClass, DeviceOverride, HeaderAction, RibbonBtn,
    RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab, render_ribbon_chrome,
};
