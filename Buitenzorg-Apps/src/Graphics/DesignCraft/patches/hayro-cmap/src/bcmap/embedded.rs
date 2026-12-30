use crate::CMapName;

/// Lean build omits embedded CJK CMap bundle (`cmaps.brotli`, 250 KiB).
pub fn load_embedded(_name: CMapName<'_>) -> Option<&'static [u8]> {
    None
}
