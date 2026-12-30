//! Lean `hayro` stub for Buitenzorg OS DesignCraft.
//! DesignCraft renders its native layouts via `vello_cpu 0.2.0` and exports PDFs via `krilla`;
//! omitting the duplicate `vello_cpu 0.0.8` PDF-in-PDF rasterizer saves ~5 MiB of ELF size.

pub use hayro_interpret;
pub use hayro_interpret::hayro_syntax;

pub mod vello_cpu {
    pub mod color {
        #[derive(Clone, Copy, Debug, Default, PartialEq)]
        pub struct Srgb;

        #[derive(Clone, Copy, Debug, Default, PartialEq)]
        pub struct AlphaColor<C = Srgb> {
            pub rgba8: [u8; 4],
            _space: core::marker::PhantomData<C>,
        }

        impl AlphaColor<Srgb> {
            pub const fn from_rgba8(r: u8, g: u8, b: u8, a: u8) -> Self {
                Self {
                    rgba8: [r, g, b, a],
                    _space: core::marker::PhantomData,
                }
            }
        }
    }
}

#[derive(Clone, Default)]
pub struct RenderCache<'a> {
    _marker: core::marker::PhantomData<&'a ()>,
}

impl<'a> RenderCache<'a> {
    pub fn new() -> Self {
        Self::default()
    }
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct ColorReplacement {
    pub text: [u8; 3],
    pub background: [u8; 3],
    pub only_black: bool,
    pub line_art: bool,
}

impl ColorReplacement {
    pub fn map(&self, rgba8: [u8; 4], _is_text: bool) -> [u8; 4] {
        rgba8
    }
}

#[derive(Clone, Copy)]
pub struct RenderSettings {
    pub x_scale: f32,
    pub y_scale: f32,
    pub width: Option<u16>,
    pub height: Option<u16>,
    pub bg_color: vello_cpu::color::AlphaColor<vello_cpu::color::Srgb>,
    pub x_offset: f32,
    pub y_offset: f32,
    pub color_replacement: Option<ColorReplacement>,
    pub max_coverage: Option<usize>,
    pub hard_edges: bool,
    pub output_pixel: f32,
}

impl Default for RenderSettings {
    fn default() -> Self {
        Self {
            x_scale: 1.0,
            y_scale: 1.0,
            width: None,
            height: None,
            bg_color: vello_cpu::color::AlphaColor::from_rgba8(0, 0, 0, 0),
            x_offset: 0.0,
            y_offset: 0.0,
            color_replacement: None,
            max_coverage: None,
            hard_edges: false,
            output_pixel: 1.0,
        }
    }
}

pub fn render_into<'a>(
    _page: &hayro_syntax::page::Page<'a>,
    _cache: &RenderCache<'a>,
    _settings: &hayro_interpret::InterpreterSettings,
    rs: &RenderSettings,
    buffer: &mut [u8],
) {
    let [r, g, b, a] = rs.bg_color.rgba8;
    for px in buffer.chunks_exact_mut(4) {
        px[0] = r;
        px[1] = g;
        px[2] = b;
        px[3] = a;
    }
}
