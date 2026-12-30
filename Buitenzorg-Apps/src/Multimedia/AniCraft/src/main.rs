//! AniCraft for Buitenzorg OS: a 2D animation studio on the engine of storytold/anicraft.

mod movie;
mod selftest;
mod ui;

fn main() {
    craft_bz_app::run::<ui::AniCraft>();
}
