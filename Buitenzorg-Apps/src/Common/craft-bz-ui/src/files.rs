//! Where the Craft Suite saves what it exports.

/// Writes an exported file and returns its path. The disk comes first (`/disk/DOCS`, then `/disk`): on
/// Buitenzorg OS `/tmp` is memory and is empty again after a restart. `stem` and `ext` make an 8.3 name.
pub fn save_document(stem: &str, ext: &str, bytes: &[u8]) -> Result<String, String> {
    let name = format!("{}.{}", stem.to_ascii_uppercase(), ext.to_ascii_uppercase());
    let temp = std::env::temp_dir().to_string_lossy().replace('\\', "/");
    let mut dirs = vec![];
    if std::path::Path::new("/disk").is_dir() && !cfg!(windows) {
        let _ = std::fs::create_dir_all("/disk/DOCS");
        dirs.extend(["/disk/DOCS", "/disk", "/ram"]);
    }
    dirs.push(temp.trim_end_matches('/'));
    let mut last = String::new();
    for dir in dirs {
        let path = format!("{dir}/{name}");
        match std::fs::write(&path, bytes) {
            Ok(()) => return Ok(path),
            Err(e) => last = format!("{path}: {e}"),
        }
    }
    Err(last)
}

#[cfg(test)]
mod tests {
    #[test]
    fn saves_and_names() {
        let path = super::save_document("bzuitest", "txt", b"isi").unwrap();
        assert!(path.ends_with("/BZUITEST.TXT"), "{path}");
        assert_eq!(std::fs::read(&path).unwrap(), b"isi");
        std::fs::remove_file(&path).unwrap();
    }
}
