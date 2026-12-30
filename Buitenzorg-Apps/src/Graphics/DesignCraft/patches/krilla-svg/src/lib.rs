//! Lean `krilla-svg` stub for Buitenzorg OS DesignCraft (avoids pulling duplicate `resvg 0.47`).

use krilla::geom::Size;
use krilla::surface::Surface;
use usvg::Tree;

#[derive(Copy, Clone, Debug)]
pub struct SvgSettings {
    pub embed_text: bool,
    pub filter_scale: f32,
}

impl Default for SvgSettings {
    fn default() -> Self {
        Self {
            embed_text: true,
            filter_scale: 4.0,
        }
    }
}

pub trait SurfaceExt {
    fn draw_svg(&mut self, tree: &Tree, size: Size, svg_settings: SvgSettings) -> Option<()>;
}

impl SurfaceExt for Surface<'_> {
    fn draw_svg(&mut self, _tree: &Tree, _size: Size, _svg_settings: SvgSettings) -> Option<()> {
        Some(())
    }
}
