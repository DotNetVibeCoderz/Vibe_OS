//! CadCraft for Buitenzorg OS: 2D drafting on the engine of storytold/cadcraft.

mod board;
mod dwg;
mod sample;
mod selftest;
mod ui;
mod words;

fn main() {
    if let Some(code) = dwg::serve() {
        std::process::exit(code);
    }
    craft_bz_app::run::<ui::CadCraft>();
}
