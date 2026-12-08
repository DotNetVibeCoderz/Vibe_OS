//! Puts memory.x on the link path and names the app the firmware carries:
//! `MIKRO_APP=/path/X.dll cargo build --release`, else app/bin/Release/net10.0/MIKROJAM.dll.
use std::{env, fs, path::PathBuf};

fn main() {
    let out = PathBuf::from(env::var_os("OUT_DIR").unwrap());
    fs::write(out.join("memory.x"), fs::read("memory.x").unwrap()).unwrap();
    println!("cargo:rustc-link-search={}", out.display());
    println!("cargo:rerun-if-changed=memory.x");
    let manifest = PathBuf::from(env::var_os("CARGO_MANIFEST_DIR").unwrap());
    let app = env::var_os("MIKRO_APP").map(PathBuf::from).unwrap_or_else(|| manifest.join("app/bin/Release/net10.0/MIKROJAM.dll"));
    if !app.exists() {
        panic!("{} is missing: build the app first (scripts/build-mikro.*)", app.display());
    }
    println!("cargo:rustc-env=MIKRO_APP_PATH={}", app.display());
    println!("cargo:rerun-if-changed={}", app.display());
    println!("cargo:rerun-if-env-changed=MIKRO_APP");
}
