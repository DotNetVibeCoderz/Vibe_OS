//! DWG files are converted by a second process.
//!
//! The DWG library allocates memory by sizes that a file declares, so a damaged or hostile file can end the
//! process that reads it. That process is a copy of this program started for the one file: the drawing
//! that is open here stays safe.

use cadcraft_doc::Drawing;
use craft_bz_app::bz_win;

const ASK: &str = "--convert";

/// Does the conversion and returns the exit code when this process was started for one.
pub fn serve() -> Option<i32> {
    let a: Vec<String> = std::env::args().skip(1).collect();
    if let [ask, from, to] = a.as_slice()
        && ask == ASK
    {
        craft_dwg::allow_in_process();
        let done = std::fs::read(from).map_err(|e| e.to_string()).and_then(|b| {
            let d = cadcraft_io::read(&b, from).map_err(|e| e.to_string())?;
            let out = cadcraft_io::write(&d, to).map_err(|e| e.to_string())?;
            std::fs::write(to, out).map_err(|e| e.to_string())
        });
        if let Err(e) = &done {
            eprintln!("[dwg] {e}");
        }
        return Some(i32::from(done.is_err()));
    }
    // on a PC the library starts this program again by itself
    craft_dwg::serve_if_asked()
}

pub fn set_up() {
    if !cfg!(target_env = "musl") {
        craft_dwg::use_own_worker();
    }
}

fn convert(bytes: &[u8], from: &str, to: &str) -> Result<Vec<u8>, String> {
    std::fs::write(from, bytes).map_err(|e| format!("{from}: {e}"))?;
    let code = bz_win::run_program("cadcraft", &format!("{ASK} {from} {to}"));
    let out = std::fs::read(to);
    let _ = std::fs::remove_file(from);
    let _ = std::fs::remove_file(to);
    match code {
        Some(0) => out.map_err(|e| format!("{to}: {e}")),
        Some(c) => Err(format!("DWG ({c})")),
        None => Err("DWG: PROC_SPAWN".into()),
    }
}

pub fn read(bytes: &[u8], name: &str) -> Result<Drawing, String> {
    if cfg!(target_env = "musl") && craft_dwg::is_dwg(bytes) {
        let dxf = convert(bytes, "/ram/CADIN.DWG", "/ram/CADOUT.DXF")?;
        return cadcraft_io::read(&dxf, "x.dxf").map_err(|e| e.to_string());
    }
    cadcraft_io::read(bytes, name).map_err(|e| e.to_string())
}

pub fn write(d: &Drawing) -> Result<Vec<u8>, String> {
    if cfg!(target_env = "musl") {
        let dxf = cadcraft_io::write(d, "x.dxf").map_err(|e| e.to_string())?;
        return convert(&dxf, "/ram/CADIN.DXF", "/ram/CADOUT.DWG");
    }
    cadcraft_io::write(d, "x.dwg").map_err(|e| e.to_string())
}
