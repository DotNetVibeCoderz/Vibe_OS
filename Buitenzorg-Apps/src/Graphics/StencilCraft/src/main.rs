//! StencilCraft for Buitenzorg OS: drawings for cutters, lasers and plotters, on the engine of
//! storytold/stencilcraft.

mod bench;
mod paint;
mod selftest;
mod ui;
mod words;

fn main() {
    craft_bz_app::run::<ui::StencilCraft>();
}
