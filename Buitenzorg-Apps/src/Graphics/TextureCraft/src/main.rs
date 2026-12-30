//! TextureCraft for Buitenzorg OS: painting materials on 3D models, on the engine of
//! storytold/texturecraft.

mod models;
mod selftest;
mod studio;
mod ui;
mod view;
mod words;

fn main() {
    craft_bz_app::run::<ui::TextureCraft>();
}
