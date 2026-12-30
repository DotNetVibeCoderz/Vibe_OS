//! MaterialCraft for Buitenzorg OS: a node-based designer of procedural materials on the engine of
//! storytold/materialcraft.

mod selftest;
mod studio;
mod ui;
mod words;

fn main() {
    craft_bz_app::run::<ui::MaterialCraft>();
}
