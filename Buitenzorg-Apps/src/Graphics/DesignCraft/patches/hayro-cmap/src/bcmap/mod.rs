pub(crate) mod embedded;

pub use embedded::load_embedded;

use crate::{CMap, CMapName};

pub(crate) fn parse<'a>(
    _data: &[u8],
    _get_cmap: impl Fn(CMapName<'_>) -> Option<&'a [u8]> + Clone + 'a,
    _depth: u32,
) -> Option<CMap> {
    None
}
