//! Lean `resvg` stub for Buitenzorg OS DesignCraft (DesignCraft renders pages via `vello_cpu 0.2.0`).

pub use tiny_skia;
pub use usvg;

pub fn render(
    _tree: &usvg::Tree,
    _transform: tiny_skia::Transform,
    _pixmap: &mut tiny_skia::PixmapMut<'_>,
) {
}

pub fn render_node(
    _node: &usvg::Node,
    _transform: tiny_skia::Transform,
    _pixmap: &mut tiny_skia::PixmapMut<'_>,
) -> Option<()> {
    Some(())
}
