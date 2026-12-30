//! EffectCraft for Buitenzorg OS: motion graphics and compositing on the engine of storytold/effectcraft.

mod selftest;
mod studio;
mod ui;
mod words;

fn main() {
    craft_bz_app::run::<ui::EffectCraft>();
}
