//! Crisp programmatic vector-style pixel icons for Office Ribbon buttons.
//! Zero external image dependencies — stays razor sharp at any scale (Phone / PC / TV).

use crate::canvas::FrameBuf;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Icon {
    None,
    Menu,
    Save,
    Pdf,
    Export,
    Undo,
    Redo,
    AlignLeft,
    AlignCenter,
    AlignRight,
    AlignJustify,
    Bullets,
    Numbers,
    Table,
    Line,
    PageBreak,
    PagePortrait,
    PageLandscape,
    Margins,
    Chart,
    Formula,
    TrendingUp,
    Reset,
    ZoomIn,
    ZoomOut,
    Paper,
    Sun,
    Moon,
    Sidebar,
    Device,
    Doc,
    Spark,
}

/// Draws a crisp `sz x sz` icon centered at `(cx, cy)`.
pub fn draw_icon(fb: &mut FrameBuf<'_>, icon: Icon, cx: i32, cy: i32, sz: i32, col: [u8; 3]) {
    if icon == Icon::None || sz < 8 {
        return;
    }
    let s = sz.max(10);
    let x = cx - s / 2;
    let y = cy - s / 2;
    let t = (s / 8).max(1);

    match icon {
        Icon::None => {}
        Icon::Menu => {
            fb.fill_rect(x + 1, y + 2, s - 2, t + 1, col);
            fb.fill_rect(x + 1, cy - t / 2, s - 2, t + 1, col);
            fb.fill_rect(x + 1, y + s - 3 - t, s - 2, t + 1, col);
        }
        Icon::Save => {
            fb.stroke_rect(x + 1, y + 1, s - 2, s - 2, col);
            fb.fill_rect(x + 3, y + 1, s - 7, s / 3, col);
            fb.stroke_rect(x + 3, y + s / 2 + 1, s - 6, s / 2 - 2, col);
        }
        Icon::Pdf | Icon::Doc => {
            fb.stroke_rect(x + 2, y + 1, s - 4, s - 2, col);
            fb.fill_rect(x + 4, y + 4, s - 8, t, col);
            fb.fill_rect(x + 4, y + 7, s - 8, t, col);
            fb.fill_rect(x + 4, y + 10, (s - 8).max(4) * 2 / 3, t, col);
        }
        Icon::Export => {
            fb.stroke_rect(x + 1, y + s / 2, s - 2, s / 2 - 1, col);
            fb.fill_rect(cx - t / 2, y + 2, t + 1, s / 2 + 1, col);
            fb.draw_line(cx, y + 1, cx - 3, y + 4, col);
            fb.draw_line(cx, y + 1, cx + 3, y + 4, col);
        }
        Icon::Undo => {
            fb.fill_rect(x + 3, cy - 1, s - 5, t + 1, col);
            fb.fill_rect(x + s - 3, cy - 1, t + 1, s / 3 + 1, col);
            fb.draw_line(x + 2, cy, x + 6, cy - 4, col);
            fb.draw_line(x + 2, cy, x + 6, cy + 4, col);
        }
        Icon::Redo => {
            fb.fill_rect(x + 2, cy - 1, s - 5, t + 1, col);
            fb.fill_rect(x + 2, cy - 1, t + 1, s / 3 + 1, col);
            fb.draw_line(x + s - 2, cy, x + s - 6, cy - 4, col);
            fb.draw_line(x + s - 2, cy, x + s - 6, cy + 4, col);
        }
        Icon::AlignLeft => {
            fb.fill_rect(x + 1, y + 2, s - 2, t + 1, col);
            fb.fill_rect(x + 1, y + 6, (s - 2) * 2 / 3, t + 1, col);
            fb.fill_rect(x + 1, y + 10, s - 3, t + 1, col);
        }
        Icon::AlignCenter => {
            fb.fill_rect(x + 1, y + 2, s - 2, t + 1, col);
            let mw = (s - 2) * 2 / 3;
            fb.fill_rect(cx - mw / 2, y + 6, mw, t + 1, col);
            fb.fill_rect(x + 2, y + 10, s - 4, t + 1, col);
        }
        Icon::AlignRight => {
            fb.fill_rect(x + 1, y + 2, s - 2, t + 1, col);
            let mw = (s - 2) * 2 / 3;
            fb.fill_rect(x + s - 1 - mw, y + 6, mw, t + 1, col);
            fb.fill_rect(x + 2, y + 10, s - 3, t + 1, col);
        }
        Icon::AlignJustify => {
            fb.fill_rect(x + 1, y + 2, s - 2, t + 1, col);
            fb.fill_rect(x + 1, y + 6, s - 2, t + 1, col);
            fb.fill_rect(x + 1, y + 10, s - 2, t + 1, col);
        }
        Icon::Bullets => {
            for row in 0..3 {
                let ry = y + 2 + row * 4;
                fb.fill_rect(x + 1, ry, 2, 2, col);
                fb.fill_rect(x + 5, ry, s - 6, 2, col);
            }
        }
        Icon::Numbers => {
            for row in 0..3 {
                let ry = y + 2 + row * 4;
                fb.fill_rect(x + 1, ry, 3, 2, col);
                fb.fill_rect(x + 6, ry, s - 7, 2, col);
            }
        }
        Icon::Table => {
            fb.stroke_rect(x + 1, y + 2, s - 2, s - 4, col);
            fb.fill_rect(x + 1, y + 5, s - 2, 1, col);
            fb.fill_rect(x + 1, y + s - 5, s - 2, 1, col);
            fb.fill_rect(cx, y + 2, 1, s - 4, col);
        }
        Icon::Line => {
            fb.fill_rect(x + 1, cy - 1, s - 2, 2, col);
            fb.fill_rect(x + 3, cy - 4, s - 6, 1, col);
            fb.fill_rect(x + 3, cy + 4, s - 6, 1, col);
        }
        Icon::PageBreak => {
            fb.stroke_rect(x + 2, y + 1, s - 4, s / 2 - 2, col);
            fb.stroke_rect(x + 2, cy + 2, s - 4, s / 2 - 2, col);
            for dx in (0..(s - 2)).step_by(3) {
                fb.fill_rect(x + 1 + dx, cy, 2, 1, col);
            }
        }
        Icon::PagePortrait => {
            fb.stroke_rect(x + 3, y + 1, s - 6, s - 2, col);
            fb.fill_rect(x + 5, y + 4, s - 10, 1, col);
            fb.fill_rect(x + 5, y + 7, s - 10, 1, col);
        }
        Icon::PageLandscape => {
            fb.stroke_rect(x + 1, y + 3, s - 2, s - 6, col);
            fb.fill_rect(x + 3, y + 6, s - 6, 1, col);
            fb.fill_rect(x + 3, y + 9, s - 6, 1, col);
        }
        Icon::Margins => {
            fb.stroke_rect(x + 1, y + 1, s - 2, s - 2, col);
            fb.stroke_rect(x + 4, y + 4, s - 8, s - 8, col);
        }
        Icon::Chart => {
            let bw = (s / 4).max(2);
            fb.fill_rect(x + 2, y + s - 6, bw, 5, col);
            fb.fill_rect(x + 3 + bw, y + 4, bw, s - 5, col);
            fb.fill_rect(x + 4 + bw * 2, y + 7, bw, s - 8, col);
            fb.fill_rect(x + 1, y + s - 2, s - 2, 1, col);
        }
        Icon::Formula => {
            // Sigma-like crisp glyph
            fb.fill_rect(x + 2, y + 2, s - 4, 2, col);
            fb.draw_line(x + 2, y + 3, cx + 1, cy, col);
            fb.draw_line(cx + 1, cy, x + 2, y + s - 3, col);
            fb.fill_rect(x + 2, y + s - 3, s - 4, 2, col);
        }
        Icon::TrendingUp => {
            fb.draw_line(x + 1, y + s - 3, cx - 1, cy, col);
            fb.draw_line(cx - 1, cy, cx + 2, cy + 2, col);
            fb.draw_line(cx + 2, cy + 2, x + s - 2, y + 2, col);
            fb.fill_rect(x + s - 5, y + 2, 4, 1, col);
            fb.fill_rect(x + s - 2, y + 2, 1, 4, col);
        }
        Icon::Reset => {
            fb.stroke_rect(x + 2, y + 2, s - 4, s - 4, col);
            fb.fill_rect(x + s - 5, y + 1, 4, 4, col);
        }
        Icon::ZoomIn => {
            fb.stroke_rect(x + 2, y + 2, s - 5, s - 5, col);
            fb.fill_rect(x + 4, cy - 1, s - 9, 2, col);
            fb.fill_rect(cx - 1, y + 4, 2, s - 9, col);
            fb.draw_line(x + s - 4, y + s - 4, x + s - 1, y + s - 1, col);
        }
        Icon::ZoomOut => {
            fb.stroke_rect(x + 2, y + 2, s - 5, s - 5, col);
            fb.fill_rect(x + 4, cy - 1, s - 9, 2, col);
            fb.draw_line(x + s - 4, y + s - 4, x + s - 1, y + s - 1, col);
        }
        Icon::Paper => {
            fb.fill_rect(x + 2, y + 1, s - 4, s - 2, col);
            fb.fill_rect(x + 4, y + 4, s - 8, 2, [20, 28, 42]);
            fb.fill_rect(x + 4, y + 8, s - 8, 2, [20, 28, 42]);
        }
        Icon::Sun => {
            fb.fill_rect(cx - 2, cy - 2, 5, 5, col);
            fb.fill_rect(cx, y + 1, 1, 2, col);
            fb.fill_rect(cx, y + s - 3, 1, 2, col);
            fb.fill_rect(x + 1, cy, 2, 1, col);
            fb.fill_rect(x + s - 3, cy, 2, 1, col);
        }
        Icon::Moon => {
            fb.fill_rect(cx - 3, y + 2, 4, s - 4, col);
            fb.fill_rect(cx - 1, y + 2, 4, 2, col);
            fb.fill_rect(cx - 1, y + s - 4, 4, 2, col);
        }
        Icon::Sidebar => {
            fb.stroke_rect(x + 1, y + 2, s - 2, s - 4, col);
            fb.fill_rect(x + 1, y + 2, s / 3 + 1, s - 4, col);
        }
        Icon::Device => {
            fb.stroke_rect(x + 1, y + 2, s - 2, s - 6, col);
            fb.fill_rect(cx - 2, y + s - 3, 5, 2, col);
        }
        Icon::Spark => {
            fb.fill_rect(cx, y + 1, 2, s - 2, col);
            fb.fill_rect(x + 1, cy, s - 2, 2, col);
        }
    }
}
