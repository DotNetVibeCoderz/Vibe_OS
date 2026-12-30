//! LightCraft for Buitenzorg OS: a non-destructive photo developer on the engine of storytold/lightcraft.

mod photo;
mod presets;
mod selftest;
mod ui;

fn main() {
    craft_bz_app::run::<ui::LightCraft>();
}
