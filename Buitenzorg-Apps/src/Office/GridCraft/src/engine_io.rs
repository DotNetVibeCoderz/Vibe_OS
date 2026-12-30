//! Multi-format spreadsheet I/O & PDF vector export built directly over
//! genuine upstream `storytold/gridcraft` v0.20.0 crates (`gridcraft-xlsx`,
//! `gridcraft-calc`, `gridcraft-numfmt`, `gridcraft-pdf`).

use std::path::Path;

use gridcraft_core::{CellRef, DateSystem, col_to_letters};
use gridcraft_model::{Sheet, Workbook};
use gridcraft_numfmt::{NumberFormat, format_value};
use gridcraft_pdf::{Family, Font, PdfDoc};
use gridcraft_xlsx::{CsvOptions, read_csv, read_ods, read_xls, read_xlsb, read_xlsx, write_csv, write_tsv, write_xlsx};

fn ext_of(name: &str) -> String {
    let f = name.rsplit(['/', '\\']).next().unwrap_or(name);
    f.rsplit_once('.')
        .map(|(_, e)| e.to_ascii_lowercase())
        .unwrap_or_default()
}

pub fn format_cell_text(wb: &Workbook, sh: &Sheet, c: CellRef) -> String {
    let val = sh.value(c);
    let sid = sh.style_id(c);
    let fmt_str = wb.styles.get(sid).num_fmt.as_str();
    let nf = NumberFormat::parse(fmt_str);
    format_value(&val, &nf, wb.date_system).text
}

pub fn open_path(path: &Path) -> Result<Workbook, String> {
    let bytes = std::fs::read(path).map_err(|e| format!("{}: {e}", path.display()))?;
    open_bytes(&path.to_string_lossy(), &bytes)
}

pub fn open_bytes(name: &str, bytes: &[u8]) -> Result<Workbook, String> {
    match ext_of(name).as_str() {
        "xlsx" | "xlsm" | "xltx" | "xltm" => {
            read_xlsx(bytes).map(|(wb, _)| wb).map_err(|e| e.to_string())
        }
        "xls" => read_xls(bytes).map(|(wb, _)| wb).map_err(|e| e.to_string()),
        "xlsb" => read_xlsb(bytes).map(|(wb, _)| wb).map_err(|e| e.to_string()),
        "ods" => read_ods(bytes).map(|(wb, _)| wb).map_err(|e| e.to_string()),
        "csv" => read_csv(bytes, &CsvOptions::default()).map_err(|e| e.to_string()),
        "tsv" => {
            let mut opts = CsvOptions::default();
            opts.delimiter = b'\t';
            read_csv(bytes, &opts).map_err(|e| e.to_string())
        }
        other => Err(format!("unsupported spreadsheet format: .{other}")),
    }
}

pub fn export_pdf(wb: &Workbook, sheet_idx: usize) -> Result<Vec<u8>, String> {
    let sh = wb.sheet(sheet_idx).ok_or("missing worksheet")?;
    let mut pdf = PdfDoc::new();
    pdf.info.title = format!("GridCraft — {}", sh.name);
    pdf.info.creator = "GridCraft v0.20 (storytold/gridcraft) · Buitenzorg OS".into();

    // Landscape A4 (842 x 595 pt)
    let p = pdf.add_page(842.0, 595.0);
    let f_bold = Font::styled(Family::Sans, true, false);
    let f_reg = Font::styled(Family::Sans, false, false);
    let f_mono = Font::styled(Family::Mono, false, false);

    // Header banner
    p.fill_rect(36.0, 28.0, 770.0, 34.0, [14, 30, 44]);
    p.text(48.0, 50.0, 14.0, f_bold, [241, 247, 255], &format!("GridCraft v0.20  |  {}", sh.name));
    p.text(590.0, 50.0, 9.5, f_reg, [52, 211, 153], "storytold/gridcraft · Buitenzorg OS");

    let cols = 8u32;
    let rows = 18u32;
    let col_w = [148.0f32, 92.0, 92.0, 92.0, 92.0, 92.0, 78.0, 84.0];
    let row_h = 24.0f32;
    let x0 = 36.0f32;
    let y0 = 76.0f32;

    // Column letters header
    let mut cx = x0;
    for c in 0..cols {
        let w = col_w[c as usize];
        p.fill_rect(cx, y0, w, 20.0, [226, 236, 245]);
        p.rect_stroke(cx, y0, w, 20.0, 0.5, [178, 194, 210]);
        let col_lbl = col_to_letters(c);
        p.text(cx + w * 0.45, y0 + 13.5, 9.0, f_bold, [30, 41, 59], &col_lbl);
        cx += w;
    }

    for r in 0..rows {
        let ry = y0 + 20.0 + (r as f32) * row_h;
        let mut cx = x0;
        let is_hdr = r == 0;
        let is_tot = r == 7 || r == 8 || r == 9 || r == 10;
        for c in 0..cols {
            let w = col_w[c as usize];
            let bg = if is_hdr {
                [16, 128, 92]
            } else if is_tot {
                [235, 245, 242]
            } else if r % 2 == 1 {
                [255, 255, 255]
            } else {
                [247, 250, 253]
            };
            p.fill_rect(cx, ry, w, row_h, bg);
            p.rect_stroke(cx, ry, w, row_h, 0.4, [205, 216, 228]);

            let txt = format_cell_text(wb, sh, CellRef::new(r, c));
            if !txt.is_empty() {
                let short: String = txt.chars().take(22).collect();
                let fg = if is_hdr {
                    [255, 255, 255]
                } else if txt.starts_with('#') {
                    [220, 38, 38]
                } else {
                    [15, 23, 42]
                };
                let fnt = if is_hdr || is_tot {
                    f_bold
                } else if c > 0 {
                    f_mono
                } else {
                    f_reg
                };
                p.text(cx + 5.0, ry + 15.5, 8.8, fnt, fg, &short);
            }
            cx += w;
        }
    }

    // Footer
    let ds = if wb.date_system == DateSystem::D1904 { "1904" } else { "1900" };
    p.text(
        36.0,
        566.0,
        8.5,
        f_reg,
        [100, 116, 139],
        &format!("Exported natively via gridcraft-pdf (Pure Rust PDF 1.7 · DateSystem {ds})"),
    );

    pdf.finish().map_err(|e| e.to_string())
}

pub fn save_bytes(name: &str, wb: &Workbook, sheet_idx: usize) -> Result<Vec<u8>, String> {
    match ext_of(name).as_str() {
        "xlsx" | "xlsm" => write_xlsx(wb).map_err(|e| e.to_string()),
        "csv" => {
            let sh = wb.sheet(sheet_idx).ok_or("missing sheet")?;
            write_csv(sh, b',', |c| format_cell_text(wb, sh, c)).map_err(|e| e.to_string())
        }
        "tsv" => {
            let sh = wb.sheet(sheet_idx).ok_or("missing sheet")?;
            write_tsv(sh, |c| format_cell_text(wb, sh, c)).map_err(|e| e.to_string())
        }
        "pdf" => export_pdf(wb, sheet_idx),
        other => Err(format!("unsupported export format: .{other}")),
    }
}
