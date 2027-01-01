//! Window manager + compositor (v0.6 "Daun" + v0.7 "Kanopi"). Floating windows
//! with title bars, z-order, hit testing, and mouse-driven move/resize, plus
//! virtual desktops (workspaces) and theme-driven colors. The compositor
//! renders the desktop, the current workspace's windows, a taskbar (with a
//! workspace indicator), and the cursor into a full-screen back buffer.

use alloc::{string::String, vec, vec::Vec};
use spin::Mutex;

use crate::gfx::{self, Canvas, Color};
use crate::theme;

// The Kebun desktop chrome lives in its own file (Sulur S3).
#[path = "wm_kebun.rs"]
mod kebun;
#[path = "wm_mobile.rs"]
mod mobile;
#[path = "wm_shells.rs"]
mod shells;
#[path = "wm_displays.rs"]
mod extra;
pub use extra::ExtraDisplay;
/// Height of the bar along the bottom of a desktop-layout extra display.
pub const EXTRA_BAR_H: i32 = extra::BAR_H;
#[path = "wm_big.rs"]
mod big;
pub use big::ticks_every_second;
pub use mobile::{go_home_now, open_pin, resize_screen, resize_screen_same, screen_size, shell_layout_self_test, shell_poll};
use crate::shellpack::Layout;

const TITLE_H: i32 = 24;
const BORDER: i32 = 2;
const RESIZE_GRIP: i32 = 14;
/// Pixels of a two-finger scroll that count as one notch of a wheel.
const NOTCH: i32 = 48;
/// Width of the strip along a window's edges that resizes it.
const EDGE: i32 = 4;
const LEFT: u8 = 1;
const RIGHT: u8 = 2;
const TOP: u8 = 4;
const BOTTOM: u8 = 8;
const MIN_W: i32 = 120;
const MIN_H: i32 = 60;
const TASKBAR_H: i32 = 34;
const BTN_W: i32 = 20; // title-bar button width
pub const WORKSPACES: u8 = 4;

// Desktop shell (v0.16 "Panen" UX pass): a Start button + start menu + desktop
// icons + a tray clock, blending macOS (centered, rounded, a top-corner clock),
// Ubuntu/GNOME (a launcher of apps) and Windows XP (a green Start button + a
// two-part start menu). Geometry:
const START_W: i32 = 76; // Start button width on the taskbar
// Start menu ("herbarium drawer"): a category rail on the left, the chosen
// category's apps as icon cards on the right, power actions in the footer.
const SM_W: i32 = 528; // start-menu width
const SM_H: i32 = 508; // start-menu height (three rows of app cards)
const SM_HDR: i32 = 46; // header band height
const SM_FTR: i32 = 46; // footer band height
const SM_RAIL_W: i32 = 168; // category rail width
const SM_RAIL_ROW: i32 = 40; // category rail row pitch
const SM_CELL_W: i32 = 112; // app card width
const SM_CELL_H: i32 = 92; // app card height
const ICON_W: i32 = 72; // desktop icon cell width
const ICON_H: i32 = 70; // desktop icon cell height (44 px icon + label)

/// A start-menu category: its name, its own leaf color (the rail marker and
/// the heading rule — it identifies the category, it is not decoration) and
/// its entries as (launch-name, label). A launch-name starting with '@' is a
/// system action the desktop loop performs instead of starting an app.
struct Category {
    name: &'static str,
    leaf: Color,
    apps: &'static [(&'static str, &'static str)],
}

const CATEGORIES: [Category; 7] = [
    Category {
        name: "Kantor",
        leaf: gfx::rgb(0x7F, 0xB3, 0xE0),
        // Interactive managed apps (RustCLR + Buitenzorg.UI, every architecture);
        // the native boot-demo programs stay reachable from the terminal (`run calc`).
        apps: &[("mnotes", "Catatan"), ("mcalc", "Kalkulator"), ("mfiles", "Berkas"), ("mstudio", "Studio"), ("peramban", "Peramban"), ("masisten", "Asisten AI"), ("mobrol", "Obrolan"), ("mquran", "Al-Qur'an"), ("mgenai", "Galeri GenAI")],
    },
    Category {
        name: "Multimedia",
        leaf: gfx::rgb(0xC7, 0x92, 0xEA),
        apps: &[("mmusik", "Musik"), ("mvideo", "Video"), ("mimage", "Gambar"), ("mkamera", "Kamera"), ("mpiano", "Piano"), ("mpaint", "Paint"), ("mgallery", "Galeri Kontrol"), ("heroui", "BloodHeroUI"), ("mrekam", "Perekam Suara"), ("mradio", "Radio & Podcast")],
    },
    Category {
        name: "Permainan",
        leaf: gfx::rgb(0xF3, 0xC9, 0x69),
        apps: &[
            ("m2048", "2048"),
            ("mxox", "Tic-Tac-Toe"),
            ("mular", "Ular"),
            ("mranjau", "Ranjau"),
            ("mbata", "Bata"),
            ("mbalok", "Balok"),
            ("mkartu", "Kartu"),
            ("mbuah", "Panen Buah 3D"),
            // /disk/DOOM.ELF + DOOM.WAD (Freedoom): on images built after
            // scripts/fetch-doom + build-doom, else a click says it is absent
            ("doom", "DOOM"),
        ],
    },
    Category {
        name: "Utilitas",
        leaf: gfx::rgb(0x7C, 0xC4, 0xA4),
        apps: &[("mpasar", "Pasar"), ("mclock", "Jam"), ("mtasks", "Task Manager"), ("mhwlab", "Lab Perangkat"), ("munduh", "Unduhan"), ("mkonsol", "Konsol"), ("mpasang", "Pemasang")],
    },
    Category {
        name: "Pengaturan",
        leaf: gfx::rgb(0xD9, 0xB3, 0x8C),
        apps: &[("msetting", "Pengaturan"), ("mwaktu", "Tanggal & Waktu"), ("mjaring", "Jaringan"), ("@wallpaper", "Wallpaper"), ("@theme", "Tema")],
    },
    Category {
        name: "Hiburan",
        leaf: gfx::rgb(0xE8, 0x8F, 0x7A),
        apps: &[("mbaca", "Baca"), ("mlabirin", "Labirin Kebun"), ("mchip8", "CHIP-8"), ("mlompat", "Lompat Kodok"), ("mruang", "Ruang 3D"), ("mnes", "NES"), ("mtaman", "Taman Main")],
    },
    // what the user installed from packages (`bzpkg::shown`)
    Category { name: "Terpasang", leaf: gfx::rgb(0xE3, 0x9A, 0xC0), apps: &[] },
];
/// The category of installed packages.
const INSTALLED: usize = CATEGORIES.len() - 1;
/// App cards on one page of a category.
const SM_PAGE: usize = 9;

/// The desktop's right-click menu, as (launch-name or @action, label).
const CTX_ITEMS: [(&str, &str); 8] = [
    ("msetting", "Pengaturan"),
    ("@wallpaper", "Wallpaper berikutnya"),
    ("@theme", "Ganti tema"),
    ("@tile", "Rapikan jendela"),
    ("mfiles", "Berkas"),
    ("mtasks", "Task Manager"),
    ("managed", "Semua aplikasi"),
    ("@tiling", "Mode ubin (tiling)"),
];
/// The same menu over an app in the Start menu (`Wm::ctx_app`).
const APP_ITEMS: [(&str, &str); 3] = [("@buka", "Buka"), ("@kelola", "Tentang aplikasi"), ("@hapus", "Hapus aplikasi")];
const CTX_W: i32 = 230;
const CTX_ITEM_H: i32 = 30;
const CTX_PAD: i32 = 6;

/// Screen rectangle of right-click menu item `i` for a menu at (x, y).
fn ctx_item_rect(x: i32, y: i32, i: usize) -> (i32, i32, i32, i32) {
    (x + CTX_PAD, y + CTX_PAD + i as i32 * CTX_ITEM_H, CTX_W - 2 * CTX_PAD, CTX_ITEM_H)
}

fn ctx_height(items: usize) -> i32 {
    2 * CTX_PAD + items as i32 * CTX_ITEM_H
}

/// Desktop launcher icons (top-left), as (launch-name, label).
const DESKTOP: [(&str, &str); 7] = [
    ("mfiles", "Berkas"),
    ("peramban", "Peramban"),
    ("mnotes", "Catatan"),
    ("mstudio", "Studio"),
    ("mcalc", "Kalkulator"),
    ("mtasks", "Task Manager"),
    // the folder of managed (RustCLR + Buitenzorg.UI) apps: /disk/MANAGED.DLL
    ("managed", "Managed Apps"),
];

/// Live installer desktop icons: prepend "Pasang OS" so users who clicked
/// "Coba dulu" can start the installer anytime with a double-click.
const DESKTOP_LIVE: [(&str, &str); 8] = [
    ("mtanam", "Pasang OS"),
    ("mfiles", "Berkas"),
    ("peramban", "Peramban"),
    ("mnotes", "Catatan"),
    ("mstudio", "Studio"),
    ("mcalc", "Kalkulator"),
    ("mtasks", "Task Manager"),
    ("managed", "Managed Apps"),
];

pub(super) fn desktop_icons() -> &'static [(&'static str, &'static str)] {
    if crate::installer::live() { &DESKTOP_LIVE } else { &DESKTOP }
}

/// Fallback tile colors when the icon pack is unavailable (no /disk driver on
/// this boot medium): each app still gets its own color, never a shared glyph.
fn fallback_color(name: &str) -> Color {
    match name {
        "files" => gfx::rgb(0xF5, 0x8A, 0x1F),
        "managed" => gfx::rgb(0x3F, 0x7A, 0x58),
        "editor" => gfx::rgb(0x2F, 0x7B, 0xE8),
        "calc" => gfx::rgb(0x3A, 0x3F, 0x47),
        "mpasang" => gfx::rgb(0x2B, 0x6F, 0x8E),
        "mtanam" => gfx::rgb(0x2F, 0x8F, 0x62),
        "store" | "mpasar" => gfx::rgb(0x12, 0x9E, 0x6E),
        "imgview" => gfx::rgb(0xC8, 0x34, 0xB4),
        "clock" => gfx::rgb(0x34, 0x2E, 0x8C),
        "piano" => gfx::rgb(0xB8, 0x1E, 0x2E),
        "2048" => gfx::rgb(0xD9, 0xB0, 0x6A),
        "taskmgr" => gfx::rgb(0x0F, 0x3B, 0x52),
        "paint" => gfx::rgb(0x1C, 0xC8, 0xC8),
        "xox" => gfx::rgb(0x6A, 0x2C, 0xB8),
        "audiopanel" => gfx::rgb(0xE0, 0x7A, 0x14),
        "@wallpaper" => gfx::rgb(0x1F, 0x7A, 0x52),
        "@theme" => gfx::rgb(0xD0, 0x4A, 0x78),
        // an installed package without a picture: a colour of its own, the one
        // Pemasang and Pasar give it (Buitenzorg.UI AppPicture.TintOf)
        _ => {
            const OWN: [u32; 8] = [0x7CC4A4, 0xE9B44C, 0x7FB2D9, 0xD98C6B, 0xA9C46C, 0xC59BD1, 0x5FB7B0, 0xD9B77F];
            let h = name.bytes().fold(0u32, |h, b| h.wrapping_mul(31).wrapping_add(b as u32));
            let c = OWN[(h & 0x7FFF_FFFF) as usize % OWN.len()];
            gfx::rgb((c >> 16) as u8, (c >> 8) as u8, c as u8)
        }
    }
}

/// Draw an app's icon (from the icon pack — keyed by launch name without the
/// '@' — or a colored tile with its initial).
/// The icon-pack name for a launch name: a managed app uses the picture of
/// the native app it stands in for.
fn icon_name(name: &str) -> &str {
    match name {
        "mnotes" => "editor",
        "mcalc" => "calc",
        "mfiles" => "files",
        "m2048" => "2048",
        "mxox" => "xox",
        "mclock" | "hellogui" => "clock",
        "mtasks" => "taskmgr",
        "mimage" => "imgview",
        "mpiano" => "piano",
        "mpaint" => "paint",
        "peramban" => "mweb",
        "heroui" => "mgallery",
        "mtanam" => "mpasang",
        n => n.trim_start_matches('@'),
    }
}

fn draw_app_icon(canvas: &mut Canvas, name: &str, label: &str, x: i32, y: i32, big: bool) {
    if crate::icons::draw(canvas, icon_name(name), x, y, big) {
        return;
    }
    let sz = crate::icons::size(big);
    let c = fallback_color(name);
    fill_rounded_gradient(canvas, x, y, sz, sz, if big { 10 } else { 4 }, shift(c, 30), c);
    let mut buf = [0u8; 4];
    let initial: &str = label.chars().next().and_then(|c| c.to_uppercase().next()).unwrap_or('?').encode_utf8(&mut buf);
    let style = if big { gfx::TextStyle::Heading } else { gfx::TextStyle::Strong };
    // dark on the light tiles, light on the dark ones
    let ink = if (c >> 16 & 0xFF) * 3 + (c >> 8 & 0xFF) * 6 + (c & 0xFF) > 1300 { gfx::rgb(0x0B, 0x1A, 0x12) } else { gfx::rgb(0xFF, 0xFF, 0xFF) };
    canvas.draw_text_styled(x + (sz - gfx::text_width(initial, style)) / 2, y + (sz - gfx::line_height(style)) / 2, initial, ink, x + sz, style);
}

/// Day/month names for the tray and start-menu date.

/// Weekday (0 = Sunday) by Sakamoto's method.
fn weekday(y: i32, m: i32, d: i32) -> usize {
    const T: [i32; 12] = [0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4];
    let y = if m < 3 { y - 1 } else { y };
    ((y + y / 4 - y / 100 + y / 400 + T[(m - 1) as usize] + d).rem_euclid(7)) as usize
}

/// Today as (weekday name, day, month name), local time (`clock.rs`), in
/// the interface language.
fn today() -> (&'static str, u8, &'static str) {
    let (y, mo, d, _, _, _) = crate::clock::now();
    let mo = mo.clamp(1, 12);
    (crate::clock::day_name(weekday(y as i32, mo as i32, d as i32)), d, crate::clock::month_name(mo))
}

/// Format `n` as two digits into `buf` (no allocation in the render path).
fn two_digits(buf: &mut [u8], n: u8) {
    buf[0] = b'0' + (n / 10) % 10;
    buf[1] = b'0' + n % 10;
}

/// Local (hour, minute) for the tray (`clock.rs`: RTC + time zone).
fn read_clock() -> (u8, u8) {
    let (_, _, _, h, m, _) = crate::clock::now();
    (h, m)
}

/// The tray clock text ("16:05", or "4:05 PM" with the 12-hour clock).
fn tray_time() -> ([u8; 8], usize) {
    let (hh, mm) = read_clock();
    let mut t = [b' '; 8];
    if crate::clock::h24() {
        two_digits(&mut t[0..2], hh);
        t[2] = b':';
        two_digits(&mut t[3..5], mm);
        (t, 5)
    } else {
        let h12 = if hh % 12 == 0 { 12 } else { hh % 12 };
        let mut n = 0;
        if h12 >= 10 {
            t[n] = b'1';
            n += 1;
        }
        t[n] = b'0' + h12 % 10;
        t[n + 1] = b':';
        two_digits(&mut t[n + 2..n + 4], mm);
        t[n + 4] = b' ';
        t[n + 5] = if hh < 12 { b'A' } else { b'P' };
        t[n + 6] = b'M';
        (t, n + 7)
    }
}

/// Workspace button `ws` (0-based) at the right end of the taskbar.
fn ws_button_rect(width: i32, height: i32, ws: u8) -> (i32, i32, i32, i32) {
    let i = (WORKSPACES - 1 - ws) as i32; // rightmost = the last workspace
    (width - 10 - 22 - i * 26, height - TASKBAR_H + 7, 22, TASKBAR_H - 14)
}

/// The tray's date + time block (left x, width); clicking it opens the
/// "Tanggal & Waktu" app.
/// Processes whose sound is queued in the mixer now ("now playing": their
/// taskbar buttons carry a note).
fn playing_pids() -> Vec<u64> {
    crate::mixer::list().into_iter().filter(|(pid, ms, _)| *pid != 0 && *ms > 0).map(|(pid, _, _)| pid).collect()
}

/// A small eighth note (head + stem + flag) at (x, y), 9 x 13 px.
fn draw_note(canvas: &mut Canvas, x: i32, y: i32, c: u32) {
    canvas.ellipse(x, y + 8, 6, 5, c, true);
    canvas.fill_rect(x + 5, y, 2, 11, c);
    canvas.fill_rect(x + 7, y + 1, 2, 2, c);
    canvas.fill_rect(x + 8, y + 3, 1, 3, c);
}

fn clock_area(width: i32) -> (i32, i32) {
    let right = width - 10 - WORKSPACES as i32 * 26 - 10;
    let (t, n) = tray_time();
    let tw = gfx::text_width(core::str::from_utf8(&t[..n]).unwrap_or(""), gfx::TextStyle::Strong);
    let (day, d, mon) = today();
    let dd = if d >= 10 { 2 } else { 1 };
    let date_w = gfx::text_width(&day[..3], gfx::TextStyle::Body)
        + dd * gfx::glyph_width() as i32
        + gfx::text_width(mon, gfx::TextStyle::Body)
        + 2 * gfx::glyph_width() as i32;
    let w = tw + 12 + date_w + 12;
    (right - w, w)
}

/// Pixel canvas owned by an app window (v0.8): the client area apps draw
/// into through the WIN_CMD syscall.
///
/// SMP: each canvas has its **own lock** (`SharedCanvas`), separate from the
/// window-manager lock `WM`. `WM` guards the structure (window list, geometry,
/// menus, cursor) and is held only briefly: drawing into a window looks the
/// canvas up under `WM`, drops `WM`, then locks just that canvas; a compose
/// clones the structure under `WM` (canvases are shared `Arc`s, so this is
/// cheap), drops `WM`, and composites the snapshot, locking one canvas at a
/// time. So apps keep drawing while another CPU composes the desktop. Lock
/// order: never take `WM` while holding a canvas lock.
pub struct AppCanvas {
    pub w: i32,
    pub h: i32,
    /// What the app draws into.
    pub pixels: Vec<u32>,
    /// What the compositor shows, when the window is double-buffered: a
    /// process window becomes so on its first CLEAR (a toolkit redrawing the
    /// whole frame, e.g. the managed Buitenzorg.UI), and WIN_PRESENT copies
    /// `pixels` here. Without it a compose on another CPU could catch the
    /// frame half drawn -- the window flickered on a 4-core Raspberry Pi.
    pub front: Option<Vec<u32>>,
    /// Bumped by every change to what the window shows (draws, blits,
    /// presents): the compositor's damage tracking compares it.
    pub gen: u64,
    /// A shared-memory surface the program draws into directly (WIN_CTL
    /// SURFACE): when set, the compositor shows it instead of `pixels`.
    pub surface: Option<Surface>,
    /// The top byte of a pixel is how much of what lies behind the window
    /// shows through (a terminal's background): the compositor mixes them.
    pub clear: bool,
}

/// Two buffers of `w x h` pixels in frames mapped into the program's address
/// space (WIN_CTL SURFACE). The compositor reads the shown one through the
/// kernel's physical-memory map -- no copy into the kernel first. The frames
/// belong to the program's address space (freed with it); `detach_surfaces`
/// lets go of them before that happens.
pub struct Surface {
    frames: Vec<u64>,
    /// Bytes per buffer (rounded up to whole pages).
    buf_bytes: usize,
    /// Buffer the compositor shows (0 or 1).
    shown: usize,
    /// Its address in the program.
    pub va: u64,
}

impl Surface {
    /// Copy `out.len()` pixels of row `row` from column `col` of the shown
    /// buffer (`w` pixels per row).
    fn copy_row(&self, w: i32, row: usize, col: usize, out: &mut [u32]) {
        let mut off = self.shown * self.buf_bytes + (row * w as usize + col) * 4;
        let mut done = 0;
        while done < out.len() {
            let Some(&frame) = self.frames.get(off / 4096) else { return };
            let in_page = off % 4096;
            let take = ((4096 - in_page) / 4).min(out.len() - done);
            let src = (crate::memory::phys_to_virt(frame) + in_page as u64) as *const u32;
            // SAFETY: the frame is mapped in the kernel's physical map and
            // stays allocated while the surface is attached (see Surface).
            unsafe { core::ptr::copy_nonoverlapping(src, out[done..].as_mut_ptr(), take) };
            done += take;
            off += take * 4;
        }
    }
}

/// A window's canvas, shared between the window list and in-flight composes.
pub type SharedCanvas = alloc::sync::Arc<spin::Mutex<AppCanvas>>;

fn shared(c: AppCanvas) -> SharedCanvas {
    alloc::sync::Arc::new(spin::Mutex::new(c))
}

/// Draw calls that ran while a compose was in progress (evidence that the
/// split lock lets them overlap).
static COMPOSING: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
static DRAWS_DURING_COMPOSE: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// Number of window draw calls that overlapped a compose on another CPU.
pub fn draws_during_compose() -> u64 {
    DRAWS_DURING_COMPOSE.load(core::sync::atomic::Ordering::Relaxed)
}

fn note_draw() {
    use core::sync::atomic::Ordering;
    if COMPOSING.load(Ordering::Relaxed) > 0 {
        DRAWS_DURING_COMPOSE.fetch_add(1, Ordering::Relaxed);
    }
}

/// Window state (v0.11 window controls).
#[derive(Clone, Copy, PartialEq, Eq)]
pub enum WinState {
    Normal,
    Minimized,
    Maximized,
}

/// Title-bar control buttons.
#[derive(Clone, Copy, PartialEq, Eq)]
pub enum TitleButton {
    Minimize,
    Maximize,
    Close,
}

#[derive(Clone)]
pub struct Window {
    pub id: u32,
    pub title: String,
    pub x: i32,
    pub y: i32,
    pub w: i32,
    pub h: i32,
    pub lines: Vec<String>,
    pub workspace: u8,
    pub canvas: Option<SharedCanvas>,
    pub state: WinState,
    pub saved: (i32, i32, i32, i32), // geometry to restore from max/min
    /// Process that created the window (0 = kernel/shell). Keyboard focus
    /// follows the topmost window's owner (multi-process increment 1).
    pub owner: u64,
    /// Pointer events for the owning program (WIN_EVENT), packed as
    /// `bz_abi::pointer_event` describes; consecutive moves are coalesced.
    pub events: alloc::collections::VecDeque<u64>,
    /// When each of them came, and the one last taken (nanos).
    event_times: alloc::collections::VecDeque<u64>,
    event_taken: u64,
    /// A text caret in a text window (row, column of `lines`): the terminal's
    /// editing position.
    pub caret: Option<(u16, u16)>,
    /// The program redraws at any size (WIN_CTL RESIZABLE): maximize and
    /// restore resize its pixels and send it a RESIZE event.
    pub resizable: bool,
    /// The close button queues a CLOSE event instead of destroying the
    /// window (WIN_CTL CLOSE_EVENTS): the program saves, then closes.
    pub close_events: bool,
    /// The owner reads pointer events (WIN_EVENT) -- watched by the Kios watchdog.
    pub reads_events: bool,
    /// When (ms) the oldest unread event arrived; 0 = none waiting.
    pub waiting_since: u64,
    /// A CLOSE event was sent and the window is still open: a second click
    /// on the close button destroys it anyway (a program that hangs).
    pub close_pending: bool,
    /// Touch contacts arrive as TOUCH_* / GESTURE events (WIN_CTL TOUCH).
    pub touch: bool,
    /// Text input asked for (WIN_CTL TEXT_INPUT): a `bz_abi::text_input` mode, 0 = none.
    pub text_input: u64,
    /// The pointer's shape over the client area (WIN_CTL CURSOR).
    pub cursor: u8,
    /// Fitted to a tablet / phone / kiosk shell; `saved` holds the desktop
    /// geometry to return to.
    pub fitted: bool,
    /// The right and the middle button arrive as BUTTON_* events (WIN_CTL BUTTONS).
    pub buttons: bool,
    /// A kernel window whose pointer events the desktop loop reads (the Terminal).
    pub kernel_events: bool,
    /// What else it asked to hear of (WIN_CTL EVENTS, `bz_abi::win_events`).
    pub wants: u64,
    /// Minimized while it was maximized: it comes back maximized.
    pub was_max: bool,
}

/// Pack a pointer event (see `bz_abi::pointer_event`).
fn pack_event(kind: u64, x: i32, y: i32, buttons: u64) -> u64 {
    use bz_abi::pointer_event::{BUTTON_DOWN, BUTTON_UP, DOWN, MODIFIERS, MOVE, UP, WHEEL, WHEEL_MODIFIERS};
    let held = match kind {
        MOVE | DOWN | UP | BUTTON_DOWN | BUTTON_UP => (crate::keyboard::mods() as u64) << MODIFIERS,
        WHEEL => (crate::keyboard::mods() as u64) << WHEEL_MODIFIERS,
        _ => 0,
    };
    held | (kind << 56) | ((buttons & 0xFF) << 32) | (((y as i16) as u16 as u64) << 16) | ((x as i16) as u16 as u64)
}

impl Window {
    /// Queue a pointer event (64 at most; a move replaces a queued move).
    /// A kernel window with no lines (tests).
    fn new(id: u32, title: String, x: i32, y: i32, w: i32, h: i32) -> Window {
        Window {
            id,
            title,
            x,
            y,
            w,
            h,
            lines: Vec::new(),
            workspace: 0,
            canvas: None,
            state: WinState::Normal,
            saved: (x, y, w, h),
            owner: 0,
            events: alloc::collections::VecDeque::new(),
            event_times: alloc::collections::VecDeque::new(),
            event_taken: 0,
            caret: None,
            resizable: false,
            close_events: false,
            reads_events: false,
            waiting_since: 0,
            close_pending: false,
            touch: false,
            text_input: 0,
            cursor: 0,
            fitted: false,
            buttons: false,
            kernel_events: false,
            wants: 0,
            was_max: false,
        }
    }

    fn push_event(&mut self, ev: u64) {
        let now = crate::arch::cpu::nanos();
        if self.events.is_empty() {
            // the Kios watchdog measures how long events wait unread
            self.waiting_since = now / 1_000_000;
            self.event_times.clear();
        }
        let kind = ev >> 56;
        if kind == bz_abi::pointer_event::MOVE {
            if let Some(last) = self.events.back_mut() {
                if *last >> 56 == bz_abi::pointer_event::MOVE {
                    *last = ev;
                    return;
                }
            }
        }
        if kind == bz_abi::pointer_event::SCROLL {
            // the way since the last one read
            if let Some(last) = self.events.back_mut() {
                if *last >> 56 == kind {
                    let part = |v: u64, at: u32| ((v >> at & 0xFFF) as i32) << 20 >> 20;
                    let sum = |at: u32| (part(*last, at) + part(ev, at)).clamp(-2047, 2047) as u64 & 0xFFF;
                    *last = ev & !(0xFF_FFFF << 32) | sum(32) << 32 | sum(44) << 44;
                    return;
                }
            }
        }
        if kind == bz_abi::pointer_event::RESIZE {
            // only the size it has now matters
            while let Some(i) = self.events.iter().position(|e| *e >> 56 == kind) {
                self.events.remove(i);
                self.event_times.remove(i);
            }
        }
        if kind == bz_abi::pointer_event::TOUCH_MOVE || kind == bz_abi::pointer_event::GESTURE && (ev >> 36) & 3 == bz_abi::gesture::UPDATE {
            // the latest position of one contact / value of one gesture is enough
            let mask = if kind == bz_abi::pointer_event::GESTURE { 0x3F } else { 0xFF };
            if let Some(last) = self.events.back_mut() {
                if *last >> 56 == kind && (*last >> 32) & mask == (ev >> 32) & mask {
                    *last = ev;
                    return;
                }
            }
        }
        if self.events.len() >= 64 {
            self.events.pop_front();
            self.event_times.pop_front();
        }
        self.events.push_back(ev);
        self.event_times.push_back(now);
    }

    /// Somebody reads its pointer events.
    fn hears(&self) -> bool {
        self.owner != 0 || self.kernel_events
    }

    /// The edges a press at (x, y) takes hold of ([`LEFT`] ...): a strip along
    /// each, more of it near the corners. A maximized window has none.
    fn edges_at(&self, x: i32, y: i32) -> u8 {
        if self.state != WinState::Normal || self.fitted || self.x < 0 && self.y < 0 {
            return 0;
        }
        let (l, r) = (x - self.x, self.x + self.w - 1 - x);
        let (t, b) = (y - self.y, self.y + self.h - 1 - y);
        let near = |d: i32| d < EDGE;
        let corner = |d: i32| d < RESIZE_GRIP;
        let mut e = 0;
        if near(l) || corner(l) && (near(b) || near(t)) {
            e |= LEFT;
        }
        if near(r) || corner(r) && (near(b) || near(t)) || corner(r) && corner(b) {
            e |= RIGHT;
        }
        if near(t) || corner(t) && (near(l) || near(r)) && t < TITLE_H / 2 {
            e |= TOP;
        }
        if near(b) || corner(b) && (near(l) || near(r)) || corner(r) && corner(b) {
            e |= BOTTOM;
        }
        // the buttons at the right of the title are for pressing
        if e & BOTTOM == 0 && t < TITLE_H && r < 3 * BTN_W + BORDER && t >= 2 {
            e = 0;
        }
        e
    }

    /// Client-area origin on the screen.
    fn client_origin(&self) -> (i32, i32) {
        (self.x + BORDER, self.y + BORDER + TITLE_H)
    }

    /// (x, y) relative to the client area, if it lies inside it.
    fn client_point(&self, x: i32, y: i32) -> Option<(i32, i32)> {
        let (ox, oy) = self.client_origin();
        let (cw, ch) = (self.w - 2 * BORDER, self.h - TITLE_H - 2 * BORDER);
        let (lx, ly) = (x - ox, y - oy);
        (self.canvas.is_some() && lx >= 0 && ly >= 0 && lx < cw && ly < ch).then_some((lx, ly))
    }
}

#[derive(Clone, Copy)]
enum Drag {
    None,
    Move { id: u32, dx: i32, dy: i32 },
    /// `from` = the window and the pointer when it began; `told` = when (ms)
    /// the program last heard of a new size.
    Resize { id: u32, edges: u8, from: ((i32, i32, i32, i32), (i32, i32)), told: u64 },
}

#[derive(Clone)]
struct Wm {
    windows: Vec<Window>, // back-to-front z-order (last = top)
    next_id: u32,
    cursor: (i32, i32),
    /// The window that had the keyboard at the last look.
    active: Option<u32>,
    /// What a two-finger scroll left over of a notch.
    scroll_rest: i32,
    drag: Drag,
    prev_left: bool,
    width: i32,
    height: i32,
    workspace: u8,
    /// (window id, button) currently hovered, for micro-interaction highlight.
    hover: Option<(u32, TitleButton)>,
    /// App window holding the pointer capture (a press in its client area,
    /// until the release).
    capture: Option<u32>,
    /// The window a right / middle press went to (it gets the release), and
    /// the buttons held there (`BUTTON_RIGHT` | `BUTTON_MIDDLE`).
    other_capture: Option<(u32, u64)>,
    /// the window in relative pointer mode (WIN_CTL POINTER_LOCK), and the
    /// buttons it was last told about
    pointer_lock: Option<u32>,
    lock_buttons: u8,
    /// Window (WIN_CTL TOUCH) that gets the current touch's contacts: the
    /// one under the first finger.
    touch_target: Option<u32>,
    /// The shell took the current touch (an edge swipe).
    touch_claimed: bool,
    /// The on-screen keyboard's state (kept while hidden: its layer / shift).
    osk: Option<crate::osk::Osk>,
    osk_shown: bool,
    /// The request (window, mode) whose keyboard the user hid.
    osk_hidden: Option<(u32, u64)>,
    /// The launcher's / drawer's search box was tapped: only then does a
    /// touch shell raise the on-screen keyboard for it (opening the launcher
    /// alone shows the apps, not a keyboard over half of them).
    search_armed: bool,
    /// A window moved up above the keyboard (or, too tall to move and
    /// resizable, made shorter): its id and its own y and height.
    osk_lift: Option<(u32, i32, i32)>,
    /// The keyboard changed outside input handling: redraw.
    osk_dirty: bool,
    /// App window the pointer was last over (for LEAVE).
    pointer_in: Option<u32>,
    /// Active click ripple: (x, y, start_frame).
    ripple: Option<(i32, i32, u64)>,
    /// Animation frame counter (advanced by the desktop loop).
    frame: u64,
    /// UI options (Personalization).
    animations: bool,
    rounded: bool,
    cursor_scale: i32,
    /// Desktop shell state (v0.16 UX pass).
    start_open: bool,
    /// Category shown in the start menu (index into CATEGORIES).
    start_cat: usize,
    /// A launch requested by a start-menu / desktop-icon click, drained by the
    /// desktop loop (the WM cannot run a ring-3 app itself).
    pending: Option<String>,
    /// A power action requested from the start menu: 1 = shutdown, 2 = restart.
    pending_power: u8,
    /// Owners of windows the user closed, for the desktop loop to reap.
    closed_owners: Vec<u64>,
    /// (desktop-icon index, frame) of the last icon click, for double-click.
    last_icon: (usize, u64),
    /// The open right-click menu's top-left corner.
    ctx_menu: Option<(i32, i32)>,
    /// The app it is about (a right click in the Start menu); None = the desktop's.
    ctx_app: Option<String>,
    /// Page of the shown category's cards.
    start_page: usize,
    /// The on-screen display (volume, screenshot): text, level 0..=100 or -1
    /// for none, and the tick it disappears at.
    osd: Option<(String, i32, u64)>,
    /// (window id, tick) of the last title-bar press, for double-click
    /// maximize.
    last_title: (u32, u64),
    /// Power action waiting for the confirmation dialog (1 shutdown, 2 restart).
    confirm: Option<u8>,
    /// Window open / close animations in flight.
    anims: Vec<Anim>,
    /// a workspace switch sliding in: (start tick, direction +1 / -1)
    ws_anim: Option<(u64, i32)>,
    /// A new shell fading in (start tick).
    shell_anim: Option<u64>,
    /// A better shell offered after a device change: (name, title, why).
    offer: Option<(String, String, String)>,
    /// `shellpack::offers()` last seen.
    offer_seen: u32,
    /// The action center (notifications) is open.
    center_open: bool,
    /// Start-menu search: the query, its results, the highlighted one.
    search: String,
    results: Vec<crate::search::Hit>,
    sel: usize,
    /// The card the gamepad points at in the Start menu (None = mouse only).
    pad_card: Option<usize>,
    /// The window in exclusive full screen, with the geometry and state to
    /// restore.
    fullscreen: Option<(u32, (i32, i32, i32, i32), WinState)>,
    /// The active shell (Sulur S3: `shellpack.rs` picks it) and the shell
    /// generation it came from.
    shell: crate::shellpack::Pack,
    shell_gen: u32,
    /// Tablet / phone / kiosk shell state.
    mob: mobile::Mobile,
    /// The safe area (top, right, bottom, left) of the logical screen (`display::safe_area`).
    safe: (u32, u32, u32, u32),
    /// Tiling mode per workspace, the master column's share of the width
    /// (percent), and each workspace's tile order (window ids, master first).
    tiling: [bool; WORKSPACES as usize],
    /// Per workspace: how tiles are arranged ([`TileLayout`]).
    tile_layout: [TileLayout; WORKSPACES as usize],
    tile_ratio: i32,
    tile_order: [Vec<u32>; WORKSPACES as usize],
    /// Displays beyond the main screen (`displays.rs`; drawn by `wm_displays.rs`).
    extras: Vec<ExtraDisplay>,
}

/// A window ghost moving from one rectangle to another while it fades:
/// opening (grows in, the window itself shows when it ends), closing (shrinks
/// and fades out), minimizing (flies to its taskbar button), restoring (flies
/// back from it).
#[derive(Clone)]
struct Anim {
    id: u32,
    from: (i32, i32, i32, i32),
    to: (i32, i32, i32, i32),
    /// opacity at the start and the end (0..=255)
    alpha: (i32, i32),
    start: u64,
    /// the window is not drawn until the ghost arrives
    opening: bool,
}

/// Length of a window animation (timer ticks, 18.2 per second): ~0.22 s.
const ANIM_TICKS: u64 = 4;
/// Length of a workspace slide: ~0.27 s.
const WS_TICKS: u64 = 5;
/// A shell switch fades in over this many ticks (~0.4 s).
const SHELL_TICKS: u64 = 7;

/// The user's reply to a shell offer, for `shell_poll` (0 = none, else reply + 1):
/// taken outside the WM lock, since answering writes SHELL.CFG.
static OFFER_REPLY: core::sync::atomic::AtomicU8 = core::sync::atomic::AtomicU8::new(0);

/// The shell offer dialog: (panel, [Ya, Selalu, Tidak pernah, Nanti]).
fn offer_rects(width: i32, height: i32, osk_top: Option<i32>) -> ((i32, i32, i32, i32), [(i32, i32, i32, i32); 4]) {
    let w = (width - 24).min(440);
    let h = 196;
    // centred, or above the on-screen keyboard when that is up
    let y = osk_top.map_or((height - h) / 2, |t| ((height - h) / 2).min(t - h - 12).max(8));
    let x = (width - w) / 2;
    let bw = (w - 40 - 3 * 8) / 4;
    let by = y + h - 52;
    let b = |i: i32| (x + 20 + i * (bw + 8), by, bw, 36);
    ((x, y, w, h), [b(0), b(1), b(2), b(3)])
}

fn scaled_rect(r: (i32, i32, i32, i32), pct: i32) -> (i32, i32, i32, i32) {
    let (w, h) = (r.2 * pct / 100, r.3 * pct / 100);
    (r.0 + (r.2 - w) / 2, r.1 + (r.3 - h) / 2, w, h)
}

static WM: Mutex<Option<Wm>> = Mutex::new(None);

pub fn init(width: usize, height: usize) {
    gfx::warm_glyphs();
    *WM.lock() = Some(Wm {
        windows: Vec::new(),
        next_id: 1,
        cursor: (width as i32 / 2, height as i32 / 2),
        active: None,
        scroll_rest: 0,
        drag: Drag::None,
        prev_left: false,
        width: width as i32,
        height: height as i32,
        workspace: 0,
        hover: None,
        capture: None,
        other_capture: None,
        pointer_lock: None,
        lock_buttons: 0,
        touch_target: None,
        touch_claimed: false,
        osk: None,
        osk_shown: false,
        osk_hidden: None,
        search_armed: false,
        osk_lift: None,
        osk_dirty: false,
        pointer_in: None,
        ripple: None,
        frame: 0,
        animations: true,
        rounded: true,
        cursor_scale: 1,
        start_open: false,
        start_cat: 0,
        pending: None,
        pending_power: 0,
        closed_owners: Vec::new(),
        last_icon: (usize::MAX, 0),
        ctx_menu: None,
        ctx_app: None,
        start_page: 0,
        osd: None,
        last_title: (0, 0),
        confirm: None,
        anims: Vec::new(),
        ws_anim: None,
        shell_anim: None,
        tiling: [false; WORKSPACES as usize],
        tile_layout: [TileLayout::MasterStack; WORKSPACES as usize],
        tile_ratio: 55,
        tile_order: Default::default(),
        extras: Vec::new(),
        offer: None,
        offer_seen: 0,
        center_open: false,
        search: String::new(),
        results: Vec::new(),
        sel: 0,
        pad_card: None,
        fullscreen: None,
        shell: crate::shellpack::builtins().into_iter().next().expect("kebun"),
        shell_gen: 0,
        mob: mobile::Mobile::default(),
        safe: crate::display::safe_area(),
    });
}

/// An app the user removed (Pengaturan > Aplikasi, `bz remove`): a
/// package that is not installed. The Start menu, the mobile launchers and
/// the search leave it out until it is installed again.
pub fn app_removed(name: &str) -> bool {
    !name.starts_with('@') && crate::pkg::find(name).is_some() && !crate::pkg::is_installed(name)
}

/// Start-menu category `i`'s entries, without removed apps.
fn cat_apps(i: usize) -> Vec<(&'static str, &'static str)> {
    if i == INSTALLED {
        return crate::bzpkg::shown();
    }
    CATEGORIES[i].apps.iter().copied().filter(|a| !app_removed(a.0)).collect()
}

/// Is `name` one of the apps the image came with a place in the menus for?
pub fn is_built_in(name: &str) -> bool {
    CATEGORIES.iter().flat_map(|c| c.apps).chain(desktop_icons().iter()).any(|a| a.0 == name)
}

/// The label the Start menu / desktop shows for a launch name ("" if none).
pub fn app_label(name: &str) -> &'static str {
    mobile::label_of(name)
}

/// Every Start-menu and desktop entry as (launch name or @action, label):
/// what the global search looks through. Removed apps are left out.
pub fn app_catalog() -> Vec<(&'static str, &'static str)> {
    let mut v: Vec<(&'static str, &'static str)> = Vec::new();
    for i in 0..CATEGORIES.len() {
        v.extend(cat_apps(i));
    }
    v.extend(desktop_icons().iter().copied().filter(|a| !app_removed(a.0)));
    v.extend(CTX_ITEMS.iter().copied().filter(|a| !app_removed(a.0)));
    v
}

/// Does the shell take the keyboard now (the Start menu's search box, the
/// power confirmation)? Then the desktop loop sends keys to `shell_key`.
pub fn takes_keys() -> bool {
    WM.lock().as_ref().is_some_and(|w| w.start_open || w.confirm.is_some() || w.offer.is_some() || w.mob.pin.is_some() || w.home_takes_keys())
}

/// A key for the shell (see `takes_keys`). Returns true when the search
/// query changed (the caller then runs the search and `set_results`).
pub fn shell_key(c: char) -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    if let Some(code) = wm.confirm {
        match c {
            '\n' | '\r' => {
                wm.pending_power = code;
                wm.confirm = None;
            }
            '\u{1b}' => wm.confirm = None,
            _ => {}
        }
        return false;
    }
    if wm.offer.is_some() {
        // Enter = yes, Esc = not now
        match c {
            '\n' | '\r' => wm.answer_offer(1),
            '\u{1b}' => wm.answer_offer(0),
            _ => {}
        }
        return false;
    }
    if wm.mob.pin.is_some() {
        wm.pin_key_char(c);
        return false;
    }
    if let Some(changed) = wm.home_key(c) {
        return changed;
    }
    if !wm.start_open {
        return false;
    }
    let up = char::from_u32(crate::keyboard::NAV_FIRST as u32).unwrap_or('\0');
    let down = char::from_u32(crate::keyboard::NAV_FIRST as u32 + 1).unwrap_or('\0');
    match c {
        '\u{1b}' => {
            wm.close_start();
            false
        }
        '\u{8}' => wm.search.pop().is_some(),
        '\n' | '\r' => {
            if let Some(h) = wm.results.get(wm.sel) {
                wm.pending = Some(h.action.clone());
                wm.close_start();
            }
            false
        }
        c if c == up => {
            wm.sel = wm.sel.saturating_sub(1);
            false
        }
        c if c == down => {
            if wm.sel + 1 < wm.results.len() {
                wm.sel += 1;
            }
            false
        }
        c if !c.is_control() && (c as u32) < crate::keyboard::NAV_FIRST as u32 && wm.search.len() < 40 => {
            wm.search.push(c);
            true
        }
        _ => false,
    }
}

/// A gamepad button for the desktop (see `keyboard::Hotkey::Pad`): Start
/// opens / closes the Start menu (with a program focused only together with
/// Select, so a game keeps its own Start button); in the menu the d-pad moves
/// over the cards, L / R change category, A launches, B closes. Returns true
/// when the screen changed.
pub fn pad_button(b: u8, app_focused: bool, select_held: bool) -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    if wm.confirm.is_some() {
        match b {
            0 => wm.pending_power = wm.confirm.take().unwrap_or(0),
            1 => wm.confirm = None,
            _ => return false,
        }
        return true;
    }
    if wm.offer.is_some() {
        match b {
            0 => wm.answer_offer(1),
            1 => wm.answer_offer(0),
            _ => return false,
        }
        return true;
    }
    if wm.osk_shown && wm.osk.as_ref().is_some_and(|k| k.tv) {
        // a TV keyboard: the d-pad moves its focus, A types, B hides it
        match b {
            16..=19 => wm.osk_remote(b - 16),
            0 => wm.osk_remote(4),
            1 => wm.osk_remote(5),
            _ => return false,
        }
        return true;
    }
    if let Some(changed) = wm.big_pad(b) {
        return changed;
    }
    if !wm.start_open {
        if b == 7 && (!app_focused || select_held) {
            wm.start_open = true;
            wm.ctx_menu = None;
            wm.center_open = false;
            wm.pad_card = Some(0);
            return true;
        }
        return false;
    }
    if !wm.search.is_empty() {
        // the search results: a list
        match b {
            16 => wm.sel = wm.sel.saturating_sub(1),
            17 => {
                if wm.sel + 1 < wm.results.len().min(MAX_RESULTS) {
                    wm.sel += 1;
                }
            }
            0 => {
                if let Some(h) = wm.results.get(wm.sel) {
                    wm.pending = Some(h.action.clone());
                    wm.close_start();
                }
            }
            1 => wm.search.clear(),
            7 => wm.close_start(),
            _ => return false,
        }
        return true;
    }
    let k = CATEGORIES.len();
    let apps = cat_apps(wm.start_cat);
    let n = apps.len();
    let cur = wm.pad_card.unwrap_or(0).min(n.saturating_sub(1));
    match b {
        0 => {
            if let Some(a) = apps.get(cur) {
                wm.pending = Some(String::from(a.0));
            }
            wm.close_start();
        }
        1 | 7 => wm.close_start(),
        4 | 5 => {
            wm.start_cat = if b == 4 { (wm.start_cat + k - 1) % k } else { (wm.start_cat + 1) % k };
            wm.pad_card = Some(0);
        }
        16 => wm.pad_card = Some(if cur >= 3 { cur - 3 } else { cur }),
        17 => wm.pad_card = Some(if cur + 3 < n { cur + 3 } else { cur }),
        18 => {
            // left past the first column = the previous category
            if cur % 3 == 0 {
                wm.start_cat = (wm.start_cat + k - 1) % k;
                wm.pad_card = Some(0);
            } else {
                wm.pad_card = Some(cur - 1);
            }
        }
        19 => {
            if cur % 3 == 2 || cur + 1 >= n {
                wm.start_cat = (wm.start_cat + 1) % k;
                wm.pad_card = Some(0);
            } else {
                wm.pad_card = Some(cur + 1);
            }
        }
        _ => return false,
    }
    // the page with the chosen card
    wm.start_page = wm.pad_card.unwrap_or(0) / SM_PAGE;
    true
}

/// Self-test of the pad launcher: Start opens the menu (not with a program
/// focused unless Select is held), R moves to the next category, the d-pad
/// walks the cards, A queues the card's launch and closes the menu, B closes.
pub fn pad_self_test() -> bool {
    if WM.lock().is_none() {
        crate::println!("[gamepad] pad launcher: no window manager, skipped");
        return true;
    }
    let state = || {
        let g = WM.lock();
        let w = g.as_ref().unwrap();
        (w.start_open, w.start_cat, w.pad_card, w.pending.clone())
    };
    let saved_pending = WM.lock().as_mut().unwrap().pending.take();
    let mut ok = true;
    ok &= !pad_button(7, true, false) && !state().0; // a game keeps its Start
    ok &= pad_button(7, true, true) && state().0 && state().2 == Some(0);
    let cat0 = state().1;
    pad_button(5, false, false);
    let cat1 = state().1;
    ok &= cat1 == (cat0 + 1) % CATEGORIES.len();
    pad_button(19, false, false); // card 1
    pad_button(17, false, false); // card 4 when there is one, else 1
    let card = state().2.unwrap_or(99);
    let apps1 = cat_apps(cat1);
    let n = apps1.len();
    ok &= card == if n > 4 { 4 } else { 1 };
    pad_button(0, false, false);
    let (open, _, _, launched) = state();
    ok &= !open && card < n && launched.as_deref() == Some(apps1[card.min(n - 1)].0);
    let launched = launched.unwrap_or_default();
    pad_button(7, false, false);
    pad_button(1, false, false);
    ok &= !state().0;
    {
        let mut g = WM.lock();
        let w = g.as_mut().unwrap();
        w.pending = saved_pending;
        w.start_cat = 0;
    }
    if ok {
        crate::println!("MILESTONE: PAD LAUNCHER OK (Start opens the menu, L/R + d-pad move, A launched {}, B closes)", launched);
    } else {
        crate::println!("[gamepad] FAIL: pad launcher (category {} -> {}, card {})", cat0, cat1, card);
    }
    ok
}

/// The Super (Windows) key: open the Start menu with its search box ready
/// for typing, or close it. Not while a full-screen program has the screen
/// or the power confirmation is up. Returns true when the menu changed.
pub fn toggle_start() -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    if wm.confirm.is_some() || wm.fs_window().is_some() || wm.layout() == Layout::Kiosk {
        return false;
    }
    if wm.start_open {
        wm.close_start();
    } else {
        wm.start_open = true;
        wm.ctx_menu = None;
        wm.center_open = false;
        wm.search.clear();
        wm.results.clear();
        wm.sel = 0;
    }
    true
}

/// The Start menu's search query.
pub fn search_text() -> String {
    WM.lock().as_ref().map(|w| w.search.clone()).unwrap_or_default()
}

/// Results for the current query (computed by the desktop loop, outside the
/// window-manager lock: the search reads the disk).
pub fn set_results(results: Vec<crate::search::Hit>) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.results = results;
        wm.sel = 0;
    }
}

/// Open or close the action center.
pub fn toggle_center() {
    if let Some(wm) = WM.lock().as_mut() {
        wm.center_open = !wm.center_open;
        wm.start_open = false;
        if wm.center_open {
            crate::notify::mark_all_read();
        }
    }
}

/// WIN_CTL (see `bz_abi::win_ctl`): full screen, shared-memory surfaces,
/// vblank waits. `a0` = op | window id << 8. The window must belong to the
/// caller (kernel callers may use any).
pub fn win_ctl(a0: u64, a1: u64) -> u64 {
    use bz_abi::{syserr, win_ctl as op};
    let opn = a0 & 0xFF;
    let id = (a0 >> 8) as u32;
    match opn {
        op::VSYNC_WAIT => return crate::vsync::wait(),
        op::VSYNC_INFO => return crate::vsync::info(),
        _ => {}
    }
    let caller = crate::aspace::current_id();
    if opn == op::EVENT_AGE {
        let g = WM.lock();
        let Some(w) = g.as_ref().and_then(|wm| wm.windows.iter().find(|w| w.id == id && (caller == 0 || w.owner == caller))) else {
            return syserr::INVAL;
        };
        return crate::arch::cpu::nanos().saturating_sub(w.event_taken);
    }
    if opn == op::POINTER_LOCK {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        if !wm.windows.iter().any(|w| w.id == id && (caller == 0 || w.owner == caller)) {
            return syserr::INVAL;
        }
        if a1 != 0 {
            wm.pointer_lock = Some(id);
            wm.lock_buttons = 0;
        } else if wm.pointer_lock == Some(id) {
            wm.pointer_lock = None;
        }
        return 0;
    }
    if opn == op::TEXT_INPUT {
        if a1 > bz_abi::text_input::URL {
            return syserr::INVAL;
        }
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.text_input = a1;
        wm.osk_sync();
        return (wm.osk_shown && wm.osk_request().is_some_and(|r| r.0 == id)) as u64;
    }
    if opn == op::TOUCH {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.touch = a1 != 0;
        return 0;
    }
    if opn == op::BUTTONS {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.buttons = a1 != 0;
        return 0;
    }
    if opn == op::EVENTS {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.wants = a1;
        return 0;
    }
    if opn == op::CURSOR {
        if a1 >= bz_abi::cursor::COUNT {
            return syserr::INVAL;
        }
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let before = wm.pointer_look();
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.cursor = a1 as u8;
        if wm.pointer_look() != before {
            POINTER_CHANGED.store(true, core::sync::atomic::Ordering::Relaxed);
        }
        return 0;
    }
    if opn == op::CLOSE_EVENTS {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.close_events = a1 != 0;
        return 0;
    }
    if opn == op::RESIZABLE {
        let mut g = WM.lock();
        let Some(wm) = g.as_mut() else { return syserr::INVAL };
        let Some(w) = wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller)) else {
            return syserr::INVAL;
        };
        w.resizable = a1 != 0;
        wm.sync_client(id);
        let w = wm.windows.iter().find(|w| w.id == id).unwrap();
        return match &w.canvas {
            Some(c) => {
                let c = c.lock();
                c.w as u64 | (c.h as u64) << 16
            }
            None => syserr::INVAL,
        };
    }
    let canvas = {
        let g = WM.lock();
        let Some(wm) = g.as_ref() else { return syserr::INVAL };
        match wm.windows.iter().find(|w| w.id == id && (caller == 0 || w.owner == caller)).and_then(|w| w.canvas.clone()) {
            Some(c) => c,
            None => return syserr::INVAL,
        }
    };
    match opn {
        op::FULLSCREEN => set_fullscreen(id, a1 != 0),
        op::SURFACE => create_surface(&canvas),
        op::SURFACE_PRESENT => {
            let mut c = canvas.lock();
            match c.surface.as_mut() {
                Some(s) => {
                    s.shown = (a1 & 1) as usize;
                    c.gen += 1;
                    0
                }
                None => syserr::INVAL,
            }
        }
        op::SURFACE_SIZE => {
            let c = canvas.lock();
            c.w as u64 | (c.h as u64) << 16
        }
        _ => syserr::NOSYS,
    }
}

/// Map two client-sized buffers into the caller and show them from then on.
fn create_surface(canvas: &SharedCanvas) -> u64 {
    let (w, h, existing) = {
        let c = canvas.lock();
        (c.w, c.h, c.surface.as_ref().map(|s| s.va))
    };
    if let Some(va) = existing {
        return va;
    }
    let buf_bytes = ((w as usize * h as usize * 4) + 4095) & !4095;
    let Some((va, frames)) = crate::memory::user_map_shared((2 * buf_bytes / 4096) as u64) else {
        return bz_abi::syserr::INVAL;
    };
    let mut c = canvas.lock();
    c.surface = Some(Surface { frames, buf_bytes, shown: 0, va });
    c.gen += 1;
    va
}

/// Give a canvas a new size, keeping the overlapping top-left part of what
/// it showed (the program redraws the rest). False when nothing changed, when
/// there is no memory for it or when the canvas has a surface (whose buffers
/// keep their size).
fn resize_canvas(canvas: &SharedCanvas, cw: i32, ch: i32) -> bool {
    let mut c = canvas.lock();
    if (c.w == cw && c.h == ch) || c.surface.is_some() || cw <= 0 || ch <= 0 {
        return false;
    }
    let (ow, oh) = (c.w, c.h);
    let copy = |old: &[u32]| {
        let mut v: Vec<u32> = Vec::new();
        v.try_reserve_exact((cw * ch) as usize).ok()?;
        v.resize((cw * ch) as usize, 0);
        let (mw, mh) = (ow.min(cw) as usize, oh.min(ch) as usize);
        for y in 0..mh {
            let (src, dst) = (y * ow as usize, y * cw as usize);
            if src + mw <= old.len() {
                v[dst..dst + mw].copy_from_slice(&old[src..src + mw]);
            }
        }
        Some(v)
    };
    let Some(pixels) = copy(&c.pixels) else { return false };
    let front = match c.front.as_ref() {
        Some(f) => match copy(f) {
            Some(f) => Some(f),
            None => return false,
        },
        None => None,
    };
    c.pixels = pixels;
    c.front = front;
    c.w = cw;
    c.h = ch;
    c.gen += 1;
    true
}

/// Exclusive full screen for window `id` on / off. Returns the client size.
pub fn set_fullscreen(id: u32, on: bool) -> u64 {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return bz_abi::syserr::INVAL };
    let (sw, sh) = (wm.width, wm.height);
    let Some(idx) = wm.windows.iter().position(|w| w.id == id) else { return bz_abi::syserr::INVAL };
    let Some(canvas) = wm.windows[idx].canvas.clone() else { return bz_abi::syserr::INVAL };
    if canvas.lock().surface.is_some() {
        return bz_abi::syserr::INVAL; // a surface keeps its size: go full screen first
    }
    let resize = |cw: i32, ch: i32| {
        resize_canvas(&canvas, cw, ch);
    };
    if on {
        if let Some((other, _, _)) = wm.fullscreen {
            if other != id {
                drop(g);
                set_fullscreen(other, false);
                return set_fullscreen(id, true);
            }
        }
        if wm.fullscreen.is_none() {
            let w = &wm.windows[idx];
            wm.fullscreen = Some((id, (w.x, w.y, w.w, w.h), w.state));
        }
        let w = &mut wm.windows[idx];
        // the client area covers the screen; frame and title lie outside it
        w.x = -BORDER;
        w.y = -(BORDER + TITLE_H);
        w.w = sw + 2 * BORDER;
        w.h = sh + TITLE_H + 2 * BORDER;
        w.state = WinState::Normal;
        w.workspace = wm.workspace;
        resize(sw, sh);
        wm.focus(id);
        wm.start_open = false;
        wm.center_open = false;
        wm.ctx_menu = None;
        crate::println!("[wm] window {} in full screen ({}x{})", id, sw, sh);
        sw as u64 | (sh as u64) << 16
    } else {
        let Some((fid, (x, y, ww, wh), state)) = wm.fullscreen else {
            let c = canvas.lock();
            return c.w as u64 | (c.h as u64) << 16;
        };
        if fid != id {
            return bz_abi::syserr::INVAL;
        }
        wm.fullscreen = None;
        let w = &mut wm.windows[idx];
        w.x = x;
        w.y = y;
        w.w = ww;
        w.h = wh;
        w.state = state;
        let (cw, ch) = ((ww - 2 * BORDER).max(1), (wh - TITLE_H - 2 * BORDER).max(1));
        resize(cw, ch);
        cw as u64 | (ch as u64) << 16
    }
}

/// The window in full screen now, if any (tests, `gpu`).
pub fn fullscreen_window() -> Option<u32> {
    WM.lock().as_ref().and_then(|w| w.fs_window().map(|w| w.id))
}

/// Process `space` is going away: windows showing its surfaces keep the
/// last frame in their own pixels and stop reading its memory (the frames
/// are freed with the address space).
pub fn detach_surfaces(space: u64) {
    let canvases: Vec<SharedCanvas> = {
        let g = WM.lock();
        let Some(wm) = g.as_ref() else { return };
        wm.windows.iter().filter(|w| w.owner == space).filter_map(|w| w.canvas.clone()).collect()
    };
    for c in canvases {
        let mut c = c.lock();
        if let Some(s) = c.surface.take() {
            let w = c.w;
            let mut px = vec![0u32; (c.w * c.h) as usize];
            for row in 0..c.h as usize {
                s.copy_row(w, row, 0, &mut px[row * w as usize..(row + 1) * w as usize]);
            }
            c.pixels = px;
            c.front = None;
            c.gen += 1;
        }
    }
}

/// Is the power confirmation dialog up? (tests)
pub fn confirm_pending() -> Option<u8> {
    WM.lock().as_ref().and_then(|w| w.confirm)
}

/// Window animations in flight (tests).
pub fn animations_running() -> usize {
    WM.lock().as_ref().map_or(0, |w| w.anims.len())
}

/// The power confirmation dialog: (panel, confirm button, cancel button).
fn confirm_rects(width: i32, height: i32) -> ((i32, i32, i32, i32), (i32, i32, i32, i32), (i32, i32, i32, i32)) {
    let (w, h) = (380, 150);
    let (x, y) = ((width - w) / 2, (height - TASKBAR_H - h) / 2);
    let ok = (x + w - 20 - 130, y + h - 50, 130, 32);
    let cancel = (x + w - 20 - 130 - 12 - 100, y + h - 50, 100, 32);
    ((x, y, w, h), ok, cancel)
}

/// The tray's network icon: a screen for a cable, signal bars for Wi-Fi, a
/// dimmed screen with a red mark when only the loopback is up.
fn draw_net_icon(canvas: &mut Canvas, th: &theme::Theme, (x, y, w, h): (i32, i32, i32, i32), hover: bool, glass: bool) {
    if hover {
        fill_rounded(canvas, x, y, w, h, 6, shift(th.taskbar_bg, 18));
    }
    let on = if glass { crate::theme::LICHEN } else { th.text };
    let kind = crate::net::link_kind();
    let (mx, my) = (x + w / 2, y + h / 2);
    if kind == crate::net::link::WIRELESS {
        // four signal bars, rising left to right
        for i in 0..4 {
            let bh = 4 + i * 3;
            canvas.fill_rect(mx - 8 + i * 4, my + 7 - bh, 3, bh, on);
        }
        return;
    }
    let c = if kind == crate::net::link::WIRED { on } else { darken(on, 90) };
    // the screen: a frame, a stand and a foot
    canvas.fill_rect(mx - 8, my - 7, 16, 2, c);
    canvas.fill_rect(mx - 8, my + 3, 16, 2, c);
    canvas.fill_rect(mx - 8, my - 7, 2, 12, c);
    canvas.fill_rect(mx + 6, my - 7, 2, 12, c);
    canvas.fill_rect(mx - 1, my + 5, 2, 2, c);
    canvas.fill_rect(mx - 4, my + 7, 8, 2, c);
    if kind == crate::net::link::NONE {
        let red = gfx::rgb(0xE0, 0x48, 0x3B);
        fill_rounded(canvas, mx + 3, my, 9, 9, 4, red);
        let white = gfx::rgb(0xFF, 0xFF, 0xFF);
        canvas.draw_line(mx + 5, my + 2, mx + 9, my + 6, white);
        canvas.draw_line(mx + 9, my + 2, mx + 5, my + 6, white);
    }
}

/// The tray's notification bell (left of the date and time).
fn bell_rect(width: i32, height: i32) -> (i32, i32, i32, i32) {
    let (cx0, _) = clock_area(width);
    (cx0 - 34, height - TASKBAR_H + 5, 30, TASKBAR_H - 10)
}

/// The tray's network icon (left of the bell): opens Jaringan.
fn net_rect(width: i32, height: i32) -> (i32, i32, i32, i32) {
    let (bx, by, _, bh) = bell_rect(width, height);
    (bx - 32, by, 30, bh)
}

/// The action center panel above the tray.
fn center_rect(width: i32, height: i32) -> (i32, i32, i32, i32) {
    let w = 360;
    let h = (height - TASKBAR_H - 16).min(470);
    (width - w - 8, height - TASKBAR_H - 8 - h, w, h)
}

const CENTER_CARD_H: i32 = 66;

fn center_clear_rect(width: i32, height: i32) -> (i32, i32, i32, i32) {
    let (x, y, w, _) = center_rect(width, height);
    (x + w - 16 - 110, y + 12, 110, 26)
}

/// Card `i` of the action center (newest first).
fn center_card_rect(width: i32, height: i32, i: usize) -> (i32, i32, i32, i32) {
    let (x, y, w, _) = center_rect(width, height);
    (x + 12, y + 52 + i as i32 * (CENTER_CARD_H + 6), w - 24, CENTER_CARD_H)
}

fn center_cards(width: i32, height: i32) -> usize {
    let (_, _, _, h) = center_rect(width, height);
    ((h - 60) / (CENTER_CARD_H + 6)).max(0) as usize
}

/// The toast in the top-right corner.
fn toast_rect(width: i32) -> (i32, i32, i32, i32) {
    (width - 352, 12, 340, 74)
}

/// Search box in the Start menu's header.
fn search_box_rect(height: i32) -> (i32, i32, i32, i32) {
    let (x, y) = menu_origin(height);
    (x + 150, y + 9, 230, 28)
}

/// Result row `i` in the Start menu (search mode).
fn result_rect(height: i32, i: usize) -> (i32, i32, i32, i32) {
    let (x, y) = menu_origin(height);
    (x + SM_RAIL_W + 12, y + SM_HDR + 12 + i as i32 * 44, SM_W - SM_RAIL_W - 24, 40)
}
const MAX_RESULTS: usize = 9;

/// How long the on-screen display stays (timer ticks, 18.2 per second).
const OSD_TICKS: u64 = 27;

/// Show the on-screen display: a line of text and, when `level` is 0..=100,
/// a bar (volume). It goes away by itself (`osd_tick`).
pub fn show_osd(text: &str, level: i32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.osd = Some((String::from(text), level, crate::interrupts::ticks() + OSD_TICKS));
    }
}

/// Hide an expired display; true when one went away (the scene changed).
pub fn osd_tick(now: u64) -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    if wm.osd.as_ref().is_some_and(|o| now >= o.2) {
        wm.osd = None;
        return true;
    }
    false
}

/// The display's text, if one is up (tests).
pub fn osd_text() -> Option<String> {
    WM.lock().as_ref().and_then(|w| w.osd.as_ref().map(|o| o.0.clone()))
}

/// The desktop as it is now, composed into a new buffer (0x00RRGGBB, no
/// pointer): what a screenshot saves.
pub fn snapshot() -> Option<(Vec<u32>, usize, usize)> {
    let (w, h) = {
        let g = WM.lock();
        let wm = g.as_ref()?;
        (wm.width as usize, wm.height as usize)
    };
    let mut buf = vec![0u32; w * h];
    compose_scene(&mut buf, w, h)?;
    Some((buf, w, h))
}

/// Drain a pending app-launch requested from the desktop shell (start menu /
/// desktop icon). The desktop loop calls this and runs the app.
pub fn take_pending_launch() -> Option<String> {
    WM.lock().as_mut().and_then(|wm| wm.pending.take())
}

/// Drain the owners of windows the user has closed since the last call.
pub fn take_closed_owners() -> Vec<u64> {
    WM.lock().as_mut().map(|wm| core::mem::take(&mut wm.closed_owners)).unwrap_or_default()
}

/// Reassign window `id` to process `owner` (kernel self-tests).
pub fn set_window_owner(id: u32, owner: u64) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.owner = owner;
        }
    }
}

/// Remove every window whose owning program has exited — the boot demos leave
/// their final frames behind, and a frozen window (a "monitor" stuck at
/// "Uptime 6s") misinforms. Kernel windows (owner 0: Welcome, Terminal, …)
/// stay. Returns how many were removed.
pub fn close_orphan_windows() -> usize {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    let before = wm.windows.len();
    let gone: Vec<(u32, (i32, i32, i32, i32))> = wm
        .windows
        .iter()
        .filter(|w| !(w.owner == 0 || crate::process::is_alive(w.owner)) && w.workspace == wm.workspace && w.state != WinState::Minimized)
        .map(|w| (w.id, (w.x, w.y, w.w, w.h)))
        .collect();
    wm.windows.retain(|w| w.owner == 0 || crate::process::is_alive(w.owner));
    for (id, r) in gone {
        wm.animate(id, r, false);
    }
    before - wm.windows.len()
}

/// Close every window of the current workspace except the terminal, as if
/// its close button was pressed (a live owner left without windows is ended
/// by `app::reap_closed_windows`). Returns how many were closed.
pub fn close_workspace_windows() -> usize {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    let ws = wm.workspace;
    let ids: Vec<u32> = wm
        .windows
        .iter()
        .filter(|w| w.workspace == ws && w.title != "Terminal" && !w.title.starts_with("widget:"))
        .map(|w| w.id)
        .collect();
    for &id in &ids {
        wm.press_button(id, TitleButton::Close);
    }
    ids.len()
}

/// Arrange the windows of the current workspace side by side (shelf packing,
/// left to right, wrapping into rows) right of the desktop icons and above the
/// taskbar, keeping each window's size; z-order is unchanged. Maximized and
/// minimized windows and widget-board windows are left alone. Returns how
/// many windows were moved.
pub fn tile() -> usize {
    const GAP: i32 = 12;
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    let ws = wm.workspace;
    let (left, top) = (ICON_W + 2 * GAP, GAP);
    let right = wm.width - GAP;
    let bottom = wm.height - TASKBAR_H - GAP;
    let (mut x, mut y, mut row_h, mut moved) = (left, top, 0, 0);
    for win in wm.windows.iter_mut() {
        if win.workspace != ws || win.state != WinState::Normal || win.title.starts_with("widget:") {
            continue;
        }
        if x > left && x + win.w > right {
            x = left;
            y += row_h + GAP;
            row_h = 0;
        }
        let ny = y.min((bottom - win.h).max(top));
        (win.x, win.y) = (x, ny);
        win.saved = (win.x, win.y, win.w, win.h);
        x += win.w + GAP;
        row_h = row_h.max(win.h);
        moved += 1;
    }
    moved
}

/// Gap between tiles and around them, in pixels.
const TILE_GAP: i32 = 8;

impl Wm {
    /// Does tiling arrange window `w`? Normal windows of the current
    /// workspace that can take any size: kernel windows, and program windows
    /// that opted into RESIZABLE. Widgets and fixed-size programs float.
    fn tiles(&self, w: &Window) -> bool {
        w.workspace == self.workspace
            && w.x + w.w / 2 < self.width
            && w.state == WinState::Normal
            && !w.title.starts_with("widget:")
            && (w.canvas.is_none() || w.resizable)
    }

    /// The area tiles share: right of the desktop icons, above the taskbar.
    fn tile_area(&self) -> (i32, i32, i32, i32) {
        let left = ICON_W + 2 * TILE_GAP;
        (left, TILE_GAP, self.width - left - TILE_GAP, self.height - TASKBAR_H - 2 * TILE_GAP)
    }

    /// The slots of `n` tiles in the workspace's layout. Master-stack: one
    /// window = the whole area; else the master takes `tile_ratio` % of the
    /// width on the left and the rest share the right column top to bottom.
    /// Grid: columns = ceil(sqrt(n)), rows filled left to right, the last
    /// row's cells widened to fill it. Monocle: every tile fills the area
    /// (the focused one is on top).
    fn tile_rects(&self, n: usize) -> Vec<(i32, i32, i32, i32)> {
        let (x, y, w, h) = self.tile_area();
        if n == 0 {
            return Vec::new();
        }
        let layout = self.tile_layout[self.workspace as usize];
        if n == 1 || layout == TileLayout::Monocle {
            return alloc::vec![(x, y, w, h); n];
        }
        if layout == TileLayout::Grid {
            let mut cols = 1i32;
            while cols * cols < n as i32 {
                cols += 1;
            }
            let rows = (n as i32 + cols - 1) / cols;
            let rh = (h - (rows - 1) * TILE_GAP) / rows;
            let mut v = Vec::with_capacity(n);
            for r in 0..rows {
                let in_row = (n as i32 - r * cols).min(cols);
                let cw = (w - (in_row - 1) * TILE_GAP) / in_row;
                let top = y + r * (rh + TILE_GAP);
                let height = if r == rows - 1 { y + h - top } else { rh };
                for c in 0..in_row {
                    let left = x + c * (cw + TILE_GAP);
                    let width = if c == in_row - 1 { x + w - left } else { cw };
                    v.push((left, top, width, height));
                }
            }
            return v;
        }
        let mw = (w - TILE_GAP) * self.tile_ratio.clamp(20, 80) / 100;
        let mut v = alloc::vec![(x, y, mw, h)];
        let (sx, sw) = (x + mw + TILE_GAP, w - mw - TILE_GAP);
        let k = (n - 1) as i32;
        let each = (h - (k - 1) * TILE_GAP) / k;
        for i in 0..k {
            let top = y + i * (each + TILE_GAP);
            let height = if i == k - 1 { y + h - top } else { each };
            v.push((sx, top, sw, height));
        }
        v
    }

    /// Bring the current workspace's tiles in line with the layout. Returns
    /// true when a window moved. The order keeps windows where they were;
    /// new ones join the end, gone ones drop out. A window found away from
    /// its slot after a drag (the user moved it) moves to the slot under its
    /// centre, the others shift.
    fn retile(&mut self) -> bool {
        let ws = self.workspace as usize;
        if !self.tiling[ws] || self.layout() != Layout::Desktop || self.fullscreen.is_some() || !matches!(self.drag, Drag::None) {
            return false;
        }
        let ids: Vec<u32> = self.windows.iter().filter(|w| self.tiles(w)).map(|w| w.id).collect();
        let mut order: Vec<u32> = self.tile_order[ws].iter().copied().filter(|id| ids.contains(id)).collect();
        let mut fresh: Vec<u32> = ids.iter().copied().filter(|id| !order.contains(id)).collect();
        fresh.sort();
        order.extend(fresh);
        let rects = self.tile_rects(order.len());
        // a dragged window: dropped into another slot? (monocle has one slot)
        let monocle = self.tile_layout[ws] == TileLayout::Monocle;
        if let Some(pos) = order.iter().position(|id| {
            if monocle {
                return false;
            }
            let w = self.windows.iter().find(|w| w.id == *id).unwrap();
            let r = rects[order.iter().position(|o| o == id).unwrap()];
            (w.x, w.y) != (r.0, r.1) && (w.w, w.h) == (r.2, r.3)
        }) {
            let id = order[pos];
            let w = self.windows.iter().find(|w| w.id == id).unwrap();
            let (cx, cy) = (w.x + w.w / 2, w.y + w.h / 2);
            if let Some(to) = rects.iter().position(|r| cx >= r.0 && cx < r.0 + r.2 && cy >= r.1 && cy < r.1 + r.3) {
                let id = order.remove(pos);
                order.insert(to.min(order.len()), id);
            }
        }
        let mut moved = false;
        for (i, id) in order.iter().enumerate() {
            let r = rects[i];
            let Some(w) = self.windows.iter_mut().find(|w| w.id == *id) else { continue };
            if (w.x, w.y, w.w, w.h) != r {
                (w.x, w.y, w.w, w.h) = r;
                w.saved = r;
                moved = true;
                self.sync_client(*id);
            }
        }
        self.tile_order[ws] = order;
        moved
    }
}

/// How the tiles of a workspace are arranged.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum TileLayout {
    /// One main window on the left, the others stacked on the right.
    MasterStack,
    /// Equal cells, as square as the count allows.
    Grid,
    /// Every window fills the area; the focused one shows.
    Monocle,
}

impl TileLayout {
    pub const ALL: [TileLayout; 3] = [TileLayout::MasterStack, TileLayout::Grid, TileLayout::Monocle];

    pub fn name(self) -> &'static str {
        match self {
            TileLayout::MasterStack => "master",
            TileLayout::Grid => "grid",
            TileLayout::Monocle => "monocle",
        }
    }

    pub fn label(self) -> &'static str {
        match self {
            TileLayout::MasterStack => "utama + tumpukan",
            TileLayout::Grid => "kisi",
            TileLayout::Monocle => "satu penuh",
        }
    }

    pub fn parse(s: &str) -> Option<TileLayout> {
        Some(match s {
            "master" | "master-stack" | "utama" | "tumpuk" => TileLayout::MasterStack,
            "grid" | "kisi" => TileLayout::Grid,
            "monocle" | "penuh" | "max" => TileLayout::Monocle,
            _ => return None,
        })
    }

    fn index(self) -> u8 {
        TileLayout::ALL.iter().position(|l| *l == self).unwrap_or(0) as u8
    }
}

/// The current workspace's tile layout.
pub fn tile_layout() -> TileLayout {
    WM.lock().as_ref().map_or(TileLayout::MasterStack, |w| w.tile_layout[w.workspace as usize])
}

/// Set the current workspace's tile layout (`None` = the next one) and
/// arrange its windows. Returns the layout now in force.
pub fn set_tile_layout(l: Option<TileLayout>) -> TileLayout {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return TileLayout::MasterStack };
    let ws = wm.workspace as usize;
    let next = l.unwrap_or_else(|| TileLayout::ALL[(wm.tile_layout[ws].index() as usize + 1) % TileLayout::ALL.len()]);
    wm.tile_layout[ws] = next;
    wm.retile();
    next
}

/// For DESKTOP.CFG: two bits per workspace (the layout index).
pub fn tile_layouts_state() -> u32 {
    WM.lock().as_ref().map_or(0, |w| w.tile_layout.iter().enumerate().fold(0u32, |m, (i, l)| m | (l.index() as u32) << (2 * i)))
}

pub fn set_tile_layouts_state(bits: u32) {
    if let Some(wm) = WM.lock().as_mut() {
        for i in 0..wm.tile_layout.len() {
            wm.tile_layout[i] = TileLayout::ALL.get((bits >> (2 * i) & 3) as usize).copied().unwrap_or(TileLayout::MasterStack);
        }
    }
}

/// Tiling on a copy of the live window manager (canvases dropped, so no
/// program sees a resize): three windows tile master + two stacked without
/// overlap inside the area, a window dragged onto the master's slot becomes
/// the master, the ratio moves the split, a fourth window joins the stack,
/// a minimized one leaves it, and tiling off leaves windows where they are.
fn tiling_self_test() -> bool {
    let Some(mut wm) = WM.lock().clone() else { return true };
    wm.fullscreen = None;
    wm.drag = Drag::None;
    wm.workspace = WORKSPACES - 1;
    wm.windows.retain(|w| w.workspace != wm.workspace);
    let ws = wm.workspace;
    let mk = |id: u32, x: i32| {
        let mut w = Window::new(id, alloc::format!("ubin {}", id), x, 60, 300, 200);
        w.workspace = ws;
        w
    };
    for (i, id) in [9001u32, 9002, 9003].iter().enumerate() {
        wm.windows.push(mk(*id, 200 + 40 * i as i32));
    }
    let rect = |wm: &Wm, id: u32| wm.windows.iter().find(|w| w.id == id).map(|w| (w.x, w.y, w.w, w.h)).unwrap();
    let mut fails: Vec<&str> = Vec::new();
    wm.tiling[ws as usize] = true;
    wm.retile();
    let area = wm.tile_area();
    let r: Vec<_> = [9001, 9002, 9003].iter().map(|&id| rect(&wm, id)).collect();
    let inside = r.iter().all(|q| q.0 >= area.0 && q.1 >= area.1 && q.0 + q.2 <= area.0 + area.2 && q.1 + q.3 <= area.1 + area.3);
    let disjoint = (0..3).all(|i| (0..3).all(|j| i == j || r[i].0 + r[i].2 <= r[j].0 || r[j].0 + r[j].2 <= r[i].0 || r[i].1 + r[i].3 <= r[j].1 || r[j].1 + r[j].3 <= r[i].1));
    if !(inside && disjoint && r[0].3 == area.3 && r[1].0 == r[2].0 && r[0].2 > r[1].2) {
        fails.push("layout");
    }
    // drag the third onto the master's slot
    if let Some(w) = wm.windows.iter_mut().find(|w| w.id == 9003) {
        (w.x, w.y) = (area.0 + 10, area.1 + 10);
    }
    wm.retile();
    if wm.tile_order[ws as usize].first() != Some(&9003) || rect(&wm, 9003) != r[0] {
        fails.push("drag to master");
    }
    wm.tile_ratio = 40;
    wm.retile();
    let m = rect(&wm, 9003);
    if m.2 != (area.2 - TILE_GAP) * 40 / 100 {
        fails.push("ratio");
    }
    wm.windows.push(mk(9004, 500));
    wm.retile();
    let s4 = rect(&wm, 9004);
    if s4.0 != m.0 + m.2 + TILE_GAP || wm.tile_order[ws as usize].len() != 4 {
        fails.push("new window joins the stack");
    }
    if let Some(w) = wm.windows.iter_mut().find(|w| w.id == 9001) {
        w.state = WinState::Minimized;
    }
    wm.retile();
    if wm.tile_order[ws as usize].contains(&9001) {
        fails.push("minimized leaves");
    }
    // keyboard: focus walks the order, a move swaps with the neighbour
    let order = wm.tile_order[ws as usize].clone();
    let top = |wm: &Wm| wm.windows.iter().rev().find(|w| wm.tiles(w)).map(|w| w.id);
    let first = top(&wm);
    let next = wm.tile_focus_step(1);
    let i = first.and_then(|f| order.iter().position(|&o| o == f)).unwrap_or(0);
    if next != Some(order[(i + 1) % order.len()]) || top(&wm) != next {
        fails.push("focus next");
    }
    let back = wm.tile_focus_step(-1);
    if back != first {
        fails.push("focus previous");
    }
    let moved = wm.tile_move_step(1);
    let after = wm.tile_order[ws as usize].clone();
    if moved != first || after.get((i + 1) % order.len()) != first.as_ref() || after.len() != order.len() {
        fails.push("move");
    }
    // grid: four tiles in 2 x 2 equal cells, five = 3 + 2 with the last row widened
    wm.tile_layout[ws as usize] = TileLayout::Grid;
    if let Some(w) = wm.windows.iter_mut().find(|w| w.id == 9001) {
        w.state = WinState::Normal;
    }
    wm.retile();
    let g: Vec<_> = wm.tile_order[ws as usize].clone().iter().map(|&id| rect(&wm, id)).collect();
    let grid_ok = g.len() == 4
        && g[0].1 == g[1].1
        && g[2].1 == g[3].1
        && g[0].0 == g[2].0
        && g[0].2 == g[2].2
        && g[2].1 > g[0].1
        && (0..4).all(|i| (0..4).all(|j| i == j || g[i].0 + g[i].2 <= g[j].0 || g[j].0 + g[j].2 <= g[i].0 || g[i].1 + g[i].3 <= g[j].1 || g[j].1 + g[j].3 <= g[i].1));
    wm.windows.push(mk(9005, 520));
    wm.retile();
    let g5: Vec<_> = wm.tile_order[ws as usize].clone().iter().map(|&id| rect(&wm, id)).collect();
    let five_ok = g5.len() == 5 && g5[3].1 == g5[4].1 && g5[3].2 > g5[0].2 && g5[4].0 + g5[4].2 == area.0 + area.2;
    if !(grid_ok && five_ok) {
        fails.push("grid");
    }
    // monocle: every tile is the whole area; focus moves the top window
    wm.tile_layout[ws as usize] = TileLayout::Monocle;
    wm.retile();
    let all_full = wm.tile_order[ws as usize].clone().iter().all(|&id| rect(&wm, id) == area);
    let shown = wm.tile_focus_step(1);
    let on_top = wm.windows.iter().rev().find(|w| wm.tiles(w)).map(|w| w.id);
    if !(all_full && shown.is_some() && on_top == shown) {
        fails.push("monocle");
    }
    wm.tile_layout[ws as usize] = TileLayout::MasterStack;
    wm.tiling[ws as usize] = false;
    let before = rect(&wm, 9002);
    wm.retile();
    if rect(&wm, 9002) != before {
        fails.push("off");
    }
    crate::println!(
        "[wm] tiling: master-stack, drag-to-slot, ratio, join/leave, keyboard focus/move, grid, monocle{}",
        if fails.is_empty() { alloc::string::String::new() } else { alloc::format!(" -- FAILED: {}", fails.join(", ")) }
    );
    fails.is_empty()
}

/// Turn tiling on/off for the current workspace (`Some`), or toggle it
/// (`None`). Returns the new state. Windows are arranged at once.
pub fn set_tiling(on: Option<bool>) -> bool {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    let ws = wm.workspace as usize;
    let state = on.unwrap_or(!wm.tiling[ws]);
    wm.tiling[ws] = state;
    if state {
        wm.retile();
    }
    state
}

/// Is tiling on for the current workspace? And the master share (percent).
pub fn tiling() -> (bool, i32) {
    WM.lock().as_ref().map_or((false, 55), |w| (w.tiling[w.workspace as usize], w.tile_ratio))
}

/// For DESKTOP.CFG: a bit per workspace that tiles, and the master share.
pub fn tiling_state() -> (u8, i32) {
    WM.lock().as_ref().map_or((0, 55), |w| {
        (w.tiling.iter().enumerate().fold(0u8, |m, (i, on)| m | ((*on as u8) << i)), w.tile_ratio)
    })
}

/// Restore what `tiling_state` saved; the desktop loop arranges the windows.
pub fn set_tiling_state(mask: Option<u8>, ratio: Option<i32>) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(m) = mask {
            for i in 0..wm.tiling.len() {
                wm.tiling[i] = m & (1 << i) != 0;
            }
        }
        if let Some(r) = ratio {
            wm.tile_ratio = r.clamp(20, 80);
        }
    }
}

/// The master column's share of the width, 20..=80 percent.
pub fn set_tile_ratio(pct: i32) -> i32 {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 55 };
    wm.tile_ratio = pct.clamp(20, 80);
    wm.retile();
    wm.tile_ratio
}

/// Make the focused (topmost) tiled window the master. Returns its title.
pub fn tile_master() -> Option<String> {
    let mut guard = WM.lock();
    let wm = guard.as_mut()?;
    let ws = wm.workspace as usize;
    let id = wm.windows.iter().rev().find(|w| wm.tiles(w))?.id;
    let title = wm.windows.iter().find(|w| w.id == id)?.title.clone();
    wm.tile_order[ws].retain(|&o| o != id);
    wm.tile_order[ws].insert(0, id);
    wm.retile();
    Some(title)
}

impl Wm {
    /// The focused tiled window of this workspace and the tile order, after
    /// bringing the order up to date. None when tiling is off or nothing tiles.
    fn tiled_focus(&mut self) -> Option<(u32, Vec<u32>)> {
        let ws = self.workspace as usize;
        if !self.tiling[ws] {
            return None;
        }
        self.retile();
        let order = self.tile_order[ws].clone();
        let cur = self.windows.iter().rev().find(|w| self.tiles(w))?.id;
        order.contains(&cur).then_some((cur, order))
    }

    /// Super+J / Super+K: focus the tile `step` places on (wrapping).
    fn tile_focus_step(&mut self, step: i32) -> Option<u32> {
        let (cur, order) = self.tiled_focus()?;
        let n = order.len() as i32;
        let i = order.iter().position(|&o| o == cur)? as i32;
        let id = order[(i + step).rem_euclid(n) as usize];
        self.focus(id);
        Some(id)
    }

    /// Super+Shift+J / K: swap the focused tile with its neighbour `step`
    /// places on (wrapping); it keeps the focus.
    fn tile_move_step(&mut self, step: i32) -> Option<u32> {
        let (cur, mut order) = self.tiled_focus()?;
        let n = order.len() as i32;
        let i = order.iter().position(|&o| o == cur)? as i32;
        order.swap(i as usize, (i + step).rem_euclid(n) as usize);
        self.tile_order[self.workspace as usize] = order;
        self.retile();
        Some(cur)
    }
}

/// Focus the next (`step` 1) / previous (-1) tiled window. Its title, or
/// None when tiling is off on this workspace.
pub fn tile_focus(step: i32) -> Option<String> {
    let mut guard = WM.lock();
    let wm = guard.as_mut()?;
    let id = wm.tile_focus_step(step)?;
    wm.windows.iter().find(|w| w.id == id).map(|w| w.title.clone())
}

/// Move the focused tiled window down (`step` 1) / up (-1) the order.
pub fn tile_move(step: i32) -> Option<String> {
    let mut guard = WM.lock();
    let wm = guard.as_mut()?;
    let id = wm.tile_move_step(step)?;
    wm.windows.iter().find(|w| w.id == id).map(|w| w.title.clone())
}

/// From the desktop loop: keep the current workspace's tiles arranged
/// (windows opened, closed, minimized, restored, dragged). True = moved.
pub fn tiling_tick() -> bool {
    match WM.try_lock() {
        Some(mut g) => g.as_mut().map_or(false, |w| w.retile()),
        None => false,
    }
}

/// Place the first window titled `title` (current workspace) at x, y with
/// size w x h, restoring it if minimized/maximized. Returns true if found.
pub fn place_window(title: &str, x: i32, y: i32, w: i32, h: i32) -> bool {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    let ws = wm.workspace;
    let Some(win) = wm.windows.iter_mut().find(|win| win.title == title && win.workspace == ws) else {
        return false;
    };
    (win.x, win.y, win.w, win.h) = (x, y, w, h);
    win.saved = (x, y, w, h);
    win.state = WinState::Normal;
    let id = win.id;
    wm.sync_client(id);
    wm.fit_window(id);
    true
}

/// Id of the first window titled `title`.
pub fn window_id(title: &str) -> Option<u32> {
    WM.lock().as_ref()?.windows.iter().find(|w| w.title == title).map(|w| w.id)
}

/// Rename window `id`.
pub fn set_title(id: u32, title: &str) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.title = String::from(title);
        }
    }
}

/// WIN_CTL TITLE: a program names its own window after what it shows. A
/// widget stays one, and nothing becomes one this way (`widget:` docks a window).
pub fn rename(id: u32, title: &str) -> u64 {
    let caller = crate::aspace::current_id();
    let mut g = WM.lock();
    let Some(w) = g.as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id && (caller == 0 || w.owner == caller))) else {
        return bz_abi::syserr::INVAL;
    };
    let title: String = title.chars().map(|c| if c.is_control() { ' ' } else { c }).collect();
    let title = title.trim();
    if title.is_empty() || w.title.starts_with("widget:") || title.starts_with("widget:") {
        return bz_abi::syserr::INVAL;
    }
    w.title = String::from(title);
    0
}

/// Bring the first window titled `title` to the front.
pub fn focus_title(title: &str) {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return };
    if let Some(id) = wm.windows.iter().find(|w| w.title == title).map(|w| w.id) {
        wm.focus(id);
    }
}

/// True if process `owner` still has at least one window.
/// The longest time (ms) a window of `owner` that reads its events (WIN_EVENT)
/// has left them unread -- a hung program (the Kios watchdog). 0 = answering.
pub fn unanswered_ms(owner: u64) -> u64 {
    let now = crate::arch::cpu::nanos() / 1_000_000;
    let guard = WM.lock();
    let Some(wm) = guard.as_ref() else { return 0 };
    wm.windows
        .iter()
        .filter(|w| w.owner == owner && w.reads_events && w.waiting_since != 0 && !w.events.is_empty())
        .map(|w| now.saturating_sub(w.waiting_since))
        .max()
        .unwrap_or(0)
}

/// Self-test of the Kios watchdog's measure: a window whose program reads
/// its events counts as unanswered once events wait; reading resets it.
pub fn watchdog_self_test() -> Result<(), &'static str> {
    const FAKE: u64 = 0xFFFF_0001;
    let id = create_app_window("watchdog", 120, 80);
    if id == 0 {
        return Err("no window system");
    }
    let now = crate::arch::cpu::nanos() / 1_000_000;
    {
        let mut g = WM.lock();
        let w = g.as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id)).ok_or("window")?;
        w.owner = FAKE;
        w.push_event(bz_abi::pointer_event::MOVE << 56);
    }
    // not yet a reader: never counted (a program that does not use WIN_EVENT)
    let quiet = unanswered_ms(FAKE) == 0;
    let _ = take_event(id, FAKE);
    {
        let mut g = WM.lock();
        let w = g.as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id)).ok_or("window")?;
        w.push_event(bz_abi::pointer_event::MOVE << 56);
        w.waiting_since = now.saturating_sub(25_000);
    }
    let hung = unanswered_ms(FAKE) >= 20_000;
    let _ = take_event(id, FAKE);
    let answered = unanswered_ms(FAKE) == 0;
    close(id);
    match (quiet, hung, answered) {
        (true, true, true) => Ok(()),
        (false, _, _) => Err("a window whose program never read events counted"),
        (_, false, _) => Err("25 s of unread events not seen"),
        _ => Err("reading did not reset the wait"),
    }
}

pub fn has_windows(owner: u64) -> bool {
    WM.lock().as_ref().map(|wm| wm.windows.iter().any(|w| w.owner == owner)).unwrap_or(false)
}

/// Drain a pending power action from the start menu (1 = shutdown, 2 = restart).
pub fn take_pending_power() -> u8 {
    WM.lock().as_mut().map(|wm| core::mem::take(&mut wm.pending_power)).unwrap_or(0)
}

/// The right (`BUTTON_RIGHT`) or the middle button went down or up at (x, y).
/// A window that asked for them (WIN_CTL BUTTONS) gets the event and, on a
/// press, the focus; elsewhere a right press is the desktop's.
pub fn other_button(x: i32, y: i32, button: u64, down: bool) {
    use bz_abi::pointer_event::{BUTTON_DOWN, BUTTON_RIGHT, BUTTON_UP};
    {
        let mut guard = WM.lock();
        let Some(wm) = guard.as_mut() else { return };
        if !down {
            let Some((id, held)) = wm.other_capture else { return };
            if held & button == 0 {
                return;
            }
            let left = held & !button;
            wm.other_capture = (left != 0).then_some((id, left));
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                let (ox, oy) = w.client_origin();
                w.push_event(pack_event(BUTTON_UP, x - ox, y - oy, button));
            }
            return;
        }
        let target = if wm.on_chrome(x, y) || wm.confirm.is_some() {
            None
        } else {
            wm.window_at(x, y).and_then(|i| {
                let w = &wm.windows[i];
                (w.hears() && w.buttons).then(|| w.client_point(x, y).map(|p| (w.id, p))).flatten()
            })
        };
        // a second button of the same press stays with the first one's window
        let target = match (wm.other_capture, target) {
            (Some((id, _)), Some((t, p))) if id == t => Some((t, p)),
            (Some((id, _)), _) if wm.windows.iter().any(|w| w.id == id) => return,
            (_, t) => t,
        };
        if let Some((id, (lx, ly))) = target {
            wm.start_open = false;
            wm.ctx_menu = None;
            wm.focus(id);
            let held = wm.other_capture.map_or(0, |c| c.1);
            wm.other_capture = Some((id, held | button));
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                w.push_event(pack_event(BUTTON_DOWN, lx, ly, button));
            }
            return;
        }
        if button != BUTTON_RIGHT {
            return;
        }
    }
    right_click(x, y);
}

/// A right-button press at (x, y) that no window took: on the empty desktop it
/// opens the right-click menu there (kept on screen); anywhere else it closes
/// menus.
pub fn right_click(x: i32, y: i32) {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return };
    // over an app in the Start menu: what can be done with it
    if let Some(name) = wm.start_app_at(x, y) {
        let at = |items| (x.min(wm.width - CTX_W - 4).max(0), y.min(wm.height - TASKBAR_H - ctx_height(items) - 4).max(0));
        wm.ctx_menu = Some(at(APP_ITEMS.len()));
        wm.ctx_app = Some(name);
        return;
    }
    wm.ctx_app = None;
    wm.start_open = false;
    if !wm.has_taskbar() {
        wm.ctx_menu = None;
        return;
    }
    let on_desktop = y < wm.height - TASKBAR_H && wm.window_at(x, y).is_none();
    wm.ctx_menu = if on_desktop {
        let mx = x.min(wm.width - CTX_W - 4).max(0);
        let my = y.min(wm.height - TASKBAR_H - ctx_height(CTX_ITEMS.len()) - 4).max(0);
        Some((mx, my))
    } else {
        None
    };
}

/// Is the start menu open? (The desktop loop re-renders while it is.)
pub fn start_menu_open() -> bool {
    WM.lock().as_ref().map(|wm| wm.start_open).unwrap_or(false)
}

/// Self-test the desktop-shell click routing (Start button -> open menu ->
/// click an app row -> a launch is queued). Drives `handle_mouse` the same way
/// the mouse IRQ would. Returns true if clicking the "files" row queued it.
/// Leaves the shell closed and the launch queue empty.
pub fn self_test() -> bool {
    // the desktop shell's own test: on the Kebun layout whatever is active
    let saved = WM.lock().as_mut().map(|w| {
        let s = w.shell.clone();
        w.apply_shell(crate::shellpack::builtins().into_iter().next().expect("kebun"));
        s
    });
    let shapes = crate::pointer::self_test();
    crate::println!("[wm] pointer shapes: {}", if shapes { "ok" } else { "FAILED" });
    let ok = shapes && corners_self_test() && tiling_self_test() && self_test_desktop();
    if let (Some(s), Some(w)) = (saved, WM.lock().as_mut()) {
        w.apply_shell(s);
    }
    ok
}

/// The right button over a program's window: BUTTON_DOWN and BUTTON_UP (also
/// released outside it) for a window that asked, nothing for one that did not.
fn right_button_self_test() -> bool {
    use bz_abi::pointer_event::{BUTTON_DOWN, BUTTON_RIGHT, BUTTON_UP, MOVE};
    const OWNER: u64 = u64::MAX - 7;
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    let id = u32::MAX - 7;
    let mut w = Window::new(id, String::from("uji"), 200, 160, 240, 180);
    w.owner = OWNER;
    w.workspace = wm.workspace;
    // only a window with a picture has a client area
    w.canvas = Some(shared(AppCanvas { gen: 0, w: 8, h: 8, pixels: vec![0; 64], front: None, surface: None, clear: false }));
    wm.windows.push(w);
    drop(guard);
    let kinds = |x: i32, y: i32, ask: bool| -> Vec<u64> {
        if let Some(w) = WM.lock().as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id)) {
            w.buttons = ask;
            w.events.clear();
        }
        other_button(x, y, BUTTON_RIGHT, true);
        if let Some(wm) = WM.lock().as_mut() {
            wm.route_pointer(x + 3, y + 3, false, false, false, true);
        }
        other_button(20, 20, BUTTON_RIGHT, false);
        let mut g = WM.lock();
        let w = g.as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id));
        w.map(|w| w.events.drain(..).filter(|e| e >> 56 != bz_abi::pointer_event::LEAVE).map(|e| (e >> 56) << 8 | (e >> 32) & 0xFF).collect()).unwrap_or_default()
    };
    let asked = kinds(300, 260, true);
    let not = kinds(300, 260, false);
    crate::println!("[wm] right button: asked for {:x?}, not asked for {:x?}", asked, not);
    // a press read late still tells when it came
    let press = |kind: u64| {
        if let Some(w) = WM.lock().as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id)) {
            w.push_event(kind << 56);
        }
    };
    let age = || (take_event(id, OWNER), win_ctl(bz_abi::win_ctl::EVENT_AGE | (id as u64) << 8, 0));
    press(BUTTON_DOWN);
    let began = crate::arch::cpu::nanos();
    while crate::arch::cpu::nanos() - began < 2_000_000 {
        core::hint::spin_loop();
    }
    press(BUTTON_UP);
    let (first, second) = (age(), age());
    let aged = first.0 == Some(BUTTON_DOWN << 56) && second.0 == Some(BUTTON_UP << 56) && first.1 >= 2_000_000 && first.1 < 1_000_000_000 && second.1 < first.1;
    if !aged {
        crate::println!("[wm] age of events: FAILED {:x?} {:x?}", first, second);
    }
    if let Some(wm) = WM.lock().as_mut() {
        wm.windows.retain(|w| w.id != id);
        wm.other_capture = None;
        wm.pointer_in = None;
        wm.ctx_menu = None;
    }
    asked == [BUTTON_DOWN << 8 | BUTTON_RIGHT, MOVE << 8 | BUTTON_RIGHT, BUTTON_UP << 8 | BUTTON_RIGHT] && not == [MOVE << 8] && aged
}

/// The Start menu's "Terpasang": eleven installed apps make two pages (wheel,
/// buttons); a card starts its app; a right click on one offers to remove it.
fn installed_self_test(height: i32) -> bool {
    const FAKE: [(&str, &str, bool); 11] = [
        ("uji-a", "Uji A", false), ("uji-b", "Uji B", false), ("uji-c", "Uji C", false), ("uji-d", "Uji D", false),
        ("uji-e", "Uji E", false), ("uji-f", "Uji F", false), ("uji-g", "Uji G", false), ("uji-h", "Uji H", false),
        ("uji-i", "Uji I", false), ("uji-j", "Uji J", false), ("uji-k", "Uji K", false),
    ];
    let before = crate::bzpkg::swap_shown(Vec::from(FAKE));
    let click = |(x, y, w, h): (i32, i32, i32, i32)| {
        handle_mouse(x + w / 2, y + h / 2, true);
        handle_mouse(x + w / 2, y + h / 2, false);
    };
    let open = || {
        click((38, height - 6, 4, 4));
        click(rail_rect(height, INSTALLED));
    };
    open();
    let turned = wheel(-1) && !wheel(-1);
    click(card_rect(height, 1));
    let second = take_pending_launch().as_deref() == Some("uji-k");
    open();
    click(pager_rect(height, 1));
    click(pager_rect(height, 0));
    let (x, y, w, h) = card_rect(height, 2);
    right_click(x + w / 2, y + h / 2);
    let at = WM.lock().as_ref().and_then(|w| w.ctx_menu).unwrap_or((0, 0));
    click(ctx_item_rect(at.0, at.1, 2));
    let removes = take_pending_launch().as_deref() == Some("hapus:uji-c") && !start_menu_open();
    crate::bzpkg::swap_shown(before);
    if !(turned && second && removes) {
        crate::println!("[wm] installed apps: page turned {}, second page starts {}, right click removes {}", turned, second, removes);
    }
    turned && second && removes
}

fn self_test_desktop() -> bool {
    let height = { WM.lock().as_ref().map(|w| w.height).unwrap_or(0) };
    if height == 0 {
        return false;
    }
    // Click the Start button (bottom-left corner of the taskbar).
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    let opened = start_menu_open();
    // The menu opens on the first category (Kantor): its first card is the
    // editor. Then pick the "Permainan" rail entry and its first card (2048).
    let (cx0, cy0) = card_center(height, 0);
    handle_mouse(cx0, cy0, true);
    handle_mouse(cx0, cy0, false);
    let first = matches!(take_pending_launch().as_deref(), Some("mnotes"));
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    let (rx, ry) = rail_center(height, 2);
    handle_mouse(rx, ry, true);
    handle_mouse(rx, ry, false);
    handle_mouse(cx0, cy0, true);
    handle_mouse(cx0, cy0, false);
    let game = matches!(take_pending_launch().as_deref(), Some("m2048"));
    // "Utilitas" -> the managed C# app's card, on the second row.
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    let (ux, uy) = rail_center(height, 3);
    handle_mouse(ux, uy, true);
    handle_mouse(ux, uy, false);
    let card = CATEGORIES[3].apps.iter().position(|a| a.0 == "mclock").unwrap_or(0);
    let (c3x, c3y) = card_center(height, card);
    handle_mouse(c3x, c3y, true);
    handle_mouse(c3x, c3y, false);
    let managed = matches!(take_pending_launch().as_deref(), Some("mclock"));
    // The tray's network icon opens Jaringan.
    let net = {
        let width = WM.lock().as_ref().map_or(0, |w| w.width);
        let (nx, ny, nw, nh) = net_rect(width, height);
        handle_mouse(nx + nw / 2, ny + nh / 2, true);
        handle_mouse(nx + nw / 2, ny + nh / 2, false);
        matches!(take_pending_launch().as_deref(), Some("mjaring"))
    };
    let installed = installed_self_test(height);
    // Right-click on the desktop opens the menu; its fourth item tidies windows.
    // (Boot demos leave many windows: find a spot of bare desktop first.)
    let spot = {
        let g = WM.lock();
        g.as_ref().and_then(|w| {
            (1..(w.height - TASKBAR_H) / 24).flat_map(|r| (4..w.width / 24).map(move |c| (c * 24, r * 24)))
                .find(|&(x, y)| w.window_at(x, y).is_none() && !(0..DESKTOP.len()).any(|i| { let (ix, iy) = icon_rect(i); x >= ix && x < ix + ICON_W && y >= iy && y < iy + ICON_H }))
        })
    };
    let (sx, sy) = spot.unwrap_or((400, 300));
    if !right_button_self_test() {
        crate::println!("[wm] right button: an app window did not get its events");
        return false;
    }
    other_button(sx, sy, bz_abi::pointer_event::BUTTON_RIGHT, true);
    let ctx_open = WM.lock().as_ref().map_or(false, |w| w.ctx_menu.is_some());
    let (ix, iy, iw, ih) = WM.lock().as_ref().and_then(|w| w.ctx_menu).map(|(x, y)| ctx_item_rect(x, y, 3)).unwrap_or((0, 0, 0, 0));
    handle_mouse(ix + iw / 2, iy + ih / 2, true);
    handle_mouse(ix + iw / 2, iy + ih / 2, false);
    let ctx = ctx_open && matches!(take_pending_launch().as_deref(), Some("@tile"));
    // Start menu -> Matikan asks first: Batal (Esc) leaves no power action,
    // the dialog's button queues it.
    let (pbx, pbw) = {
        let b = power_buttons(height);
        (b[0].0, b[0].1)
    };
    let (_, my0) = menu_origin(height);
    let pby = my0 + SM_H - SM_FTR + 10 + 13;
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    handle_mouse(pbx + pbw / 2, pby, true);
    handle_mouse(pbx + pbw / 2, pby, false);
    let asked = confirm_pending() == Some(1) && take_pending_power() == 0;
    shell_key('\u{1b}');
    let cancelled = confirm_pending().is_none() && take_pending_power() == 0;
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    handle_mouse(pbx + pbw / 2, pby, true);
    handle_mouse(pbx + pbw / 2, pby, false);
    let width = WM.lock().as_ref().map_or(0, |w| w.width);
    let (_, ok_btn, _) = confirm_rects(width, height);
    handle_mouse(ok_btn.0 + 10, ok_btn.1 + 10, true);
    handle_mouse(ok_btn.0 + 10, ok_btn.1 + 10, false);
    let confirmed = take_pending_power() == 1;
    let power = asked && cancelled && confirmed;
    // Start menu search: type, the results come from search::query, Enter
    // launches the first one.
    handle_mouse(40, height - 4, true);
    handle_mouse(40, height - 4, false);
    for c in "kalku".chars() {
        if shell_key(c) {
            set_results(crate::search::query(&search_text(), MAX_RESULTS));
        }
    }
    shell_key('\n');
    let mut searched = matches!(take_pending_launch().as_deref(), Some("mcalc")) && !start_menu_open();
    // ... and the same through the Super key, with an English word
    toggle_start();
    let super_open = start_menu_open();
    for c in "settings".chars() {
        if shell_key(c) {
            set_results(crate::search::query(&search_text(), MAX_RESULTS));
        }
    }
    shell_key('\n');
    searched &= super_open && matches!(take_pending_launch().as_deref(), Some("msetting"));
    toggle_start();
    searched &= start_menu_open();
    toggle_start();
    searched &= !start_menu_open();
    // Double-click on a window's title bar maximizes it, a second one restores.
    let dbl = {
        let id = create_window("Uji judul", 200, 120, 300, 180, &[]);
        let (tx, ty) = (260, 130);
        handle_mouse(tx, ty, true);
        handle_mouse(tx, ty, false);
        handle_mouse(tx, ty, true);
        handle_mouse(tx, ty, false);
        let maxed = window_state(id) == Some(WinState::Maximized);
        handle_mouse(tx, 4, true);
        handle_mouse(tx, 4, false);
        handle_mouse(tx, 4, true);
        handle_mouse(tx, 4, false);
        let restored = window_state(id) == Some(WinState::Normal) && window_rect(id) == Some((200, 120, 300, 180));
        if let Some(wm) = WM.lock().as_mut() {
            wm.windows.retain(|w| w.id != id);
            wm.last_title = (0, 0);
        }
        maxed && restored
    };
    // The bell opens the action center and marks everything read.
    let center = {
        let n = crate::notify::post("Uji", "Pusat notifikasi", "uji bel");
        let (bx, by, _, _) = bell_rect(width, height);
        handle_mouse(bx + 10, by + 10, true);
        handle_mouse(bx + 10, by + 10, false);
        let open = WM.lock().as_ref().is_some_and(|w| w.center_open) && crate::notify::unread() == 0;
        let (cx, cy, _, _) = center_card_rect(width, height, 0);
        handle_mouse(cx + 20, cy + 20, true);
        handle_mouse(cx + 20, cy + 20, false);
        let removed = !crate::notify::list().iter().any(|x| x.id == n);
        handle_mouse(width / 3, height / 3, true);
        handle_mouse(width / 3, height / 3, false);
        let closed = WM.lock().as_ref().is_some_and(|w| !w.center_open);
        crate::notify::dismiss_toast();
        open && removed && closed
    };
    crate::println!(
        "[wm] self-test: start menu {} / {} / {}, installed apps {}, right-click menu {}, power confirm {}, search {}, title double-click {}, action center {}, network icon {}",
        first, game, managed, installed, ctx, power, searched, dbl, center, net
    );
    let launched = first && game && managed && installed && ctx && power && searched && dbl && center && net;
    // Reset shell state so the real desktop starts clean.
    if let Some(wm) = WM.lock().as_mut() {
        wm.start_open = false;
        wm.start_cat = 0;
        wm.start_page = 0;
        wm.pending = None;
        wm.last_icon = (usize::MAX, 0);
        wm.ctx_menu = None;
        wm.ctx_app = None;
        wm.confirm = None;
        wm.pending_power = 0;
        wm.center_open = false;
        wm.search.clear();
        wm.results.clear();
    }
    opened && launched
}

/// Top-left of the start menu on a screen of `height`.
fn menu_origin(height: i32) -> (i32, i32) {
    (6, height - TASKBAR_H - SM_H - 6)
}

/// Rect (x, y, w, h) of category rail row `i`.
fn rail_rect(height: i32, i: usize) -> (i32, i32, i32, i32) {
    let (x, y) = menu_origin(height);
    (x + 10, y + SM_HDR + 12 + i as i32 * SM_RAIL_ROW, SM_RAIL_W - 20, SM_RAIL_ROW - 6)
}

/// Rect (x, y, w, h) of app card `j` in the content pane (3 per row).
fn card_rect(height: i32, j: usize) -> (i32, i32, i32, i32) {
    let (x, y) = menu_origin(height);
    let (col, row) = ((j % 3) as i32, (j / 3) as i32);
    (x + SM_RAIL_W + 14 + col * (SM_CELL_W + 4), y + SM_HDR + 70 + row * (SM_CELL_H + 4), SM_CELL_W, SM_CELL_H)
}

/// The buttons to the previous (0) and the next (1) page of cards, right of
/// the category's name.
fn pager_rect(height: i32, i: usize) -> (i32, i32, i32, i32) {
    let (x, y) = menu_origin(height);
    (x + SM_W - 16 - if i == 0 { 94 } else { 28 }, y + SM_HDR + 16, 28, 26)
}

fn rail_center(height: i32, i: usize) -> (i32, i32) {
    let (x, y, w, h) = rail_rect(height, i);
    (x + w / 2, y + h / 2)
}

fn card_center(height: i32, j: usize) -> (i32, i32) {
    let (x, y, w, h) = card_rect(height, j);
    (x + w / 2, y + h / 2)
}

/// The width of text drawn with `Canvas::draw_text` (the monospace grid, not
/// the scaled UI font that `gfx::text_width` measures).
fn grid_width(text: &str) -> i32 {
    text.chars().count() as i32 * gfx::glyph_width() as i32
}

/// Footer power actions: (x, w, power code, label). 1 = shutdown, 2 =
/// restart, 3 = sleep; laid out right-to-left.
fn power_buttons(height: i32) -> [(i32, i32, u8, &'static str); 3] {
    let (x, _) = menu_origin(height);
    let labels: [(u8, &str); 3] = [(1, "Matikan"), (2, "Mulai ulang"), (3, "Tidur")];
    let mut out = [(0, 0, 0u8, ""); 3];
    let mut right = x + SM_W - 12;
    for (k, (code, label)) in labels.iter().enumerate() {
        let w = grid_width(label) + 20;
        right -= w;
        out[k] = (right, w, *code, *label);
        right -= 6;
    }
    out
}

fn hit(px: i32, py: i32, (x, y, w, h): (i32, i32, i32, i32)) -> bool {
    px >= x && px < x + w && py >= y && py < y + h
}

/// Current cursor size (1 = normal, 2 = large).
pub fn cursor_scale() -> i32 {
    WM.lock().as_ref().map_or(1, |w| w.cursor_scale)
}

/// Set cursor size (1 = normal, 2 = large) — Personalization.
pub fn set_cursor_scale(scale: i32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.cursor_scale = scale.clamp(1, 3);
    }
}

/// Advance the animation frame counter (called each tick by the desktop loop
/// when animating). Returns true if a redraw is warranted (ripple in flight).
pub fn tick_animation(frame: u64) -> bool {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    wm.frame = frame;
    let before = wm.anims.len();
    wm.anims.retain(|a| frame.saturating_sub(a.start) <= ANIM_TICKS);
    let mut anim = before > 0;
    if let Some((start, _)) = wm.ws_anim {
        if frame.saturating_sub(start) > WS_TICKS {
            wm.ws_anim = None;
        }
        anim = true;
    }
    if let Some(start) = wm.shell_anim {
        if frame.saturating_sub(start) > SHELL_TICKS {
            wm.shell_anim = None;
        }
        anim = true;
    }
    if let Some((_, _, start)) = wm.ripple {
        if frame.saturating_sub(start) > 8 {
            wm.ripple = None;
        }
        return true;
    }
    anim
}

/// Toggle animations / rounded corners (Personalization).
pub fn set_options(animations: bool, rounded: bool) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.animations = animations;
        wm.rounded = rounded;
    }
}

pub fn options() -> (bool, bool) {
    WM.lock().as_ref().map(|w| (w.animations, w.rounded)).unwrap_or((true, true))
}

pub fn create_window(title: &str, x: i32, y: i32, w: i32, h: i32, lines: &[&str]) -> u32 {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    let id = wm.next_id;
    wm.next_id += 1;
    let workspace = wm.workspace;
    wm.windows.push(Window {
        id,
        title: String::from(title),
        x,
        y,
        w,
        h,
        lines: lines.iter().map(|s| String::from(*s)).collect(),
        workspace,
        canvas: None,
        state: WinState::Normal,
        saved: (x, y, w, h),
        owner: crate::aspace::current_id(),
        events: alloc::collections::VecDeque::new(),
        event_times: alloc::collections::VecDeque::new(),
        event_taken: 0,
        caret: None,
        resizable: false,
        close_events: false,
        reads_events: false,
        waiting_since: 0,
        close_pending: false,
        touch: false,
        text_input: 0,
        cursor: 0,
        fitted: false,
        buttons: false,
        kernel_events: false,
        wants: 0,
        was_max: false,
    });
    wm.animate(id, (x, y, w, h), true);
    wm.fit_window(id);
    id
}

/// Owner process of the window that has keyboard focus: the topmost
/// non-minimized window on the current workspace (0 = kernel/terminal).
/// Close events (WIN_CTL CLOSE_EVENTS): the first click on the close button
/// only queues CLOSE for the program, the second one closes the window.
pub fn close_event_self_test() -> bool {
    const FAKE: u64 = 0xC105E;
    let id = create_app_window("uji tutup", 200, 120);
    if id == 0 {
        crate::println!("[kernel] MILESTONE: CLOSE EVENTS OK (no window system)");
        return true;
    }
    let set = win_ctl(bz_abi::win_ctl::CLOSE_EVENTS | (id as u64) << 8, 1) == 0;
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.owner = FAKE;
            w.events.clear();
        }
    }
    let exists = || WM.lock().as_ref().is_some_and(|wm| wm.windows.iter().any(|w| w.id == id));
    close(id);
    let kept = exists();
    let ev = take_event(id, FAKE).unwrap_or(0);
    let got_close = ev >> 56 == bz_abi::pointer_event::CLOSE;
    close(id);
    let gone = !exists();
    if let Some(wm) = WM.lock().as_mut() {
        wm.closed_owners.retain(|&o| o != FAKE);
    }
    let ok = set && kept && got_close && gone;
    if ok {
        crate::println!("[kernel] MILESTONE: CLOSE EVENTS OK (first click = CLOSE event, second click closes)");
    } else {
        crate::println!("[kernel] close events FAILED: set={} kept={} event={:#x} gone={}", set, kept, ev, gone);
    }
    ok
}

/// Shutdown / restart: send CLOSE to every window whose program asked for
/// close events. Returns the programs that were asked (the caller waits a
/// little for them to save and exit).
pub fn request_close_all() -> Vec<u64> {
    let mut owners = Vec::new();
    if let Some(wm) = WM.lock().as_mut() {
        for w in wm.windows.iter_mut() {
            if w.close_events && w.owner != 0 && crate::process::is_alive(w.owner) {
                w.close_pending = true;
                w.push_event(pack_event(bz_abi::pointer_event::CLOSE, 0, 0, 0));
                if !owners.contains(&w.owner) {
                    owners.push(w.owner);
                }
            }
        }
    }
    owners
}

/// A window is full screen (a game or a video has the screen).
pub fn fullscreen_active() -> bool {
    WM.lock().as_ref().is_some_and(|wm| wm.fullscreen.is_some())
}

pub fn focus_owner() -> u64 {
    let guard = WM.lock();
    let Some(wm) = guard.as_ref() else { return 0 };
    // While the Start menu (its search box) or the power confirmation is up,
    // no program owns the keyboard: KEY_READ / KEY_EVENT of the window below
    // took the typed characters before the desktop loop could give them to
    // the search box, so typing a query did nothing with an app focused.
    if wm.start_open || wm.confirm.is_some() {
        return 0;
    }
    wm.windows
        .iter()
        .rev()
        .find(|w| w.workspace == wm.workspace && w.state != WinState::Minimized)
        .map(|w| w.owner)
        .unwrap_or(0)
}

/// Create an app window with a drawable pixel canvas (v0.8 WIN_CREATE).
/// A window whose title starts with "widget:" is docked on the widget board
/// along the right edge (v0.9 widget variant) instead of cascading.
pub fn create_app_window(title: &str, w: i32, h: i32) -> u32 {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    let id = wm.next_id;
    wm.next_id += 1;

    if let Some(name) = title.strip_prefix("widget:") {
        // Dock on the widget board (right edge), stacked top-to-bottom.
        let ww = 220;
        let board_x = wm.width - ww - 12;
        let used: i32 = wm
            .windows
            .iter()
            .filter(|w| w.title.starts_with("widget:"))
            .map(|w| w.h + 12)
            .sum();
        let y = 12 + used;
        let cw = (ww - 2 * BORDER).max(1);
        let ch = (h - TITLE_H - 2 * BORDER).max(1);
        let body = theme::current().win_body;
        let workspace = wm.workspace;
        wm.windows.push(Window {
            id,
            title: String::from(name),
            x: board_x,
            y,
            w: ww,
            h,
            lines: Vec::new(),
            workspace,
            canvas: Some(shared(AppCanvas {
                gen: 0,
                w: cw,
                h: ch,
                pixels: vec![body; (cw * ch) as usize],
                front: None,
                surface: None,
                clear: false,
            })),
            state: WinState::Normal,
            saved: (board_x, y, ww, h),
            owner: crate::aspace::current_id(),
            events: alloc::collections::VecDeque::new(),
            event_times: alloc::collections::VecDeque::new(),
            event_taken: 0,
            caret: None,
            resizable: false,
            close_events: false,
        reads_events: false,
        waiting_since: 0,
            close_pending: false,
            touch: false,
            text_input: 0,
            cursor: 0,
            fitted: false,
            buttons: false,
            kernel_events: false,
            wants: 0,
            was_max: false,
        });
        return id;
    }

    let n = wm.windows.len() as i32;
    let x = (60 + n * 30).min(wm.width - w - 20).max(0);
    let y = (60 + n * 26).min(wm.height - h - TASKBAR_H - 20).max(0);
    let cw = (w - 2 * BORDER).max(1);
    let ch = (h - TITLE_H - 2 * BORDER).max(1);
    let body = theme::current().win_body;
    let workspace = wm.workspace;
    wm.windows.push(Window {
        id,
        title: String::from(title),
        x,
        y,
        w,
        h,
        lines: Vec::new(),
        workspace,
        canvas: Some(shared(AppCanvas {
                gen: 0,
            w: cw,
            h: ch,
            pixels: vec![body; (cw * ch) as usize],
            front: None,
            surface: None,
            clear: false,
        })),
        state: WinState::Normal,
        saved: (x, y, w, h),
        owner: crate::aspace::current_id(),
        events: alloc::collections::VecDeque::new(),
        event_times: alloc::collections::VecDeque::new(),
        event_taken: 0,
        caret: None,
        resizable: false,
        close_events: false,
        reads_events: false,
        waiting_since: 0,
        close_pending: false,
        touch: false,
        text_input: 0,
        cursor: 0,
        fitted: false,
        buttons: false,
        kernel_events: false,
        wants: 0,
        was_max: false,
    });
    wm.animate(id, (x, y, w, h), true);
    wm.fit_window(id);
    drop(guard);
    crate::process::window_opened(crate::aspace::current_id());
    id
}

/// A window of the kernel with pixels of its own, which it draws again at any
/// size ([`draw_pixels`]) and whose pointer events the desktop loop reads
/// (`take_event(id, 0)`): the Terminal.
pub fn create_canvas_window(title: &str, x: i32, y: i32, w: i32, h: i32) -> u32 {
    let id = create_window(title, x, y, w, h, &[]);
    let mut guard = WM.lock();
    let Some(win) = guard.as_mut().and_then(|wm| wm.windows.iter_mut().find(|w| w.id == id)) else { return 0 };
    let (cw, ch) = ((win.w - 2 * BORDER).max(1), (win.h - TITLE_H - 2 * BORDER).max(1));
    win.owner = 0;
    win.canvas = Some(shared(AppCanvas { w: cw, h: ch, pixels: vec![0; (cw * ch) as usize], front: None, gen: 0, surface: None, clear: false }));
    win.resizable = true;
    win.kernel_events = true;
    win.buttons = true;
    win.wants = bz_abi::win_events::SCROLL | bz_abi::win_events::FOCUS;
    win.caret = Some((0, 0)); // text goes here: the on-screen keyboard comes up
    id
}

/// Has window `id` the keyboard?
pub fn is_focused(id: u32) -> bool {
    let guard = WM.lock();
    let Some(wm) = guard.as_ref() else { return false };
    if wm.start_open || wm.confirm.is_some() {
        return false;
    }
    wm.windows.iter().rev().find(|w| w.workspace == wm.workspace && w.state != WinState::Minimized).is_some_and(|w| w.id == id)
}

/// Size of a window's client area.
pub fn client_size(id: u32) -> Option<(i32, i32)> {
    let guard = WM.lock();
    let canvas = guard.as_ref()?.windows.iter().find(|w| w.id == id)?.canvas.clone()?;
    drop(guard);
    let c = canvas.lock();
    Some((c.w, c.h))
}

/// Copy `h` rows of `w` pixels 0xTTRRGGBB into window `id` at (x, y); `clear`
/// = some let what is behind the window show through (T of 255).
pub fn draw_pixels(id: u32, x: i32, y: i32, w: usize, h: usize, pixels: &[u32], clear: bool) -> bool {
    let guard = WM.lock();
    let Some(canvas) = guard.as_ref().and_then(|wm| wm.windows.iter().find(|w| w.id == id)).and_then(|w| w.canvas.clone()) else { return false };
    drop(guard);
    note_draw();
    let mut c = canvas.lock();
    let c = &mut *c;
    c.gen += 1;
    c.clear |= clear;
    let (cw, ch) = (c.w, c.h);
    let (x0, x1) = (x.max(0), (x + w as i32).min(cw));
    if x1 <= x0 || pixels.len() < w * h {
        return true;
    }
    for row in 0..h as i32 {
        let dy = y + row;
        if dy < 0 || dy >= ch {
            continue;
        }
        let from = row as usize * w + (x0 - x) as usize;
        let to = (dy * cw + x0) as usize;
        let n = (x1 - x0) as usize;
        c.pixels[to..to + n].copy_from_slice(&pixels[from..from + n]);
    }
    true
}

/// Rows of 0xTTRRGGBB over what is there already.
fn mix_row(dst: &mut [u32], src: &[u32]) {
    for (d, &s) in dst.iter_mut().zip(src) {
        let t = s >> 24;
        *d = if t == 0 {
            s
        } else {
            // T of 255 parts of what is behind
            let t = t + (t >> 7);
            let rb = ((s & 0xFF_00FF) * (256 - t) + (*d & 0xFF_00FF) * t) >> 8 & 0xFF_00FF;
            let g = ((s & 0x00_FF00) * (256 - t) + (*d & 0x00_FF00) * t) >> 8 & 0x00_FF00;
            rb | g
        };
    }
}

/// WIN_PRESENT: the double-buffered windows of process `owner` show what
/// was drawn since the last present.
pub fn flip_owned(owner: u64) {
    let canvases: Vec<SharedCanvas> = match WM.lock().as_ref() {
        Some(wm) => wm.windows.iter().filter(|w| w.owner == owner).filter_map(|w| w.canvas.clone()).collect(),
        None => return,
    };
    for c in canvases {
        let mut c = c.lock();
        let c = &mut *c;
        c.gen += 1;
        if let Some(front) = c.front.as_mut() {
            if front.len() == c.pixels.len() {
                front.copy_from_slice(&c.pixels);
            } else {
                *front = c.pixels.clone();
            }
        }
    }
}

/// Apply a draw command to an app window's canvas (v0.8 WIN_CMD).
pub fn draw_on_window(id: u32, cmd: &bz_abi::DrawCmd, text: Option<&str>) -> Result<(), &'static str> {
    let mut guard = WM.lock();
    let wm = guard.as_mut().ok_or("wm not initialized")?;
    let win = wm.windows.iter_mut().find(|w| w.id == id).ok_or("no such window")?;
    let shared = win.canvas.clone().ok_or("window has no canvas")?;
    let owner = win.owner;
    drop(guard); // draw with only this window's canvas locked
    if cmd.op == bz_abi::draw_op::DRAW_TERMINAL {
        // the terminal's lock before the canvas's, as the Terminal does it
        let mut put = |px: &[u32], w: usize, h: usize, clear: bool| {
            draw_pixels(id, cmd.x, cmd.y, w, h, px, clear);
        };
        return if crate::tty::paint_for(owner, cmd._pad as u64, &mut put) { Ok(()) } else { Err("no such terminal") };
    }
    // the top byte means something in a canvas with see-through pixels
    let cmd = &bz_abi::DrawCmd { color: cmd.color & 0xFF_FFFF, ..*cmd };
    note_draw();
    let mut canvas = shared.lock();
    let canvas = &mut *canvas;
    canvas.gen += 1;
    if cmd.op == bz_abi::draw_op::CLEAR && canvas.front.is_none() && owner != 0 {
        // a full redraw starts: from now on show only presented frames
        canvas.front = Some(canvas.pixels.clone());
    }
    let (cw, ch) = (canvas.w as usize, canvas.h as usize);
    let mut c = Canvas::new(&mut canvas.pixels, cw, ch);
    match cmd.op {
        bz_abi::draw_op::FILL_RECT => c.fill_rect(cmd.x, cmd.y, cmd.w, cmd.h, cmd.color),
        bz_abi::draw_op::CLEAR => c.fill_rect(0, 0, cw as i32, ch as i32, cmd.color),
        bz_abi::draw_op::DRAW_TEXT => {
            let text = text.ok_or("draw_text without text")?;
            c.draw_text(cmd.x, cmd.y, text, cmd.color, cw as i32);
        }
        bz_abi::draw_op::LINE => c.draw_line(cmd.x, cmd.y, cmd.x + cmd.w, cmd.y + cmd.h, cmd.color),
        bz_abi::draw_op::ELLIPSE => c.ellipse(cmd.x, cmd.y, cmd.w, cmd.h, cmd.color, false),
        bz_abi::draw_op::FILL_ELLIPSE => c.ellipse(cmd.x, cmd.y, cmd.w, cmd.h, cmd.color, true),
        bz_abi::draw_op::RECT => c.rect_outline(cmd.x, cmd.y, cmd.w, cmd.h, 1, cmd.color),
        // Toolkit ops (managed Buitenzorg.UI): `_pad` is the second parameter.
        bz_abi::draw_op::FILL_ROUND_RECT => fill_rounded(&mut c, cmd.x, cmd.y, cmd.w, cmd.h, cmd._pad as i32, cmd.color),
        bz_abi::draw_op::ROUND_RECT => outline_rounded(&mut c, cmd.x, cmd.y, cmd.w, cmd.h, cmd._pad as i32, 1, cmd.color),
        bz_abi::draw_op::GRADIENT_V => gradient_v(&mut c, cmd.x, cmd.y, cmd.w, cmd.h, cmd.color, cmd._pad),
        bz_abi::draw_op::FILL_ROUND_GRADIENT_V => {
            fill_rounded_gradient(&mut c, cmd.x, cmd.y, cmd.w, cmd.h, cmd.text_len as i32, cmd.color, cmd._pad)
        }
        bz_abi::draw_op::DRAW_TEXT_STYLED => {
            let text = text.ok_or("draw_text without text")?;
            let style = match cmd._pad {
                1 => gfx::TextStyle::Strong,
                2 => gfx::TextStyle::Heading,
                _ => gfx::TextStyle::Body,
            };
            c.draw_text_styled(cmd.x, cmd.y, text, cmd.color, cw as i32, style);
        }
        bz_abi::draw_op::BLEND_ROUND_RECT => {
            let (radius, alpha) = ((cmd._pad & 0xFFFF) as i32, ((cmd._pad >> 16) & 0xFF) as u8);
            blend_rounded(&mut c, cmd.x, cmd.y, cmd.w, cmd.h, radius, cmd.color, alpha)
        }
        bz_abi::draw_op::DRAW_TEXT_FONT => {
            let text = text.ok_or("draw_text without text")?;
            let px = crate::font::alias_px(cmd._pad & 0xFFFF, (cmd._pad >> 16) & 0xFF).max(4);
            let max_x = if cmd.w > 0 { cmd.x + cmd.w } else { cw as i32 };
            match crate::font::resolve(cmd._pad & 0xFFFF) {
                Some(id) if cmd.h > 0 => {
                    let (placed, _) = crate::font::layout(id, px, text, cmd.h);
                    c.draw_glyph_run(cmd.x, cmd.y + crate::font::ascent(id, px), &placed, cmd.color, max_x);
                }
                Some(id) => {
                    c.draw_text_font(cmd.x, cmd.y, text, cmd.color, max_x, id, px);
                }
                // no such face (or the bitmap font chosen): the nearest bitmap style
                None => {
                    let style = if px >= 20 { gfx::TextStyle::Heading } else { gfx::TextStyle::Body };
                    c.draw_text_styled_bitmap(cmd.x, cmd.y, text, cmd.color, max_x, style);
                }
            }
        }
        _ => return Err("unknown draw op"),
    }
    Ok(())
}

/// Blit a client ARGB pixel buffer into a window's canvas at (x, y), with
/// clipping (v0.16 "Panen" BLIT op — client-side software rendering). The
/// canvas stores 0x00RRGGBB, so alpha is dropped (the client composites first).
///
/// `src_ptr` is a user-space pointer to `bw*bh` ARGB `u32` pixels; it is
/// copied row by row through a raw pointer (never turned into a `&[u32]`
/// slice — a slice over user memory would let the optimizer assume the whole
/// region is dereferenceable/immutable, which corrupted the boot).
pub fn blit_on_window(
    id: u32,
    x: i32,
    y: i32,
    bw: i32,
    bh: i32,
    src_ptr: u64,
) -> Result<(), &'static str> {
    let mut guard = WM.lock();
    let wm = guard.as_mut().ok_or("wm not initialized")?;
    let win = wm.windows.iter_mut().find(|w| w.id == id).ok_or("no such window")?;
    let shared = win.canvas.clone().ok_or("window has no canvas")?;
    drop(guard); // blit with only this window's canvas locked
    note_draw();
    let mut canvas = shared.lock();
    canvas.gen += 1;
    let (cw, ch) = (canvas.w as i32, canvas.h as i32);
    let base = src_ptr as *const u32;
    // Clip once, then one block copy per row (G1: this was a volatile read
    // per pixel). The source is user memory the syscall layer validated; it
    // is copied through a raw pointer -- never a slice over user memory (see
    // CLAUDE.md) -- and the alpha byte is cleared afterwards, two pixels per
    // step.
    let x0 = x.max(0);
    let x1 = (x + bw).min(cw);
    if x1 <= x0 {
        return Ok(());
    }
    let n = (x1 - x0) as usize;
    for row in 0..bh {
        let dy = y + row;
        if dy < 0 || dy >= ch {
            continue;
        }
        let d = (dy * cw + x0) as usize;
        let dst = &mut canvas.pixels[d..d + n];
        unsafe { core::ptr::copy_nonoverlapping(base.add((row * bw + (x0 - x)) as usize), dst.as_mut_ptr(), n) };
        let (head, words, tail) = unsafe { dst.align_to_mut::<u64>() };
        for p in head.iter_mut().chain(tail.iter_mut()) {
            *p &= 0x00FF_FFFF;
        }
        for w in words.iter_mut() {
            *w &= 0x00FF_FFFF_00FF_FFFF;
        }
    }
    Ok(())
}

/// Reusable compose buffer for [`present_now`] — allocated once and kept, so a
/// present from a shell-launched app never needs a fresh multi-MiB allocation
/// on a full/fragmented heap (that failed and panicked the kernel once).
static PRESENT_BUF: spin::Mutex<alloc::vec::Vec<u32>> = spin::Mutex::new(alloc::vec::Vec::new());

/// Compose + present immediately (v0.8 WIN_PRESENT syscall).
/// Set by a present that found another CPU already composing: that CPU
/// composes once more after it finishes, so the newer drawing is shown.
static PRESENT_AGAIN: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);

pub fn present_now() {
    use core::sync::atomic::Ordering;
    // the screensaver owns the screen: programs keep drawing into their
    // windows, and the desktop is redrawn in full when it is dismissed
    if crate::screensaver::showing() {
        return;
    }
    if let Some((w, h)) = crate::framebuffer::dimensions() {
        // Presents coalesce: a full compose takes long, and queueing every
        // caller behind it (spinning) only repeats the same work. If another
        // CPU is composing, ask it to go round once more and return.
        let Some(mut back) = PRESENT_BUF.try_lock() else {
            PRESENT_AGAIN.store(true, Ordering::Release);
            return;
        };
        if back.len() != w * h {
            back.resize(w * h, 0);
        }
        for _ in 0..4 {
            PRESENT_AGAIN.store(false, Ordering::Release);
            // Profiler zones (wm::compose, fb::present): the compositor is
            // the deepest thing a WIN_PRESENT syscall runs. Inert unless
            // profiling is enabled.
            compose_and_present(&mut back, w, h);
            if !PRESENT_AGAIN.load(Ordering::Acquire) {
                break;
            }
        }
    }
}

/// Place (or with None hide) a text window's caret.
pub fn set_window_caret(id: u32, caret: Option<(u16, u16)>) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.caret = caret;
        }
    }
}

/// Replace a window's body text (used by the terminal to push scrollback).
pub fn set_window_lines(id: u32, lines: Vec<String>) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.lines = lines;
        }
    }
}

/// Move a window to a workspace.
pub fn set_window_workspace(id: u32, workspace: u8) {
    if let Some(wm) = WM.lock().as_mut() {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            w.workspace = workspace % WORKSPACES;
        }
    }
}

pub fn window_rect(id: u32) -> Option<(i32, i32, i32, i32)> {
    let guard = WM.lock();
    let wm = guard.as_ref()?;
    wm.windows.iter().find(|w| w.id == id).map(|w| (w.x, w.y, w.w, w.h))
}

/// Window state (for the window-controls demo/tests).
pub fn window_state(id: u32) -> Option<WinState> {
    WM.lock().as_ref().and_then(|wm| wm.windows.iter().find(|w| w.id == id).map(|w| w.state))
}

/// Maximize/restore a window (v0.11 window controls).
pub fn maximize(id: u32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.toggle_maximize(id);
    }
}

/// Relative pointer mode (the desktop loop, each sample): when a window in
/// pointer-lock mode has the focus, hand it the motion (`dx`, `dy`) and
/// button changes as events and return the screen point to hold the pointer
/// at (its client centre). None = normal pointer handling.
pub fn pointer_lock_feed(dx: i64, dy: i64, buttons: u8) -> Option<(i32, i32)> {
    use bz_abi::pointer_event::{BUTTON_DOWN, BUTTON_MIDDLE, BUTTON_RIGHT, BUTTON_UP, DOWN, RELATIVE, UP};
    let mut guard = WM.lock();
    let wm = guard.as_mut()?;
    if let Some(id) = wm.pointer_lock {
        if !wm.windows.iter().any(|w| w.id == id) {
            wm.pointer_lock = None; // its window is gone
        }
    }
    let id = wm.lock_active()?;
    let old = wm.lock_buttons;
    wm.lock_buttons = buttons & 7;
    let w = wm.windows.iter_mut().find(|w| w.id == id)?;
    let (ox, oy) = w.client_origin();
    let (cw, ch) = ((w.w - 2 * BORDER).max(1), (w.h - TITLE_H - 2 * BORDER).max(1));
    let (cx, cy) = (cw / 2, ch / 2);
    let (mut rx, mut ry) = (dx, dy);
    while rx != 0 || ry != 0 {
        let (sx, sy) = (rx.clamp(-32767, 32767), ry.clamp(-32767, 32767));
        w.push_event(pack_event(RELATIVE, sx as i32, sy as i32, buttons as u64 & 7));
        rx -= sx;
        ry -= sy;
    }
    let (was, now) = (old & 1 != 0, buttons & 1 != 0);
    if now && !was {
        w.push_event(pack_event(DOWN, cx, cy, 1));
    } else if was && !now {
        w.push_event(pack_event(UP, cx, cy, 0));
    }
    if w.buttons {
        for b in [BUTTON_RIGHT, BUTTON_MIDDLE] {
            match (old as u64 & b != 0, buttons as u64 & b != 0) {
                (false, true) => w.push_event(pack_event(BUTTON_DOWN, cx, cy, b)),
                (true, false) => w.push_event(pack_event(BUTTON_UP, cx, cy, b)),
                _ => {}
            }
        }
    }
    let center = (ox + cx, oy + cy);
    wm.cursor = center;
    Some(center)
}

/// Minimize a window.
pub fn minimize(id: u32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.press_button(id, TitleButton::Minimize);
    }
}

/// Close (remove) a window.
pub fn close(id: u32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.press_button(id, TitleButton::Close);
    }
}

/// Switch to virtual desktop `n` (0-based, wrapped). Returns the new one.
pub fn switch_workspace(n: u8) -> u8 {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return 0 };
    wm.set_workspace(n % WORKSPACES);
    wm.workspace
}

/// Open windows on the current workspace (tests, the ARM64 desktop frame).
#[allow(dead_code)]
pub fn window_count() -> usize {
    WM.lock().as_ref().map(|w| w.windows.iter().filter(|x| x.workspace == w.workspace).count()).unwrap_or(0)
}

pub fn current_workspace() -> u8 {
    WM.lock().as_ref().map(|w| w.workspace).unwrap_or(0)
}

pub fn set_cursor(x: i32, y: i32) {
    if let Some(wm) = WM.lock().as_mut() {
        wm.cursor = (x.clamp(0, wm.width - 1), y.clamp(0, wm.height - 1));
    }
}

/// Feed one mouse sample (absolute position + left button) into the WM.
/// Mouse wheel notches (positive = scroll up) for the window under the
/// pointer. True if an app window took them.
/// Id of the top-most window under the pointer (current workspace).
pub fn window_at_cursor() -> Option<u32> {
    let guard = WM.lock();
    let wm = guard.as_ref()?;
    let (cx, cy) = wm.cursor;
    if wm.on_chrome(cx, cy) {
        return None;
    }
    wm.window_at(cx, cy).map(|i| wm.windows[i].id)
}

/// A touch contact event (`touch::pump`): to the window that asked for touch
/// (WIN_CTL TOUCH) under the touch's first finger, in client coordinates.
pub fn touch_event(e: &crate::touch::Ev) {
    use bz_abi::pointer_event::{TOUCH_DOWN, TOUCH_MOVE, TOUCH_UP};
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return };
    if e.kind == crate::touch::Kind::Down && e.count == 1 {
        wm.touch_claimed = false;
        let over_shell = wm.on_chrome(e.x, e.y);
        wm.touch_target = if over_shell {
            None
        } else {
            wm.window_at(e.x, e.y).and_then(|i| {
                let w = &wm.windows[i];
                (w.owner != 0 && w.touch && w.client_point(e.x, e.y).is_some()).then_some(w.id)
            })
        };
    }
    if let (Some(id), false) = (wm.touch_target, wm.touch_claimed) {
        if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
            let (ox, oy) = w.client_origin();
            let kind = match e.kind {
                crate::touch::Kind::Down => TOUCH_DOWN,
                crate::touch::Kind::Move => TOUCH_MOVE,
                crate::touch::Kind::Up => TOUCH_UP,
            };
            w.push_event(pack_event(kind, e.x - ox, e.y - oy, e.id as u64) | (e.count as u64) << 40);
        }
    }
    if e.kind == crate::touch::Kind::Up && e.count == 0 {
        wm.touch_target = None;
    }
}

/// A recognised gesture: an edge swipe belongs to the shell (bottom edge =
/// Start menu, top edge = action center; the window under the finger gets
/// TOUCH_CANCEL), every other gesture goes to the touch's window. Returns
/// true when the shell took the touch.
pub fn touch_gesture(gs: &crate::touch::Gesture) -> bool {
    use bz_abi::{gesture as g, pointer_event::{GESTURE, TOUCH_CANCEL}};
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    if gs.kind == g::EDGE_SWIPE && wm.layout() == Layout::Kiosk {
        return false; // a kiosk program keeps its edges
    }
    if (gs.kind == g::EDGE_SWIPE || wm.touch_target.is_none() && gs.phase == g::END)
        && !wm.has_taskbar()
        && wm.fs_window().is_none()
        && wm.confirm.is_none()
        && wm.mobile_gesture(gs.kind, gs.param)
    {
        if let Some(id) = wm.touch_target.take() {
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                w.push_event(pack_event(TOUCH_CANCEL, 0, 0, 0));
            }
        }
        wm.touch_claimed = true;
        if gs.kind == g::EDGE_SWIPE && EDGE_LOGS.fetch_add(1, core::sync::atomic::Ordering::Relaxed) < 5 {
            let from = match gs.param as u64 & 0xF {
                g::direction::UP => "from the bottom",
                g::direction::DOWN => "from the top",
                _ => "from the side",
            };
            let what = if wm.center_open {
                "notification shade"
            } else if wm.start_open {
                "app drawer"
            } else if wm.mob.recents {
                "recent apps"
            } else if wm.home_showing() {
                "home"
            } else {
                "back"
            };
            let shell = wm.shell.name.clone();
            drop(guard);
            crate::println!("[touch] edge swipe {}: {} ({})", from, what, shell);
        }
        return true;
    }
    if gs.kind == g::EDGE_SWIPE {
        if wm.fs_window().is_some() || wm.confirm.is_some() {
            return false; // a full-screen program keeps its edges
        }
        match gs.param as u64 {
            g::direction::UP => {
                if !wm.start_open {
                    wm.start_open = true;
                    wm.ctx_menu = None;
                    wm.center_open = false;
                    wm.search.clear();
                    wm.results.clear();
                    wm.sel = 0;
                }
            }
            g::direction::DOWN => {
                wm.center_open = true;
                wm.start_open = false;
                crate::notify::mark_all_read();
            }
            _ => {}
        }
        if let Some(id) = wm.touch_target.take() {
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                w.push_event(pack_event(TOUCH_CANCEL, 0, 0, 0));
            }
        }
        wm.touch_claimed = true;
        drop(guard);
        if EDGE_LOGS.fetch_add(1, core::sync::atomic::Ordering::Relaxed) < 5 {
            let what = match gs.param as u64 {
                g::direction::UP => "from the bottom: Start menu",
                g::direction::DOWN => "from the top: action center",
                _ => "from the side",
            };
            crate::println!("[touch] edge swipe {}", what);
        }
        return true;
    }
    let Some(id) = wm.touch_target else { return false };
    if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
        let (ox, oy) = w.client_origin();
        let param = gs.param.clamp(-32768, 32767) as i16 as u16 as u64;
        w.push_event(pack_event(GESTURE, gs.x - ox, gs.y - oy, gs.kind | gs.phase << 4) | param << 40);
    }
    false
}

static EDGE_LOGS: core::sync::atomic::AtomicU32 = core::sync::atomic::AtomicU32::new(0);

/// `touch::self_test`'s window part: a client window asks for touch, gets
/// TOUCH_* events with client coordinates + ids, a gesture, and a cancel
/// when an edge swipe takes the touch; a window that did not ask gets none.
pub fn touch_self_test() -> Result<(), &'static str> {
    use crate::touch::{Ev, Gesture, Kind};
    use bz_abi::pointer_event as pe;
    const OWNER: u64 = 0x7E57_70C4;
    let id = create_app_window("Uji sentuh", 300, 240);
    if id == 0 {
        return Err("no window system");
    }
    set_window_owner(id, OWNER);
    let (x, y, _, _) = window_rect(id).ok_or("window rect")?;
    let (ox, oy) = (x + BORDER, y + BORDER + TITLE_H);
    let feed = |kind, cid: u8, dx: i32, dy: i32, count: u8| touch_event(&Ev { kind, id: cid, x: ox + dx, y: oy + dy, count, ms: 0 });
    let drain = || {
        let mut v = Vec::new();
        while let Some(e) = take_event(id, OWNER).filter(|&e| e != 0) {
            v.push(e);
        }
        v
    };
    let start_was = WM.lock().as_ref().map(|w| w.start_open).unwrap_or(false);
    let result = (|| {
        // not asked for touch: nothing
        feed(Kind::Down, 0, 20, 30, 1);
        feed(Kind::Up, 0, 20, 30, 0);
        if drain().iter().any(|e| (e >> 56) >= pe::TOUCH_DOWN) {
            return Err("touch events without WIN_CTL TOUCH");
        }
        if win_ctl(bz_abi::win_ctl::TOUCH | (id as u64) << 8, 1) != 0 {
            return Err("WIN_CTL TOUCH");
        }
        feed(Kind::Down, 0, 20, 30, 1);
        feed(Kind::Down, 3, 120, 60, 2);
        feed(Kind::Move, 3, 125, 61, 2);
        feed(Kind::Move, 3, 130, 62, 2); // coalesced with the previous move
        touch_gesture(&Gesture { kind: bz_abi::gesture::PINCH, phase: bz_abi::gesture::UPDATE, param: 1500, x: ox + 75, y: oy + 46 });
        feed(Kind::Up, 3, 130, 62, 1);
        feed(Kind::Up, 0, 20, 30, 0);
        let v = drain();
        let kinds: Vec<u64> = v.iter().map(|e| e >> 56).collect();
        if kinds != [pe::TOUCH_DOWN, pe::TOUCH_DOWN, pe::TOUCH_MOVE, pe::GESTURE, pe::TOUCH_UP, pe::TOUCH_UP] {
            return Err("event order");
        }
        let at = |e: u64| ((e & 0xFFFF) as i16 as i32, ((e >> 16) & 0xFFFF) as i16 as i32, (e >> 32) & 0xFF, (e >> 40) & 0xFF);
        if at(v[0]) != (20, 30, 0, 1) || at(v[1]) != (120, 60, 3, 2) || at(v[2]) != (130, 62, 3, 2) || at(v[5]) != (20, 30, 0, 0) {
            return Err("coordinates / ids / counts");
        }
        if (v[3] >> 32) & 15 != bz_abi::gesture::PINCH || (v[3] >> 40) as u16 as i16 != 1500 || at(v[3]).0 != 75 {
            return Err("gesture packing");
        }
        // an edge swipe takes the touch away: TOUCH_CANCEL, then nothing more
        feed(Kind::Down, 0, 50, 50, 1);
        touch_gesture(&Gesture { kind: bz_abi::gesture::EDGE_SWIPE, phase: bz_abi::gesture::END, param: bz_abi::gesture::direction::UP as i32, x: ox, y: oy });
        let opened = WM.lock().as_ref().map(|w| w.start_open).unwrap_or(false);
        feed(Kind::Move, 0, 50, 10, 1);
        feed(Kind::Up, 0, 50, 10, 0);
        let v = drain();
        if v.iter().map(|e| e >> 56).collect::<Vec<_>>() != [pe::TOUCH_DOWN, pe::TOUCH_CANCEL] {
            return Err("cancel after an edge swipe");
        }
        if !opened {
            return Err("edge swipe up did not open the Start menu");
        }
        Ok(())
    })();
    if !start_was {
        if let Some(w) = WM.lock().as_mut() {
            w.close_start();
        }
    }
    close(id);
    result
}

// ---- on-screen keyboard (Sulur S2): the model is `osk.rs`, the WM shows it,
//      routes the pointer / remote to it and lifts the window it types into

/// Ticks a pressed key's pop-up preview stays (~0.2 s).
const OSK_PREVIEW_TICKS: u64 = 4;

impl Wm {
    /// The window asking for text now: the focused (top) window when it set
    /// `WIN_CTL TEXT_INPUT`, or the terminal (a kernel window with a caret).
    fn osk_request(&self) -> Option<(u32, u64)> {
        if self.start_open && self.layout() != Layout::Desktop && self.fs_window().is_none() {
            // the drawer's / launcher's search, once it was tapped
            return self.search_armed.then_some((0, bz_abi::text_input::TEXT));
        }
        if self.mob.pin.is_some() {
            return None; // the PIN dialog has its own keypad
        }
        if self.start_open || self.confirm.is_some() || self.fs_window().is_some() {
            return None;
        }
        let w = self.windows.iter().rev().find(|w| w.workspace == self.workspace && w.state != WinState::Minimized)?;
        if w.text_input != 0 {
            Some((w.id, w.text_input))
        } else if w.owner == 0 && w.caret.is_some() {
            Some((w.id, bz_abi::text_input::TEXT))
        } else {
            None
        }
    }

    fn in_osk(&self, x: i32, y: i32) -> bool {
        self.osk_shown && hit(x, y, crate::osk::Osk::panel(self.width, self.height))
    }

    /// Show / hide the keyboard for the focused window's request and lift that
    /// window above it (restored when it goes). Marks `osk_dirty` on a change.
    fn osk_sync(&mut self) {
        let req = self.osk_request();
        if self.osk_hidden.is_some() && self.osk_hidden != req {
            self.osk_hidden = None; // another window / mode: the dismissal is over
        }
        let show = req.is_some() && crate::osk::wanted() && self.osk_hidden.is_none();
        let before = (self.osk_shown, self.osk.as_ref().map(|k| (k.mode, k.tv)));
        let target = if show { req.map(|r| r.0) } else { None };
        if let Some((id, y, h)) = self.osk_lift {
            if Some(id) != target {
                let mut resized = false;
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                    w.y = y;
                    resized = w.h != h;
                    w.h = h;
                }
                if resized {
                    self.sync_client(id);
                }
                self.osk_lift = None;
                self.osk_dirty = true;
            }
        }
        if let (true, Some((id, mode))) = (show, req) {
            let tv = crate::osk::tv_mode();
            let k = self.osk.get_or_insert_with(|| crate::osk::Osk::new(mode, tv));
            k.set_mode(mode);
            k.tv = tv;
            let (_, top, _, _) = crate::osk::Osk::panel(self.width, self.height);
            if self.osk_lift.is_none() {
                let mut resized = false;
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                    // a window that fits above the keyboard moves up; a taller
                    // one that can be resized (a phone's full-screen app) ends at
                    // the keyboard's top edge instead; any other one stays
                    if w.y + w.h > top && w.h <= top {
                        self.osk_lift = Some((id, w.y, w.h));
                        w.y = top - w.h;
                        self.osk_dirty = true;
                    } else if w.y + w.h > top && w.resizable && top - w.y >= TITLE_H + 2 * BORDER + 48 {
                        self.osk_lift = Some((id, w.y, w.h));
                        w.h = top - w.y;
                        resized = true;
                        self.osk_dirty = true;
                    }
                }
                if resized {
                    self.sync_client(id);
                }
            }
        }
        self.osk_shown = show;
        crate::osk::set_capture(show && self.osk.as_ref().is_some_and(|k| k.tv));
        if before != (self.osk_shown, self.osk.as_ref().map(|k| (k.mode, k.tv))) {
            self.osk_dirty = true;
        }
    }

    /// A key of the keyboard was pressed (pointer, touch or the remote).
    fn osk_press(&mut self, key: (usize, usize)) {
        let now = crate::interrupts::ticks();
        let Some(k) = self.osk.as_mut() else { return };
        let out = k.press(key, now);
        self.osk_dirty = true;
        match out {
            Some(crate::osk::Out::Type(c)) => crate::keyboard::push_typed(c),
            Some(crate::osk::Out::Hide) => {
                self.osk_hidden = self.osk_request();
                self.osk_sync();
            }
            None => {}
        }
    }

    /// A remote / d-pad key while a TV keyboard shows: 0 up, 1 down, 2 left,
    /// 3 right, 4 OK, 5 back.
    fn osk_remote(&mut self, k: u8) {
        let (w, h) = (self.width, self.height);
        match k {
            0..=3 => {
                if let Some(o) = self.osk.as_mut() {
                    o.nav(k, w, h);
                    self.osk_dirty = true;
                }
            }
            4 => {
                if let Some(sel) = self.osk.as_ref().map(|o| o.sel) {
                    self.osk_press(sel);
                }
            }
            _ => {
                self.osk_hidden = self.osk_request();
                self.osk_sync();
            }
        }
    }

    fn osk_key(&self) -> u64 {
        let Some(k) = self.osk.as_ref().filter(|_| self.osk_shown) else { return 0 };
        let p = k.pressed.map_or(0, |((r, c), _)| 1 + r as u64 * 16 + c as u64);
        let a = k.accent.map_or(0, |((r, c), up)| 1 + r as u64 * 16 + c as u64 + (up as u64) * 256);
        let base = gfx::mix(k.mode | (k.layer as u64) << 8 | (k.shift as u64) << 16 | (k.tv as u64) << 24, (k.sel.0 as u64) << 8 | k.sel.1 as u64);
        gfx::mix(gfx::mix(base, p), a << 8 | crate::osk::hand() as u64)
    }

    /// The keyboard: a glass panel over the bottom of the screen, rounded
    /// keys, the leaf accent on Enter / active Shift, a pop-up of the pressed
    /// key (not for passwords) and, in TV mode, a focus ring.
    fn draw_osk(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some(k) = self.osk.as_ref().filter(|_| self.osk_shown) else { return };
        use crate::osk::Act;
        let (px, py, pw, ph) = crate::osk::Osk::panel(self.width, self.height);
        blend_rounded(canvas, px, py - 4, pw, ph + 4, 18, th.shadow, 90);
        panel(canvas, th, px, py, pw, ph + 18, 18);
        // the grab handle, and the mode on the left of it
        fill_rounded(canvas, px + pw / 2 - 22, py + 4, 44, 4, 2, shift(th.taskbar_bg, 60));
        let mode = crate::osk::mode_name(k.mode);
        if k.mode != bz_abi::text_input::TEXT {
            canvas.draw_text_styled(px + 16, py + 2, mode, shift(th.taskbar_bg, 90), px + 200, gfx::TextStyle::Body);
        }
        let ink_on_accent = if th.dark { gfx::rgb(0x0E, 0x22, 0x18) } else { gfx::rgb(0xFF, 0xFF, 0xFF) };
        let key_bg = shift(th.taskbar_bg, 30);
        let mod_bg = shift(th.taskbar_bg, 14);
        let keys = k.keys(self.width, self.height);
        let mut preview = None;
        for &((x, y, w, h), (r, c)) in &keys {
            let key = k.rows()[r][c];
            let (bg, ink) = match key.act {
                Act::Enter => (th.accent, ink_on_accent),
                Act::Shift if k.shift == 2 => (th.accent, ink_on_accent),
                Act::Char(_) | Act::Space => (key_bg, th.text),
                _ => (mod_bg, th.text),
            };
            let down = k.pressed.is_some_and(|(p, _)| p == (r, c));
            let focus = k.tv && k.sel == (r, c);
            let bg = if down { shift(bg, 40) } else if focus { shift(bg, 24) } else { bg };
            blend_rounded(canvas, x, y + 2, w, h, 8, th.shadow, 70);
            fill_rounded(canvas, x, y, w, h, 8, bg);
            if focus {
                outline_rounded(canvas, x - 2, y - 2, w + 4, h + 4, 10, 2, th.accent);
            }
            if key.act == Act::Shift && k.shift == 1 {
                outline_rounded(canvas, x, y, w, h, 8, 2, th.accent);
            }
            let (cx, cy) = (x + w / 2, y + h / 2);
            match key.act {
                Act::Char(ch) => {
                    let t = k.char_of(ch);
                    let mut buf = [0u8; 4];
                    let s = t.encode_utf8(&mut buf);
                    let style = if h >= 44 { gfx::TextStyle::Heading } else { gfx::TextStyle::Strong };
                    let tw = gfx::text_width(s, style);
                    canvas.draw_text_styled(cx - tw / 2, cy - gfx::line_height(style) / 2, s, ink, x + w, style);
                    if down && k.mode != bz_abi::text_input::PASSWORD {
                        preview = Some((x, y, w, h, t));
                    }
                }
                Act::Space => {
                    let s = "spasi";
                    let tw = gfx::text_width(s, gfx::TextStyle::Body);
                    canvas.draw_text_styled(cx - tw / 2, cy - gfx::line_height(gfx::TextStyle::Body) / 2, s, shift(th.taskbar_bg, 90), x + w, gfx::TextStyle::Body);
                }
                Act::Layer(l) => {
                    let s = match l {
                        0 => "ABC",
                        1 => "?123",
                        _ => "=\\<",
                    };
                    let tw = gfx::text_width(s, gfx::TextStyle::Strong);
                    canvas.draw_text_styled(cx - tw / 2, cy - gfx::line_height(gfx::TextStyle::Strong) / 2, s, ink, x + w, gfx::TextStyle::Strong);
                }
                Act::Shift => osk_glyph(canvas, cx, cy, 0, ink),
                Act::Back => osk_glyph(canvas, cx, cy, 1, ink),
                Act::Enter => osk_glyph(canvas, cx, cy, 2, ink),
                Act::Hide => osk_glyph(canvas, cx, cy, 3, ink),
            }
        }
        // the pressed key pops up above itself, larger
        if let Some((x, y, w, h, t)) = preview {
            let (bw, bh) = (w * 3 / 2, h * 3 / 2);
            let bx = (x + w / 2 - bw / 2).clamp(px, px + pw - bw);
            let by = y - bh + h / 3;
            blend_rounded(canvas, bx + 2, by + 4, bw, bh, 12, th.shadow, 120);
            fill_rounded(canvas, bx, by, bw, bh, 12, shift(key_bg, 20));
            outline_rounded(canvas, bx, by, bw, bh, 12, 2, th.accent);
            let mut buf = [0u8; 4];
            let s = t.encode_utf8(&mut buf);
            let tw = gfx::text_width(s, gfx::TextStyle::Heading);
            canvas.draw_text_styled(bx + bw / 2 - tw / 2, by + bh / 2 - gfx::line_height(gfx::TextStyle::Heading) / 2, s, th.text, bx + bw, gfx::TextStyle::Heading);
        }
        // one-handed: the strip beside the keyboard -- "move to the other
        // side" (a chevron pointing there) over "full width" (two chevrons)
        if let Some((sx, sy, sw, sh)) = crate::osk::Osk::side(self.width, self.height) {
            panel(canvas, th, sx, sy, sw, sh + 18, 0);
            let (cx, half) = (sx + sw / 2, sh / 2);
            let ink = shift(th.taskbar_bg, 110);
            let to_right = crate::osk::hand() == 1;
            for (cy, kind) in [(sy + half / 2, if to_right { 4 } else { 5 }), (sy + half + half / 2, 6)] {
                fill_rounded(canvas, cx - 22, cy - 22, 44, 44, 22, shift(th.taskbar_bg, 24));
                osk_glyph(canvas, cx, cy, kind, ink);
            }
        }
        // the accent bar of a held letter
        let accents = k.accent_keys(self.width, self.height);
        if let Some(&((x0, y0, _, h0), _)) = accents.first() {
            let total: i32 = accents.iter().map(|((_, _, w, _), _)| *w).sum();
            blend_rounded(canvas, x0 - 4, y0 + 2, total + 8, h0 + 8, 12, th.shadow, 120);
            fill_rounded(canvas, x0 - 4, y0 - 4, total + 8, h0 + 8, 12, shift(key_bg, 16));
            outline_rounded(canvas, x0 - 4, y0 - 4, total + 8, h0 + 8, 12, 2, th.accent);
            for &((x, y, w, h), c) in &accents {
                let mut buf = [0u8; 4];
                let s = c.encode_utf8(&mut buf);
                let tw = gfx::text_width(s, gfx::TextStyle::Heading);
                canvas.draw_text_styled(x + w / 2 - tw / 2, y + h / 2 - gfx::line_height(gfx::TextStyle::Heading) / 2, s, th.text, x + w, gfx::TextStyle::Heading);
            }
        }
    }
}

/// The keyboard's symbols from rectangles: 0 shift (an up arrow), 1 backspace
/// (a left arrow), 2 enter (a bent arrow), 3 hide (a chevron down).
fn osk_glyph(canvas: &mut Canvas, cx: i32, cy: i32, kind: u8, color: Color) {
    match kind {
        0 => {
            for i in 0..7 {
                canvas.fill_rect(cx - i, cy - 7 + i, 2 * i + 1, 1, color);
            }
            canvas.fill_rect(cx - 3, cy, 7, 7, color);
        }
        1 => {
            for i in 0..7 {
                canvas.fill_rect(cx - 9 + i, cy - i, 1, 2 * i + 1, color);
            }
            canvas.fill_rect(cx - 2, cy - 2, 12, 5, color);
        }
        2 => {
            canvas.fill_rect(cx + 6, cy - 8, 3, 11, color);
            canvas.fill_rect(cx - 4, cy, 12, 3, color);
            for i in 0..6 {
                canvas.fill_rect(cx - 10 + i, cy + 1 - i, 1, 2 * i + 1, color);
            }
        }
        // 4 / 5: a triangle pointing right / left (one-handed: move there)
        4 | 5 => {
            let d = if kind == 4 { 1 } else { -1 };
            for i in 0..8 {
                canvas.fill_rect(cx - 4 * d + i * d, cy - 7 + i, 1, 2 * (7 - i) + 1, color);
            }
        }
        // 6: a double arrow (one-handed: back to full width)
        6 => {
            canvas.fill_rect(cx - 6, cy - 1, 12, 3, color);
            for i in 0..6 {
                canvas.fill_rect(cx - 12 + i, cy - i, 1, 2 * i + 1, color);
                canvas.fill_rect(cx + 12 - i, cy - i, 1, 2 * i + 1, color);
            }
        }
        _ => {
            for i in 0..7 {
                canvas.fill_rect(cx - 8 + i, cy - 3 + i, 3, 2, color);
                canvas.fill_rect(cx + 6 - i, cy - 3 + i, 3, 2, color);
            }
        }
    }
}

/// Desktop loop: keep the keyboard in step with the focused window, feed it
/// the remote keys it took, end a key's pop-up. True = redraw.
pub fn osk_poll(now: u64) -> bool {
    let mut g = WM.lock();
    let Some(wm) = g.as_mut() else { return false };
    wm.osk_sync();
    while let Some(c) = crate::osk::take_nav() {
        let k = match c {
            '\u{F700}'..='\u{F703}' => c as u32 - 0xF700,
            '\n' => 4,
            _ => 5,
        };
        wm.osk_remote(k as u8);
    }
    let (w, h, (cx, cy), down) = (wm.width, wm.height, wm.cursor, wm.prev_left);
    if let Some(k) = wm.osk.as_mut() {
        if k.pressed.is_some_and(|(_, t)| now >= t + OSK_PREVIEW_TICKS) {
            k.pressed = None;
            wm.osk_dirty = true;
        }
        // a letter held down: its accents after ~0.5 s
        if let Some((pos, _)) = k.hold {
            let on = down && k.hit(w, h, cx, cy) == Some(pos);
            if k.hold_check(now, on) {
                wm.osk_dirty = true;
            }
        }
    }
    core::mem::take(&mut wm.osk_dirty)
}

/// Is the keyboard showing (and in which mode)? For the shell and tests.
pub fn osk_state() -> Option<(u64, bool)> {
    let g = WM.lock();
    let wm = g.as_ref()?;
    wm.osk.as_ref().filter(|_| wm.osk_shown).map(|k| (k.mode, k.tv))
}

/// Boot self-test: a window asks for text, keys are pressed through the
/// ordinary pointer path, and what reaches the keyboard queue is checked
/// (letters, one-shot shift, symbol layer, Back / Enter / space, e-mail and
/// number layouts, the pointer kept from the window, lifting, hiding, the
/// remote keys of TV mode, the "never" policy). Returns a summary.
pub fn osk_self_test() -> Result<String, &'static str> {
    use crate::osk::Act;
    use bz_abi::text_input as ti;
    const OWNER: u64 = 0x7E57_70C5;
    let id = create_app_window("Uji keyboard layar", 280, 160);
    if id == 0 {
        return Err("no window system");
    }
    set_window_owner(id, OWNER);
    let policy = crate::osk::policy();
    crate::osk::set_policy(1);
    while crate::keyboard::pop().is_some() {}
    let ctl = |mode: u64| win_ctl(bz_abi::win_ctl::TEXT_INPUT | (id as u64) << 8, mode);
    let tap = |act: Act| -> Result<(), &'static str> {
        let (x, y) = {
            let g = WM.lock();
            let wm = g.as_ref().ok_or("wm")?;
            let k = wm.osk.as_ref().ok_or("no keyboard")?;
            let p = k.find(act).ok_or("key not on this layer")?;
            let ((x, y, w, h), _) = *k.keys(wm.width, wm.height).iter().find(|(_, q)| *q == p).ok_or("key rect")?;
            (x + w / 2, y + h / 2)
        };
        handle_mouse(x, y, true);
        handle_mouse(x, y, false);
        Ok(())
    };
    let typed = || {
        let mut s = String::new();
        while let Some(c) = crate::keyboard::pop() {
            s.push(c);
        }
        s
    };
    let mut checks = 0;
    let result = (|| {
        if ctl(ti::TEXT) != 1 || osk_state() != Some((ti::TEXT, false)) {
            return Err("WIN_CTL TEXT_INPUT did not show the keyboard");
        }
        checks += 1;
        tap(Act::Char('h'))?;
        tap(Act::Shift)?;
        tap(Act::Char('h'))?;
        tap(Act::Char('i'))?;
        tap(Act::Layer(1))?;
        tap(Act::Char('1'))?;
        tap(Act::Layer(0))?;
        tap(Act::Space)?;
        tap(Act::Back)?;
        tap(Act::Enter)?;
        if typed() != "hHi1 \u{8}\n" {
            return Err("letters / one-shot shift / symbols / space / back / enter");
        }
        checks += 5;
        if take_event(id, OWNER).is_some_and(|e| e != 0) {
            return Err("a key press reached the window under the keyboard");
        }
        checks += 1;
        ctl(ti::EMAIL);
        tap(Act::Char(','))?;
        if typed() != "@" {
            return Err("e-mail layout has no @");
        }
        ctl(ti::NUMBER);
        let numpad = WM.lock().as_ref().and_then(|w| w.osk.as_ref().map(|k| k.find(Act::Char('q')).is_none() && k.layer == crate::osk::NUMPAD_LAYER));
        tap(Act::Char('7'))?;
        if numpad != Some(true) || typed() != "7" {
            return Err("number pad");
        }
        checks += 2;
        // a letter held ~0.5 s offers its accents; picking one replaces it
        ctl(ti::TEXT);
        let (ex, ey) = {
            let g = WM.lock();
            let wm = g.as_ref().ok_or("wm")?;
            let k = wm.osk.as_ref().ok_or("no keyboard")?;
            let p = k.find(Act::Char('e')).ok_or("no e key")?;
            let ((x, y, w, h), _) = *k.keys(wm.width, wm.height).iter().find(|(_, q)| *q == p).ok_or("key rect")?;
            (x + w / 2, y + h / 2)
        };
        handle_mouse(ex, ey, true);
        osk_poll(crate::interrupts::ticks() + crate::osk::HOLD_TICKS + 1);
        handle_mouse(ex, ey, false);
        let cell = {
            let g = WM.lock();
            let wm = g.as_ref().ok_or("wm")?;
            let k = wm.osk.as_ref().ok_or("no keyboard")?;
            k.accent_keys(wm.width, wm.height).into_iter().find(|(_, c)| *c == '\u{e9}').map(|((x, y, w, h), _)| (x + w / 2, y + h / 2))
        };
        let Some((ax, ay)) = cell else { return Err("holding 'e' did not offer its accents") };
        handle_mouse(ax, ay, true);
        handle_mouse(ax, ay, false);
        if typed() != "e\u{8}\u{e9}" {
            return Err("an accent did not replace the held letter");
        }
        checks += 1;
        // one-handed: 3/4 of a phone's width against the chosen side, the strip beside it
        let hand = crate::osk::hand();
        crate::osk::set_hand(1);
        let left = crate::osk::Osk::panel(720, 1280);
        let left_side = crate::osk::Osk::side(720, 1280);
        crate::osk::set_hand(2);
        let right = crate::osk::Osk::panel(720, 1280);
        let wide = crate::osk::Osk::panel(1280, 720);
        crate::osk::set_hand(hand);
        if left.0 != 0 || left.2 != 540 || left_side.map(|s| (s.0, s.2)) != Some((540, 180)) || right.0 != 180 || wide.2 != 960 {
            return Err("one-handed keyboard geometry");
        }
        checks += 1;
        // a window under the keyboard's top edge moves up, and back after Hide
        let (top, low_y) = {
            let mut g = WM.lock();
            let wm = g.as_mut().ok_or("wm")?;
            let (_, top, _, _) = crate::osk::Osk::panel(wm.width, wm.height);
            let low = wm.height - 120;
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                w.y = low;
            }
            wm.osk_lift = None;
            wm.osk_sync();
            (top, low)
        };
        let lifted = window_rect(id).is_some_and(|(_, y, _, h)| y + h <= top);
        tap(Act::Hide)?;
        let restored = window_rect(id).is_some_and(|(_, y, _, _)| y == low_y);
        if !lifted || !restored || osk_state().is_some() {
            return Err("lift above the keyboard / hide");
        }
        checks += 2;
        // a resizable window too tall to move up (a phone's full-screen app)
        // ends at the keyboard's top edge instead, and gets its height back
        let tall_h = {
            let mut g = WM.lock();
            let wm = g.as_mut().ok_or("wm")?;
            let h = wm.height - 40;
            if let Some(w) = wm.windows.iter_mut().find(|w| w.id == id) {
                w.resizable = true;
                (w.y, w.h) = (20, h);
            }
            h
        };
        ctl(ti::URL);
        osk_poll(0);
        let shortened = window_rect(id).is_some_and(|(_, y, _, h)| y == 20 && y + h <= top && h < tall_h);
        let resized = core::iter::from_fn(|| take_event(id, OWNER)).take(64).any(|e| e >> 56 == bz_abi::pointer_event::RESIZE);
        ctl(ti::NONE);
        osk_poll(0);
        let back = window_rect(id).is_some_and(|(_, _, _, h)| h == tall_h);
        if !shortened || !resized || !back {
            return Err("a tall resizable window was not fitted above the keyboard and back");
        }
        checks += 1;
        // a new request shows it again; TV mode: the remote moves a focus
        crate::osk::force_tv(true);
        ctl(ti::TEXT);
        osk_poll(0);
        if osk_state() != Some((ti::TEXT, true)) {
            return Err("TV layout");
        }
        crate::keyboard::push('\u{F701}'); // down: q -> a (the nearest key below)
        crate::keyboard::push('\u{F703}'); // right: a -> s
        crate::keyboard::push('\n'); // OK
        let leaked = crate::keyboard::pop();
        osk_poll(0);
        if leaked.is_some() || typed() != "s" {
            return Err("remote keys in TV mode");
        }
        checks += 1;
        crate::osk::force_tv(false);
        crate::osk::set_policy(2);
        osk_poll(0);
        if osk_state().is_some() {
            return Err("policy 'never' still shows the keyboard");
        }
        checks += 1;
        Ok(())
    })();
    crate::osk::force_tv(false);
    crate::osk::set_policy(policy);
    ctl(ti::NONE);
    close(id);
    osk_poll(0);
    while crate::keyboard::pop().is_some() {}
    result.map(|()| alloc::format!("{} checks", checks))
}

/// Two fingers on a touch pad ([`Wm::route_scroll`]).
pub fn scroll(dx: i32, dy: i32) -> bool {
    WM.lock().as_mut().is_some_and(|wm| wm.route_scroll(dx, dy))
}

/// Two fingers pinch on a touch pad: `phase` of `bz_abi::gesture`, the
/// distance in per mille of the one at the start.
pub fn pinch(phase: u64, per_mille: i32) -> bool {
    WM.lock().as_mut().is_some_and(|wm| wm.route_pinch(phase, per_mille))
}

/// Desktop loop: who has the keyboard now.
pub fn focus_tick() {
    if let Some(mut g) = WM.try_lock() {
        if let Some(wm) = g.as_mut() {
            wm.focus_events();
        }
    }
}

pub fn wheel(notches: i64) -> bool {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return false };
    wm.route_wheel(notches)
}

pub fn handle_mouse(x: i32, y: i32, left: bool) {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return };
    let (px, py) = wm.cursor;
    let (sw, sh) = wm.span();
    let (x, y) = (x.clamp(0, sw - 1), y.clamp(0, sh - 1));
    // each display keeps the pointer inside its own height
    let y = match wm.extra_at(x) {
        Some(i) => y.min(wm.extras[i].h - 1),
        None => y.min(wm.height - 1),
    };
    wm.cursor = (x, y);
    let (cx, cy) = wm.cursor;
    let (mdx, mdy) = (cx - px, cy - py);

    // Hover tracking (micro-interaction highlight on title-bar buttons).
    wm.hover = wm.title_button_at(cx, cy);
    // Start menu: resting on a category in the rail shows its apps.
    if wm.start_open && wm.layout() == Layout::Desktop && wm.ctx_menu.is_none() {
        if let Some(i) = (0..CATEGORIES.len()).find(|&i| hit(cx, cy, rail_rect(wm.height, i))) {
            wm.show_cat(i);
        }
    }

    let pressed = left && !wm.prev_left;
    let released = !left && wm.prev_left;
    wm.prev_left = left;
    wm.route_pointer(cx, cy, left, pressed, released, (mdx, mdy) != (0, 0));
    if wm.fs_window().is_some() && wm.confirm.is_none() {
        wm.drag = Drag::None;
        return; // exclusive full screen: no shell, no window frames
    }

    if let Some(i) = wm.extra_at(cx) {
        // an extended display: its own bar, window frames; no main-screen shell
        if pressed {
            wm.start_open = false;
            wm.ctx_menu = None;
            if wm.extra_bar_click(i, cx, cy) {
            } else if let Some((id, btn)) = wm.title_button_at(cx, cy) {
                wm.press_button(id, btn);
            } else {
                wm.begin_drag(cx, cy);
            }
        } else if released {
            wm.end_drag();
        } else if left && (mdx, mdy) != (0, 0) {
            wm.continue_drag();
        }
        return;
    }
    if pressed {
        let frame = wm.frame;
        wm.ripple = Some((cx, cy, frame)); // click ripple
        if wm.shell_click(cx, cy) {
            // Consumed by the Start button, start menu, or a desktop icon.
        } else if !wm.has_taskbar() {
            // phone / kiosk shells: windows have no frame to press
        } else if cy >= wm.height - TASKBAR_H {
            wm.taskbar_click(cx);
        } else if let Some((id, btn)) = wm.title_button_at(cx, cy) {
            wm.press_button(id, btn);
        } else if wm.layout() == Layout::Desktop {
            wm.begin_drag(cx, cy);
        }
    } else if released {
        wm.end_drag();
    } else if left && (mdx, mdy) != (0, 0) {
        wm.continue_drag();
    }
}

impl Wm {
    /// Deliver the pointer to app windows (WIN_EVENT): moves and presses
    /// over a client area go to the top-most window there, a press captures
    /// the pointer until the release, and leaving a client area is reported.
    fn route_pointer(&mut self, cx: i32, cy: i32, left: bool, pressed: bool, released: bool, moved: bool) {
        use bz_abi::pointer_event::{DOWN, FROM_TOUCH, LEAVE, MOVE, UP};
        let buttons = left as u64 | if crate::touch::from_touch() { FROM_TOUCH } else { 0 };
        if let Some(id) = self.capture {
            if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                let (ox, oy) = w.client_origin();
                let (lx, ly) = (cx - ox, cy - oy);
                if released {
                    w.push_event(pack_event(UP, lx, ly, 0));
                } else if moved {
                    w.push_event(pack_event(MOVE, lx, ly, buttons));
                }
            }
            if released {
                self.capture = None;
            }
            return;
        }
        // a drag with the right or the middle button stays with its window
        if let Some((id, held)) = self.other_capture {
            match self.windows.iter_mut().find(|w| w.id == id) {
                Some(w) if !pressed => {
                    if moved {
                        let (ox, oy) = w.client_origin();
                        w.push_event(pack_event(MOVE, cx - ox, cy - oy, buttons | held));
                    }
                    return;
                }
                Some(_) => {}
                None => self.other_capture = None,
            }
        }
        let over_shell = self.on_chrome(cx, cy);
        let target = if over_shell {
            None
        } else {
            self.window_at(cx, cy).and_then(|i| {
                let w = &self.windows[i];
                (w.hears() && (!pressed || w.edges_at(cx, cy) == 0)).then(|| w.client_point(cx, cy).map(|p| (w.id, p))).flatten()
            })
        };
        let now_in = target.map(|(id, _)| id);
        if self.pointer_in != now_in {
            if let Some(old) = self.pointer_in {
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == old) {
                    w.push_event(pack_event(LEAVE, 0, 0, buttons));
                }
            }
            self.pointer_in = now_in;
        }
        let Some((id, (lx, ly))) = target else { return };
        let Some(w) = self.windows.iter_mut().find(|w| w.id == id) else { return };
        if pressed {
            w.push_event(pack_event(DOWN, lx, ly, buttons));
            self.capture = Some(id);
        } else if moved || released {
            w.push_event(pack_event(if released { UP } else { MOVE }, lx, ly, buttons));
        }
    }

    /// Wheel notches to the app window under the pointer (not over the shell).
    fn route_wheel(&mut self, notches: i64) -> bool {
        let (cx, cy) = self.cursor;
        if self.start_open && self.layout() == Layout::Desktop {
            return self.turn_page(if notches > 0 { -1 } else { 1 });
        }
        if self.on_chrome(cx, cy) {
            return self.mobile_wheel(notches);
        }
        let Some(i) = self.window_at(cx, cy) else { return false };
        let w = &mut self.windows[i];
        if !w.hears() {
            return false;
        }
        let Some((lx, ly)) = w.client_point(cx, cy) else { return false };
        let n = notches.clamp(-32768, 32767) as i16 as u16 as u64;
        w.push_event(pack_event(bz_abi::pointer_event::WHEEL, lx, ly, 0) | (n << 40));
        true
    }

    /// Two fingers moved on a touch pad by (dx, dy) pixels: a window that asked
    /// gets the pixels, everything else notches of the wheel.
    fn route_scroll(&mut self, dx: i32, dy: i32) -> bool {
        let (cx, cy) = self.cursor;
        if !self.start_open && !self.on_chrome(cx, cy) {
            if let Some(i) = self.window_at(cx, cy) {
                let w = &mut self.windows[i];
                if w.wants & bz_abi::win_events::SCROLL != 0 && w.hears() {
                    let Some((lx, ly)) = w.client_point(cx, cy) else { return false };
                    let part = |v: i32| v.clamp(-2047, 2047) as u64 & 0xFFF;
                    w.push_event(pack_event(bz_abi::pointer_event::SCROLL, lx, ly, 0) | part(dx) << 32 | part(dy) << 44);
                    return true;
                }
            }
        }
        self.scroll_rest += dy;
        let notches = self.scroll_rest / NOTCH;
        self.scroll_rest -= notches * NOTCH;
        notches != 0 && self.route_wheel(notches as i64)
    }

    /// Two fingers moved apart or together on a touch pad: a GESTURE for a
    /// window with touch events (bz-abi `gesture::PINCH`).
    fn route_pinch(&mut self, phase: u64, per_mille: i32) -> bool {
        let (cx, cy) = self.cursor;
        if self.start_open || self.on_chrome(cx, cy) {
            return false;
        }
        let Some(i) = self.window_at(cx, cy) else { return false };
        let w = &mut self.windows[i];
        if !w.touch && !w.kernel_events {
            return false;
        }
        let Some((lx, ly)) = w.client_point(cx, cy) else { return false };
        let param = per_mille.clamp(1, 32767) as u64;
        w.push_event(pack_event(bz_abi::pointer_event::GESTURE, lx, ly, bz_abi::gesture::PINCH | phase << 4) | param << 40);
        true
    }

    /// Tell windows that asked when they get or lose the keyboard.
    fn focus_events(&mut self) {
        let shown = |w: &&Window| w.workspace == self.workspace && w.state != WinState::Minimized;
        let now = if self.start_open || self.confirm.is_some() { None } else { self.windows.iter().rev().find(shown).map(|w| w.id) };
        if now == self.active {
            return;
        }
        for (id, on) in [(self.active, 0), (now, 1)] {
            if let Some(w) = self.windows.iter_mut().find(|w| Some(w.id) == id) {
                if w.wants & bz_abi::win_events::FOCUS != 0 && w.hears() {
                    w.push_event(pack_event(bz_abi::pointer_event::ACTIVE, on, 0, 0));
                }
            }
        }
        self.active = now;
    }

    /// How the pointer looks where it is now: the shape its window asked for,
    /// or that of an edge that can be dragged; the scale in the low byte.
    fn pointer_look(&self) -> i32 {
        use bz_abi::cursor as c;
        let edge = |e: u8| match e {
            0 => c::ARROW,
            e if e == LEFT || e == RIGHT => c::SIZE_WE,
            e if e == TOP || e == BOTTOM => c::SIZE_NS,
            e if e == LEFT | TOP || e == RIGHT | BOTTOM => c::SIZE_NWSE,
            _ => c::SIZE_NESW,
        };
        let (cx, cy) = self.cursor;
        let shape = if let Drag::Resize { edges, .. } = self.drag {
            edge(edges)
        } else if let Some(w) = self.capture.and_then(|id| self.windows.iter().find(|w| w.id == id)) {
            w.cursor as u64
        } else if self.layout() != Layout::Desktop || self.start_open || self.confirm.is_some() || self.ctx_menu.is_some() || self.on_chrome(cx, cy) {
            c::ARROW
        } else if let Some(w) = self.window_at(cx, cy).map(|i| &self.windows[i]) {
            match w.edges_at(cx, cy) {
                0 if w.client_point(cx, cy).is_some() => w.cursor as u64,
                e => edge(e),
            }
        } else {
            c::ARROW
        };
        self.cursor_scale | (shape as i32) << 8
    }

    /// Index of the top-most window on the current workspace at (x, y).
    fn window_at(&self, x: i32, y: i32) -> Option<usize> {
        self.windows.iter().rposition(|w| {
            w.workspace == self.workspace
                && x >= w.x
                && x < w.x + w.w
                && y >= w.y
                && y < w.y + w.h
        })
    }

    fn begin_drag(&mut self, x: i32, y: i32) {
        let Some(idx) = self.window_at(x, y) else { return };
        let win = self.windows.remove(idx);
        let id = win.id;
        self.windows.push(win);
        let w = self.windows.last().unwrap();

        let edges = w.edges_at(x, y);
        let in_title = y < w.y + TITLE_H;
        let (dx, dy) = (x - w.x, y - w.y);
        self.drag = if edges != 0 {
            Drag::Resize { id, edges, from: ((w.x, w.y, w.w, w.h), (x, y)), told: 0 }
        } else if in_title {
            // a second press within ~0.6 s maximizes / restores
            let now = crate::interrupts::ticks();
            if self.last_title.0 == id && now.saturating_sub(self.last_title.1) < 11 {
                self.last_title = (0, 0);
                self.toggle_maximize(id);
                Drag::None
            } else {
                self.last_title = (id, now);
                Drag::Move { id, dx, dy }
            }
        } else {
            Drag::None
        };
    }

    fn continue_drag(&mut self) {
        let (cx, cy) = self.cursor;
        match self.drag {
            Drag::Move { id, mut dx, dy } => {
                let (span_w, span_h) = self.span();
                // a maximized window comes loose, under the pointer
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id && w.state == WinState::Maximized) {
                    let (_, _, sw, sh) = w.saved;
                    dx = dx * sw / w.w.max(1);
                    (w.w, w.h) = (sw, sh);
                    w.state = WinState::Normal;
                    self.drag = Drag::Move { id, dx, dy };
                    self.sync_client(id);
                }
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                    w.x = (cx - dx).clamp(0, span_w - 40);
                    w.y = (cy - dy).clamp(0, span_h.max(self.height) - TASKBAR_H.min(extra::BAR_H) - 20);
                }
            }
            Drag::Resize { id, edges, from: ((x, y, w, h), (fx, fy)), told } => {
                let (right, bottom) = (self.span().0, self.height - TASKBAR_H);
                let (mdx, mdy) = (cx - fx, cy - fy);
                if let Some(win) = self.windows.iter_mut().find(|w| w.id == id) {
                    let mut r = (x, y, w, h);
                    if edges & LEFT != 0 {
                        r.0 = (x + mdx).clamp(0, x + w - MIN_W);
                        r.2 = x + w - r.0;
                    } else if edges & RIGHT != 0 {
                        r.2 = (w + mdx).min(right - x).max(MIN_W);
                    }
                    if edges & TOP != 0 {
                        r.1 = (y + mdy).clamp(0, y + h - MIN_H);
                        r.3 = y + h - r.1;
                    } else if edges & BOTTOM != 0 {
                        r.3 = (h + mdy).min(bottom - y).max(MIN_H);
                    }
                    (win.x, win.y, win.w, win.h) = r;
                    win.saved = r;
                }
                // The program follows, but is not flooded: laying a window
                // out may take it a while.
                let now = crate::arch::cpu::nanos() / 1_000_000;
                if now - told >= 60 {
                    self.drag = Drag::Resize { id, edges, from: ((x, y, w, h), (fx, fy)), told: now };
                    self.sync_client(id);
                }
            }
            Drag::None => {}
        }
    }

    fn end_drag(&mut self) {
        if let Drag::Resize { id, .. } = core::mem::replace(&mut self.drag, Drag::None) {
            self.sync_client(id);
        }
    }

    /// The three title-bar button rects (min, max, close) for a window.
    fn button_rects(&self, w: &Window) -> [(i32, TitleButton); 3] {
        let right = w.x + w.w - BORDER;
        [
            (right - 3 * BTN_W, TitleButton::Minimize),
            (right - 2 * BTN_W, TitleButton::Maximize),
            (right - BTN_W, TitleButton::Close),
        ]
    }

    /// Handle a click on the desktop shell (Start button, open start menu, or a
    /// desktop icon). Returns true if the click was consumed. Launch/power
    /// requests are queued in `pending`/`pending_power` for the desktop loop.
    fn shell_click(&mut self, cx: i32, cy: i32) -> bool {
        // The power confirmation: its button confirms, any other click cancels.
        if let Some(code) = self.confirm.take() {
            let (_, ok, _) = confirm_rects(self.width, self.height);
            if hit(cx, cy, ok) {
                self.pending_power = code;
            }
            return true;
        }
        // The shell offer: one of its four buttons; a click elsewhere is ignored.
        if self.offer.is_some() {
            let (_, buttons) = offer_rects(self.width, self.height, self.osk_shown.then(|| crate::osk::Osk::panel(self.width, self.height).1));
            const REPLY: [u8; 4] = [1, 2, 3, 0];
            if let Some(i) = buttons.iter().position(|&b| hit(cx, cy, b)) {
                self.answer_offer(REPLY[i]);
            }
            return true;
        }
        // The Kios service PIN: its keypad; a click outside closes it.
        if self.mob.pin.is_some() {
            self.pin_click(cx, cy);
            return true;
        }
        // The on-screen keyboard: a key types, the rest of its panel is inert.
        if self.osk_shown {
            let (w, h) = (self.width, self.height);
            // an open accent bar: a cell replaces the letter just typed; any
            // other press closes the bar (and goes on as usual)
            if let Some(k) = self.osk.as_mut() {
                if k.accent.is_some() {
                    let pick = k.accent_keys(w, h).into_iter().find(|(r, _)| hit(cx, cy, *r)).map(|(_, c)| c);
                    k.accent = None;
                    self.osk_dirty = true;
                    if let Some(c) = pick {
                        crate::keyboard::push_typed('\u{8}');
                        crate::keyboard::push_typed(c);
                        return true;
                    }
                }
            }
            // one-handed: the strip beside it -- upper half = other side,
            // lower half = full width
            if let Some((sx, sy, sw, sh)) = crate::osk::Osk::side(w, h) {
                if hit(cx, cy, (sx, sy, sw, sh)) {
                    crate::osk::set_hand(if cy >= sy + sh / 2 { 0 } else if crate::osk::hand() == 1 { 2 } else { 1 });
                    self.osk_dirty = true;
                    return true;
                }
            }
            if let Some(key) = self.osk.as_ref().and_then(|k| k.hit(w, h, cx, cy)) {
                self.osk_press(key);
                return true;
            }
            if self.in_osk(cx, cy) {
                return true;
            }
        }
        // The toast: a click opens the action center.
        let now = crate::interrupts::ticks();
        if !self.center_open && crate::notify::toast(now).is_some() && hit(cx, cy, toast_rect(self.width)) {
            crate::notify::dismiss_toast();
            self.center_open = true;
            crate::notify::mark_all_read();
            return true;
        }
        // Tablet, phone and kiosk shells (wm_mobile.rs).
        if let Some(used) = self.mobile_click(cx, cy) {
            return used;
        }
        // The network icon in the tray opens Jaringan (status, Wi-Fi).
        if hit(cx, cy, net_rect(self.width, self.height)) {
            self.pending = Some(String::from("mjaring"));
            self.start_open = false;
            self.center_open = false;
            return true;
        }
        // The bell in the tray opens / closes the action center.
        if hit(cx, cy, bell_rect(self.width, self.height)) {
            self.center_open = !self.center_open;
            self.start_open = false;
            if self.center_open {
                crate::notify::mark_all_read();
            }
            return true;
        }
        if self.center_open {
            if hit(cx, cy, center_rect(self.width, self.height)) {
                if hit(cx, cy, center_clear_rect(self.width, self.height)) {
                    crate::notify::clear();
                } else {
                    let notes = crate::notify::list();
                    for (i, n) in notes.iter().rev().take(center_cards(self.width, self.height)).enumerate() {
                        if hit(cx, cy, center_card_rect(self.width, self.height, i)) {
                            crate::notify::remove(n.id);
                            break;
                        }
                    }
                }
                return true;
            }
            self.center_open = false;
            return true;
        }
        // Right-click menu open: an item runs, anywhere else just closes it.
        if let Some((mx, my)) = self.ctx_menu.take() {
            let app = self.ctx_app.take();
            let items: &[(&str, &str)] = if app.is_some() { &APP_ITEMS } else { &CTX_ITEMS };
            if let Some(i) = (0..items.len()).find(|&i| hit(cx, cy, ctx_item_rect(mx, my, i))) {
                self.pending = Some(match (app, items[i].0) {
                    (Some(name), "@buka") => name,
                    (Some(name), what) => alloc::format!("{}:{}", &what[1..], name),
                    (None, what) => String::from(what),
                });
                self.close_start();
            }
            return true;
        }
        // Start menu open: route the click into it, or close on an outside click.
        if self.start_open {
            let (x, y) = menu_origin(self.height);
            if cx >= x && cx < x + SM_W && cy >= y && cy < y + SM_H {
                for i in 0..CATEGORIES.len() {
                    if hit(cx, cy, rail_rect(self.height, i)) {
                        self.show_cat(i);
                        self.search.clear();
                        self.results.clear();
                        return true;
                    }
                }
                if !self.search.is_empty() {
                    for i in 0..self.results.len().min(MAX_RESULTS) {
                        if hit(cx, cy, result_rect(self.height, i)) {
                            self.pending = Some(self.results[i].action.clone());
                            self.close_start();
                            return true;
                        }
                    }
                }
                if let Some(i) = (0..2).find(|&i| self.search.is_empty() && hit(cx, cy, pager_rect(self.height, i))) {
                    self.turn_page(i as i32 * 2 - 1);
                    return true;
                }
                if self.search.is_empty() {
                    if let Some((name, _)) = self.card_at(cx, cy) {
                        self.pending = Some(String::from(name));
                        self.close_start();
                        return true;
                    }
                }
                let py = y + SM_H - SM_FTR + 10;
                for (bx, bw, code, _) in power_buttons(self.height) {
                    if hit(cx, cy, (bx, py, bw, 26)) {
                        // sleep at once; shutdown and restart ask first
                        if code == 3 {
                            self.pending_power = code;
                        } else {
                            self.confirm = Some(code);
                        }
                        self.close_start();
                    }
                }
                return true;
            }
            self.close_start();
            return true; // outside click closes the menu (and is consumed)
        }
        // Start button on the taskbar.
        if cy >= self.height - TASKBAR_H && cx >= 6 && cx < 6 + START_W {
            self.start_open = true;
            return true;
        }
        // Desktop icons: double-click launches (two clicks within ~0.6 s).
        let icons = desktop_icons();
        for i in 0..icons.len() {
            let (ix, iy) = icon_rect(i);
            if cx >= ix && cx < ix + ICON_W && cy >= iy && cy < iy + ICON_H {
                let now = crate::interrupts::ticks();
                if self.last_icon.0 == i && now.saturating_sub(self.last_icon.1) < 11 {
                    self.pending = Some(String::from(icons[i].0));
                    self.last_icon = (usize::MAX, 0);
                } else {
                    self.last_icon = (i, now);
                }
                return true;
            }
        }
        false
    }

    /// The full-screen window when it is the top window of this desktop.
    fn fs_window(&self) -> Option<&Window> {
        let (id, _, _) = self.fullscreen?;
        let top = self.windows.iter().rev().find(|w| w.workspace == self.workspace && w.state != WinState::Minimized)?;
        (top.id == id && top.canvas.is_some()).then_some(top)
    }

    /// Close the Start menu and forget its search.
    /// The cards of the shown category's page, the page (0-based) and how many
    /// there are.
    fn start_cards(&self) -> (Vec<(&'static str, &'static str)>, usize, usize) {
        let apps = cat_apps(self.start_cat);
        let pages = apps.len().div_ceil(SM_PAGE).max(1);
        let page = self.start_page.min(pages - 1);
        (apps.into_iter().skip(page * SM_PAGE).take(SM_PAGE).collect(), page, pages)
    }

    fn card_at(&self, x: i32, y: i32) -> Option<(&'static str, &'static str)> {
        let (cards, _, _) = self.start_cards();
        (0..cards.len()).find(|&j| hit(x, y, card_rect(self.height, j))).map(|j| cards[j])
    }

    /// The app of the open Start menu (a card, a search result) at (x, y).
    fn start_app_at(&self, x: i32, y: i32) -> Option<String> {
        if !self.start_open || self.layout() != Layout::Desktop || self.confirm.is_some() {
            return None;
        }
        let name = if self.search.is_empty() {
            self.card_at(x, y).map(|(name, _)| String::from(name))
        } else {
            let i = (0..self.results.len().min(MAX_RESULTS)).find(|&i| hit(x, y, result_rect(self.height, i)))?;
            Some(self.results[i].action.clone()).filter(|_| self.results[i].kind == crate::search::Kind::App)
        };
        name.filter(|n| !n.starts_with('@'))
    }

    /// Show category `i` (its first page, when it was not shown).
    fn show_cat(&mut self, i: usize) {
        if self.start_cat != i {
            self.start_cat = i;
            self.start_page = 0;
        }
    }

    /// The next (1) or the previous (-1) page of cards; false = there is none.
    fn turn_page(&mut self, by: i32) -> bool {
        let (_, page, pages) = self.start_cards();
        let to = (page as i32 + by).clamp(0, pages as i32 - 1) as usize;
        let turned = to != page;
        self.start_page = to;
        turned
    }

    fn close_start(&mut self) {
        self.start_page = 0;
        self.start_open = false;
        self.search_armed = false;
        self.search.clear();
        self.results.clear();
        self.sel = 0;
        self.pad_card = None;
    }

    /// Start a window animation (only on the live desktop, with animations
    /// on). Not before its first frame: the session's own windows grew in at
    /// their creation rects and then jumped to the laid-out ones.
    fn animate(&mut self, id: u32, rect: (i32, i32, i32, i32), opening: bool) {
        if opening {
            self.animate_move(id, scaled_rect(rect, 70), rect, (90, 200), true);
        } else {
            self.animate_move(id, rect, scaled_rect(rect, 75), (200, 30), false);
        }
    }

    fn animations_live(&self) -> bool {
        self.animations && crate::interactive::is_active() && crate::boot::first_frame_shown()
    }

    fn animate_move(&mut self, id: u32, from: (i32, i32, i32, i32), to: (i32, i32, i32, i32), alpha: (i32, i32), opening: bool) {
        if !self.animations_live() {
            return;
        }
        self.anims.retain(|a| a.id != id);
        if self.anims.len() < 16 {
            self.anims.push(Anim { id, from, to, alpha, start: crate::interrupts::ticks(), opening });
        }
    }

    /// Switch the visible workspace; the new one's windows slide in.
    fn set_workspace(&mut self, ws: u8) {
        if ws != self.workspace && self.animations_live() {
            self.ws_anim = Some((crate::interrupts::ticks(), if ws > self.workspace { 1 } else { -1 }));
        }
        self.workspace = ws;
        self.drag = Drag::None;
    }

    /// The compositor's copy of the scene mid-slide: its windows shifted
    /// (eased out) toward their places. Hit-testing uses the real rects.
    fn apply_transition(&mut self) {
        let Some((start, dir)) = self.ws_anim else { return };
        let age = self.frame.max(crate::interrupts::ticks()).saturating_sub(start).min(WS_TICKS) as i32;
        let left = WS_TICKS as i32 - age;
        let off = dir * self.width / 3 * left * left / (WS_TICKS as i32 * WS_TICKS as i32);
        if off == 0 {
            return;
        }
        let ws = self.workspace;
        for w in self.windows.iter_mut().filter(|w| w.workspace == ws) {
            w.x += off;
        }
    }

    /// The window in pointer-lock mode while it has the focus (the top window
    /// of the workspace, not minimized, no shell menu open).
    fn lock_active(&self) -> Option<u32> {
        let id = self.pointer_lock?;
        if self.start_open || self.ctx_menu.is_some() || self.confirm.is_some() || self.center_open {
            return None;
        }
        let top = self.windows.iter().filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized).next_back()?;
        (top.id == id).then_some(id)
    }

    /// Which title button (if any) is under (x, y), on the top-most window there.
    fn title_button_at(&self, x: i32, y: i32) -> Option<(u32, TitleButton)> {
        let idx = self.window_at(x, y)?;
        let w = &self.windows[idx];
        if y >= w.y + TITLE_H {
            return None;
        }
        for (bx, btn) in self.button_rects(w) {
            if x >= bx && x < bx + BTN_W {
                return Some((w.id, btn));
            }
        }
        None
    }

    fn press_button(&mut self, id: u32, btn: TitleButton) {
        match btn {
            TitleButton::Close => {
                // a program that opted in saves first: send it CLOSE (a
                // second click while that is pending closes it anyway)
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                    if w.close_events && !w.close_pending && w.hears() {
                        w.close_pending = true;
                        w.push_event(pack_event(bz_abi::pointer_event::CLOSE, 0, 0, 0));
                        return;
                    }
                }
                let mut rect = None;
                if let Some(w) = self.windows.iter().find(|w| w.id == id) {
                    if w.owner != 0 {
                        self.closed_owners.push(w.owner);
                    }
                    if w.workspace == self.workspace && w.state != WinState::Minimized {
                        rect = Some((w.x, w.y, w.w, w.h));
                    }
                }
                self.windows.retain(|w| w.id != id);
                if let Some(r) = rect {
                    self.animate(id, r, false);
                }
            }
            TitleButton::Minimize => {
                let mut fly = None;
                let ws = self.workspace;
                if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
                    if w.state != WinState::Minimized {
                        if w.state == WinState::Normal {
                            w.saved = (w.x, w.y, w.w, w.h);
                        }
                        if w.workspace == ws {
                            fly = Some((w.x, w.y, w.w, w.h));
                        }
                        w.was_max = w.state == WinState::Maximized;
                        w.state = WinState::Minimized;
                    }
                }
                if let Some(r) = fly {
                    let to = self.task_button_rect(id);
                    self.animate_move(id, r, to, (210, 60), false);
                }
            }
            TitleButton::Maximize => self.toggle_maximize(id),
        }
    }

    fn toggle_maximize(&mut self, id: u32) {
        let at = self.windows.iter().find(|w| w.id == id).map_or(0, |w| w.x + w.w / 2);
        let (ax, ay, aw, ah) = self.work_area_at(at);
        if let Some(w) = self.windows.iter_mut().find(|w| w.id == id) {
            match w.state {
                WinState::Maximized => {
                    let (sx, sy, sw, sh) = w.saved;
                    w.x = sx;
                    w.y = sy;
                    w.w = sw;
                    w.h = sh;
                    w.state = WinState::Normal;
                }
                _ => {
                    if w.state == WinState::Normal {
                        w.saved = (w.x, w.y, w.w, w.h);
                    }
                    w.x = ax;
                    w.y = ay;
                    w.w = aw;
                    w.h = ah;
                    w.state = WinState::Maximized;
                }
            }
        }
        self.sync_client(id);
    }

    /// A resizable window's frame changed: resize its pixels to the client
    /// area and tell the program (RESIZE event).
    fn sync_client(&mut self, id: u32) {
        let Some(w) = self.windows.iter_mut().find(|w| w.id == id) else { return };
        if !w.resizable || w.state == WinState::Minimized {
            return;
        }
        let Some(canvas) = w.canvas.clone() else { return };
        let (cw, ch) = ((w.w - 2 * BORDER).max(1), (w.h - TITLE_H - 2 * BORDER).max(1));
        if resize_canvas(&canvas, cw, ch) {
            w.push_event(pack_event(bz_abi::pointer_event::RESIZE, cw, ch, 0));
        }
    }

    /// Raise a window to the top and restore it if minimized.
    fn focus(&mut self, id: u32) {
        if let Some(idx) = self.windows.iter().position(|w| w.id == id) {
            if self.windows[idx].state == WinState::Minimized {
                let from = self.task_button_rect(id);
                let w = &mut self.windows[idx];
                // as it was: maximized, or where it stood
                if core::mem::take(&mut w.was_max) {
                    w.state = WinState::Maximized;
                } else {
                    (w.x, w.y, w.w, w.h) = w.saved;
                    w.state = WinState::Normal;
                }
                let (sx, sy, sw, sh) = (w.x, w.y, w.w, w.h);
                self.sync_client(id);
                self.animate_move(id, from, (sx, sy, sw, sh), (60, 210), true);
            }
            let win = self.windows.remove(idx);
            self.windows.push(win);
            self.fit_window(id);
        }
    }

    /// One window with its frame, shadow and contents, where it is.
    fn draw_window(&self, canvas: &mut Canvas, win: &Window, active: bool, th: &theme::Theme, radius: i32) {
        let bt = th.border_thickness;

        // Drop shadow per theme style.
        match th.shadow_style {
            theme::ShadowStyle::None => {}
            theme::ShadowStyle::Soft => {
                // Only where the window does not cover it (G1: the body
                // used to be painted over a full-size shadow).
                shadow_rounded(canvas, win.x, win.y, win.w, win.h, 4, 5, radius, th.shadow);
            }
            theme::ShadowStyle::HardOffset => {
                canvas.fill_rect(win.x + win.w, win.y + 8, 8, win.h, th.shadow);
                canvas.fill_rect(win.x + 8, win.y + win.h, win.w - 8, 8, th.shadow);
            }
        }

        // Body + border (rounded). An app window's client area is about
        // to be covered by its canvas: paint only around it.
        match &win.canvas {
            Some(app) => {
                let (aw, ah) = {
                    let a = app.lock();
                    (a.w, a.h)
                };
                let top = BORDER + TITLE_H;
                let vis_w = aw.min(win.w - 2 * BORDER).max(0);
                let vis_h = ah.min(win.h - TITLE_H - 2 * BORDER).max(0);
                fill_rounded_rows(canvas, win.x, win.y, win.w, win.h, radius, th.win_body, 0, top);
                fill_rounded_rows(canvas, win.x, win.y, win.w, win.h, radius, th.win_body, top + vis_h, win.h);
                canvas.fill_rect(win.x, win.y + top, BORDER, vis_h, th.win_body);
                canvas.fill_rect(win.x + BORDER + vis_w, win.y + top, win.w - BORDER - vis_w, vis_h, th.win_body);
            }
            None => fill_rounded(canvas, win.x, win.y, win.w, win.h, radius, th.win_body),
        }
        outline_rounded(canvas, win.x, win.y, win.w, win.h, radius, bt, th.win_border);

        let title_bg = if active { th.win_title_active } else { th.win_title_inactive };
        let title_color = if active {
            th.title_text
        } else if th.glass > 0 {
            crate::theme::LICHEN
        } else {
            th.text
        };
        match th.title_style {
            theme::TitleStyle::Tab => {
                let tab_w = (win.w / 2).min(180).max(80);
                title_fill(canvas, win.x, win.y, tab_w + 2 * bt, radius, bt, title_bg);
                canvas.draw_text(win.x + 8, win.y + 5, &win.title, title_color, win.x + tab_w);
            }
            theme::TitleStyle::Beveled => {
                canvas.fill_rect(win.x + bt, win.y + bt, win.w - 2 * bt, TITLE_H, title_bg);
                let light = shift(title_bg, 60);
                canvas.fill_rect(win.x + bt, win.y + bt, win.w - 2 * bt, 2, light);
                canvas.fill_rect(win.x + bt, win.y + bt, 2, TITLE_H, light);
                canvas.fill_rect(win.x + bt, win.y + bt + TITLE_H - 2, win.w - 2 * bt, 2, th.win_border);
                canvas.draw_text(win.x + 8, win.y + 5, &win.title, title_color, win.x + win.w - 8);
            }
            theme::TitleStyle::Flat => {
                // Inside the rounded top corners and their border.
                title_fill(canvas, win.x, win.y, win.w, radius, bt, title_bg);
                canvas.draw_text(win.x + 8, win.y + 5, &win.title, title_color, win.x + win.w - 3 * BTN_W - 4);
            }
        }

        // Glass themes mark the focused window with a lotus hairline.
        if active && th.glass > 0 {
            canvas.fill_rect(win.x + radius, win.y, win.w - 2 * radius, 2, th.accent);
        }

        // Title-bar control buttons (minimize / maximize / close).
        self.draw_title_buttons(canvas, win, &th, title_color);

        if let Some(app) = &win.canvas {
            Self::blit_app(canvas, win, app, radius, bt);
        } else {
            let mut ty = win.y + TITLE_H + 8;
            let body_bottom = win.y + win.h - 6;
            for line in &win.lines {
                if ty > body_bottom {
                    break;
                }
                if line.contains('\u{1b}') {
                    Self::draw_ansi_line(canvas, win.x + 8, ty, line, th.text, win.x + win.w - 6);
                } else {
                    canvas.draw_text(win.x + 8, ty, line, th.text, win.x + win.w - 6);
                }
                ty += gfx::glyph_height() as i32 + 3;
            }
            if let Some((row, col)) = win.caret {
                let gh = gfx::glyph_height() as i32;
                let cx = win.x + 8 + col as i32 * gfx::glyph_width() as i32;
                let cy = win.y + TITLE_H + 8 + row as i32 * (gh + 3);
                if cy + gh <= body_bottom && cx + 2 < win.x + win.w - 6 {
                    canvas.fill_rect(cx, cy, 2, gh, th.text);
                }
            }
        }
        for i in 0..3 {
            let gx = win.x + win.w - 4 - i * 4;
            let gy = win.y + win.h - 4;
            canvas.fill_rect(gx, gy - i * 4, 3, 3, th.win_title_active);
        }
        aa_corners(canvas, win.x, win.y, win.w, win.h, radius, th.win_border);
    }

    fn compose(&self, canvas: &mut Canvas) {
        let th = theme::current();
        if let Some(win) = self.fs_window() {
            // Exclusive full screen: the window's pixels are the frame.
            let _z = crate::profile::Guard::new("compose:fullscreen");
            if let Some(app) = &win.canvas {
                let a = app.lock();
                if a.w < self.width || a.h < self.height {
                    canvas.fill_rect(0, 0, self.width, self.height, gfx::rgb(0, 0, 0));
                }
                drop(a);
                Self::blit_app(canvas, win, app, 0, 0);
            }
            self.draw_osd(canvas, &th);
            self.draw_confirm(canvas, &th);
            self.draw_offer(canvas, &th);
            self.draw_shell_fade(canvas);
            self.draw_dim(canvas);
            return;
        }
        {
            let _z = crate::profile::Guard::new("compose:wallpaper");
            crate::wallpaper::paint(canvas, &th, self.workspace);
        }
        if self.has_taskbar() {
            let _z = crate::profile::Guard::new("compose:icons");
            let (mx, my) = self.cursor;
            let icons = desktop_icons();
            let hot = (0..icons.len()).position(|i| {
                let (ix, iy) = icon_rect(i);
                mx >= ix && mx < ix + ICON_W && my >= iy && my < iy + ICON_H
            });
            let mut key = gfx::mix(theme_key(&th), hot.map_or(u64::MAX, |i| i as u64));
            key = gfx::mix(key, crate::icons::cache_key());
            let (_, last_y) = icon_rect(icons.len() - 1);
            cached_layer(&ICON_LAYER, canvas, 0, 0, ICON_W + 40, last_y + ICON_H + 8, key, |c| self.draw_desktop_icons(c, &th));
        }
        self.draw_shell_back(canvas, &th);
        let zw = crate::profile::Guard::new("compose:windows");

        let visible: Vec<&Window> = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized && !self.opening(w.id))
            .collect();
        let top_id = visible.last().map(|w| w.id);
        let radius = if self.rounded && th.title_style != theme::TitleStyle::Beveled {
            8
        } else {
            0
        };

        for win in &visible {
            // In a parallel compose, a window (with its shadow) entirely in
            // the other band is that band's work.
            if !canvas.rows_visible(win.y - 10, win.h + 20) {
                continue;
            }
            self.draw_window(canvas, win, Some(win.id) == top_id, &th, radius);
        }

        self.draw_anims(canvas, &th, radius);
        drop(zw);
        if self.has_taskbar() {
            let _zt = crate::profile::Guard::new("compose:taskbar");
            let key = self.taskbar_key(&th);
            cached_layer(&TASKBAR_LAYER, canvas, 0, self.height - TASKBAR_H, self.width, TASKBAR_H, key, |c| self.draw_taskbar(c, &th));
        }
        if self.layout() == Layout::Desktop {
            self.draw_start_menu(canvas, &th);
        }
        if self.has_taskbar() {
            self.draw_ctx_menu(canvas, &th);
            self.draw_center(canvas, &th);
        }
        self.draw_shell_front(canvas, &th);
        self.draw_toast(canvas, &th);
        self.draw_osk(canvas, &th);
        self.draw_ripple(canvas, &th);
        self.draw_osd(canvas, &th);
        self.draw_confirm(canvas, &th);
        self.draw_offer(canvas, &th);
        self.draw_shell_fade(canvas);
        self.draw_dim(canvas);
    }

    /// Brightness below 100 % without a backlight: the whole picture darker.
    /// Close the shell offer with a reply (0 not now, 1 yes, 2 always, 3
    /// never); `shell_poll` passes it on outside the lock.
    fn answer_offer(&mut self, reply: u8) {
        if self.offer.take().is_some() {
            OFFER_REPLY.store(reply + 1, core::sync::atomic::Ordering::Relaxed);
        }
    }

    /// A new shell fades in from dark (eased out).
    fn draw_shell_fade(&self, canvas: &mut Canvas) {
        let Some(start) = self.shell_anim else { return };
        let age = self.frame.max(crate::interrupts::ticks()).saturating_sub(start).min(SHELL_TICKS) as i32;
        let left = SHELL_TICKS as i32 - age;
        let a = 230 * left * left / (SHELL_TICKS as i32 * SHELL_TICKS as i32);
        if a > 0 {
            blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), a as u8);
        }
    }

    /// The shell offer: "Ganti ke <shell>?", why, and four replies.
    fn draw_offer(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some((_, title, why)) = &self.offer else { return };
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), 110);
        let ((x, y, w, h), buttons) = offer_rects(self.width, self.height, self.osk_shown.then(|| crate::osk::Osk::panel(self.width, self.height).1));
        blend_rounded(canvas, x + 4, y + 6, w, h, 14, th.shadow, 120);
        panel(canvas, th, x, y, w, h, 14);
        outline_rounded(canvas, x, y, w, h, 14, 1, th.win_border);
        let head = alloc::format!("Ganti ke {}?", title);
        let head = gfx::ellipsize(&head, gfx::TextStyle::Heading, w - 44);
        canvas.draw_text_styled(x + 22, y + 20, &head, th.text, x + w - 20, gfx::TextStyle::Heading);
        let why = gfx::ellipsize(why, gfx::TextStyle::Body, w - 44);
        canvas.draw_text_styled(x + 22, y + 56, &why, darken(th.text, 30), x + w - 20, gfx::TextStyle::Body);
        let note = gfx::ellipsize("Perangkat berubah. Ubah pilihan di Pengaturan > Perangkat.", gfx::TextStyle::Body, w - 44);
        canvas.draw_text_styled(x + 22, y + 82, &note, darken(th.text, 50), x + w - 20, gfx::TextStyle::Body);
        let (cx, cy) = self.cursor;
        for (i, (label, b)) in ["Ya", "Selalu", "Tidak pernah", "Nanti"].iter().zip(buttons).enumerate() {
            let (bx, by, bw, bh) = b;
            if i == 0 {
                fill_rounded(canvas, bx, by, bw, bh, 8, if hit(cx, cy, b) { shift(th.accent, 24) } else { th.accent });
            } else if hit(cx, cy, b) {
                fill_rounded(canvas, bx, by, bw, bh, 8, shift(th.taskbar_bg, 34));
            } else {
                outline_rounded(canvas, bx, by, bw, bh, 8, 1, th.win_border);
            }
            let style = if i == 0 { gfx::TextStyle::Strong } else { gfx::TextStyle::Body };
            let label = gfx::ellipsize(label, style, bw - 8);
            let lw = gfx::text_width(&label, style);
            let fg = if i == 0 { gfx::rgb(0xFF, 0xFF, 0xFF) } else { th.text };
            canvas.draw_text_styled(bx + (bw - lw) / 2, by + 10, &label, fg, bx + bw, style);
        }
    }

    fn draw_dim(&self, canvas: &mut Canvas) {
        let a = crate::handheld::dim_alpha();
        if a > 0 {
            blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), a);
        }
    }

    /// Blit an app window's canvas (or its shared-memory surface) into the
    /// client area, clipped to the window and the screen.
    fn blit_app(canvas: &mut Canvas, win: &Window, app: &SharedCanvas, radius: i32, bt: i32) {
        let app = app.lock();
        let shown = app.front.as_ref().unwrap_or(&app.pixels);
        let ox = win.x + BORDER;
        let oy = win.y + BORDER + TITLE_H;
        let vis_w = app.w.min(win.w - 2 * BORDER).max(0);
        let vis_h = app.h.min(win.h - TITLE_H - 2 * BORDER).max(0);
        // Row copies, clipped to the screen once (G1: this was a
        // bounds-checked put() per pixel, most of a compose).
        let cw = canvas.width as i32;
        let x0 = ox.max(0);
        let x1 = (ox + vis_w).min(cw);
        let y0 = oy.max(canvas.y0 as i32);
        let y1 = (oy + vis_h).min(canvas.y1 as i32);
        if x1 > x0 {
            let src_col = (x0 - ox) as usize;
            for py in y0..y1 {
                // The client area reaches into the window's rounded bottom
                // corners: keep those rows inside the curve and its border.
                let row = py - win.y;
                let (mut a, mut b) = (x0, x1);
                if radius > 0 && row >= win.h - radius {
                    let cut = corner_inset(win.h - 1 - row, radius) + bt.max(1);
                    a = a.max(win.x + cut);
                    b = b.min(win.x + win.w - cut);
                    if b <= a {
                        continue;
                    }
                }
                let (n, src_col) = ((b - a) as usize, src_col + (a - x0) as usize);
                let dst = canvas.at(a as usize, py as usize);
                match &app.surface {
                    Some(s) => s.copy_row(app.w, (py - oy) as usize, src_col, &mut canvas.pixels[dst..dst + n]),
                    None => {
                        let src = ((py - oy) as usize) * app.w as usize + src_col;
                        if app.clear {
                            mix_row(&mut canvas.pixels[dst..dst + n], &shown[src..src + n]);
                        } else {
                            canvas.pixels[dst..dst + n].copy_from_slice(&shown[src..src + n]);
                        }
                    }
                }
            }
        }
    }

    /// Is window `id` still growing in (not drawn yet)?
    fn opening(&self, id: u32) -> bool {
        self.anims.iter().any(|a| a.opening && a.id == id)
    }

    /// Ghost frames of opening and closing windows.
    fn draw_anims(&self, canvas: &mut Canvas, th: &theme::Theme, radius: i32) {
        for a in &self.anims {
            let age = self.frame.saturating_sub(a.start).min(ANIM_TICKS) as i32;
            let t = ANIM_TICKS as i32;
            // eased out: fast at first, settling at the end
            let k = 256 - 256 * (t - age) * (t - age) / (t * t);
            let lerp = |p: i32, q: i32| p + (q - p) * k / 256;
            let (sx, sy, sw, sh) = (lerp(a.from.0, a.to.0), lerp(a.from.1, a.to.1), lerp(a.from.2, a.to.2), lerp(a.from.3, a.to.3));
            let alpha = lerp(a.alpha.0, a.alpha.1).clamp(0, 255);
            if sw < 8 || sh < 8 {
                continue;
            }
            let title = (TITLE_H * sh / a.to.3.max(a.from.3).max(1)).clamp(4, TITLE_H);
            let r = radius.min(sh / 2).min(sw / 2);
            blend_rounded(canvas, sx, sy, sw, sh, r, th.win_body, alpha as u8);
            blend_rounded(canvas, sx, sy, sw, title, r, th.win_title_active, alpha as u8);
        }
    }

    /// The newest notification as a card in the top-right corner.
    fn draw_toast(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if self.center_open {
            return;
        }
        let Some(n) = crate::notify::toast(self.frame.max(crate::interrupts::ticks())) else { return };
        let (x, y, w, h) = toast_rect(self.width);
        blend_rounded(canvas, x + 3, y + 5, w, h, 12, th.shadow, 110);
        panel(canvas, th, x, y, w, h, 12);
        if th.glass > 0 {
            blend_rounded(canvas, x, y, w, h, 12, th.taskbar_bg, 110);
        }
        outline_rounded(canvas, x, y, w, h, 12, 1, th.win_border);
        fill_rounded(canvas, x + 10, y + 12, 4, h - 24, 2, th.accent);
        self.draw_note_text(canvas, th, &n, x + 22, y + 9, x + w - 12);
    }

    /// App + time, title, body of a notification from (x, y).
    fn draw_note_text(&self, canvas: &mut Canvas, th: &theme::Theme, n: &crate::notify::Note, x: i32, y: i32, max_x: i32) {
        let muted = if th.glass > 0 { crate::theme::LICHEN } else { darken(th.text, 40) };
        let head = alloc::format!("{}  {:02}:{:02}", n.app, n.time.0, n.time.1);
        // a line that does not fit ends in "..." instead of being clipped mid-word
        let fit = |t: &str, st: gfx::TextStyle| gfx::ellipsize(t, st, max_x - x).into_owned();
        canvas.draw_text_styled(x, y, &fit(&head, gfx::TextStyle::Body), muted, max_x, gfx::TextStyle::Body);
        canvas.draw_text_styled(x, y + 19, &fit(&n.title, gfx::TextStyle::Strong), th.text, max_x, gfx::TextStyle::Strong);
        canvas.draw_text_styled(x, y + 38, &fit(&n.body, gfx::TextStyle::Body), th.text, max_x, gfx::TextStyle::Body);
    }

    /// The action center: every notification, newest first, "Hapus semua".
    fn draw_center(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if !self.center_open {
            return;
        }
        let (x, y, w, h) = center_rect(self.width, self.height);
        blend_rounded(canvas, x + 4, y + 6, w, h, 12, th.shadow, 110);
        panel(canvas, th, x, y, w, h, 12);
        if th.glass > 0 {
            blend_rounded(canvas, x, y, w, h, 12, th.taskbar_bg, 120);
        }
        outline_rounded(canvas, x, y, w, h, 12, 1, th.win_border);
        canvas.draw_text_styled(x + 16, y + 14, "Notifikasi", th.text, x + w / 2, gfx::TextStyle::Strong);
        let notes = crate::notify::list();
        let (cx, cy) = self.cursor;
        if !notes.is_empty() {
            let r = center_clear_rect(self.width, self.height);
            if hit(cx, cy, r) {
                fill_rounded(canvas, r.0, r.1, r.2, r.3, 7, shift(th.taskbar_bg, 34));
            } else {
                outline_rounded(canvas, r.0, r.1, r.2, r.3, 7, 1, th.win_border);
            }
            canvas.draw_text(r.0 + 10, r.1 + 5, "Hapus semua", th.text, r.0 + r.2 - 4);
        }
        canvas.fill_rect(x + 1, y + 46, w - 2, 1, th.win_border);
        if notes.is_empty() {
            canvas.draw_text_styled(x + 16, y + 64, "Tidak ada notifikasi.", th.text, x + w - 16, gfx::TextStyle::Body);
            canvas.draw_text_styled(x + 16, y + 84, "Pesan dari aplikasi muncul di sini.", darken(th.text, 40), x + w - 16, gfx::TextStyle::Body);
            return;
        }
        for (i, n) in notes.iter().rev().take(center_cards(self.width, self.height)).enumerate() {
            let (rx, ry, rw, rh) = center_card_rect(self.width, self.height, i);
            let bg = if hit(cx, cy, (rx, ry, rw, rh)) { shift(th.taskbar_bg, 34) } else { shift(th.taskbar_bg, 16) };
            fill_rounded(canvas, rx, ry, rw, rh, 8, bg);
            self.draw_note_text(canvas, th, n, rx + 10, ry + 6, rx + rw - 10);
        }
    }

    /// "Matikan komputer?" with Batal / the action, over a dimmed desktop.
    fn draw_confirm(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some(code) = self.confirm else { return };
        blend_rounded(canvas, 0, 0, self.width, self.height, 0, gfx::rgb(0, 0, 0), 110);
        let ((x, y, w, h), ok, cancel) = confirm_rects(self.width, self.height);
        blend_rounded(canvas, x + 4, y + 6, w, h, 14, th.shadow, 120);
        panel(canvas, th, x, y, w, h, 14);
        outline_rounded(canvas, x, y, w, h, 14, 1, th.win_border);
        let (title, body, action) = if code == 2 {
            ("Mulai ulang komputer?", "Aplikasi yang terbuka akan ditutup.", "Mulai ulang")
        } else {
            ("Matikan komputer?", "Aplikasi yang terbuka akan ditutup.", "Matikan")
        };
        canvas.draw_text_styled(x + 22, y + 20, title, th.text, x + w - 20, gfx::TextStyle::Heading);
        canvas.draw_text_styled(x + 22, y + 56, body, darken(th.text, 30), x + w - 20, gfx::TextStyle::Body);
        let (cx, cy) = self.cursor;
        let (ox, oy, ow, oh) = ok;
        let red = gfx::rgb(0xC0, 0x39, 0x2B);
        fill_rounded(canvas, ox, oy, ow, oh, 8, if hit(cx, cy, ok) { shift(red, 30) } else { red });
        let lw = gfx::text_width(action, gfx::TextStyle::Strong);
        canvas.draw_text_styled(ox + (ow - lw) / 2, oy + 8, action, gfx::rgb(0xFF, 0xFF, 0xFF), ox + ow, gfx::TextStyle::Strong);
        let (bx, by, bw, bh) = cancel;
        if hit(cx, cy, cancel) {
            fill_rounded(canvas, bx, by, bw, bh, 8, shift(th.taskbar_bg, 34));
        } else {
            outline_rounded(canvas, bx, by, bw, bh, 8, 1, th.win_border);
        }
        let cw = gfx::text_width("Batal", gfx::TextStyle::Body);
        canvas.draw_text_styled(bx + (bw - cw) / 2, by + 8, "Batal", th.text, bx + bw, gfx::TextStyle::Body);
        canvas.draw_text_styled(x + 22, y + h - 42, "Enter / Esc", darken(th.text, 50), ox - 8, gfx::TextStyle::Body);
    }

    /// The on-screen display: a pill at the top centre, text and a level bar.
    fn draw_osd(&self, canvas: &mut Canvas, th: &theme::Theme) {
        let Some((text, level, _)) = &self.osd else { return };
        let w = 320;
        let h = if *level >= 0 { 66 } else { 44 };
        let x = (self.width - w) / 2;
        let y = 36;
        blend_rounded(canvas, x + 3, y + 5, w, h, 16, th.shadow, 110);
        panel(canvas, th, x, y, w, h, 16);
        outline_rounded(canvas, x, y, w, h, 16, 1, th.win_border);
        canvas.draw_text_styled(x + 20, y + 12, text, th.text, x + w - 20, gfx::TextStyle::Strong);
        if *level >= 0 {
            let (bx, by, bw) = (x + 20, y + 42, w - 40);
            fill_rounded(canvas, bx, by, bw, 10, 5, shift(th.taskbar_bg, 30));
            let fill = bw * (*level).clamp(0, 100) / 100;
            if fill > 0 {
                fill_rounded(canvas, bx, by, fill.max(10), 10, 5, th.accent);
            }
        }
    }

    /// The colours of ANSI SGR 30..37 (and 90..97, brighter), tuned to read on
/// the dark window bodies of the default theme.
const ANSI: [Color; 16] = [
    gfx::rgb(0x55, 0x5E, 0x58),
    gfx::rgb(0xE5, 0x73, 0x5F),
    gfx::rgb(0x7C, 0xC4, 0xA4),
    gfx::rgb(0xE9, 0xB4, 0x4C),
    gfx::rgb(0x7F, 0xB2, 0xD9),
    gfx::rgb(0xC7, 0x92, 0xEA),
    gfx::rgb(0x6C, 0xD3, 0xD3),
    gfx::rgb(0xD8, 0xE2, 0xDA),
    gfx::rgb(0x8A, 0x96, 0x8E),
    gfx::rgb(0xFF, 0x95, 0x80),
    gfx::rgb(0xA6, 0xE8, 0xC6),
    gfx::rgb(0xFF, 0xD2, 0x7A),
    gfx::rgb(0xA8, 0xD0, 0xF2),
    gfx::rgb(0xE0, 0xB4, 0xFF),
    gfx::rgb(0x9A, 0xEE, 0xEE),
    gfx::rgb(0xFF, 0xFF, 0xFF),
];

/// A text line with ANSI colour codes (`ESC [ n ; ... m`): SGR 0 / 39
/// reset, 1 bold (the bright colour), 30..37 / 90..97 the foreground, 40..47
/// / 100..107 a background band. Other escape sequences are skipped.
fn draw_ansi_line(canvas: &mut Canvas, x: i32, y: i32, line: &str, default: Color, max_x: i32) {
    let gw = gfx::glyph_width() as i32;
    let gh = gfx::glyph_height() as i32;
    let (mut fg, mut bg, mut bold, mut idx): (Option<usize>, Option<usize>, bool, Option<usize>) = (None, None, false, None);
    let mut cx = x;
    let mut run = String::new();
    let chars: Vec<char> = line.chars().collect();
    let mut i = 0;
    let flush = |canvas: &mut Canvas, cx: &mut i32, run: &mut String, color: Color, bg: Option<Color>| {
        if run.is_empty() {
            return;
        }
        let n = run.chars().count() as i32;
        if let Some(b) = bg {
            let w = (n * gw).min(max_x - *cx).max(0);
            canvas.fill_rect(*cx, y - 1, w, gh + 2, b);
        }
        canvas.draw_text(*cx, y, run, color, max_x);
        *cx += n * gw;
        run.clear();
    };
    while i < chars.len() {
        if chars[i] == '\u{1b}' {
            let color = idx.map_or(default, |k| Self::ANSI[k]);
            flush(canvas, &mut cx, &mut run, color, bg.map(|k| Self::ANSI[k]));
            // ESC [ params final
            if chars.get(i + 1) == Some(&'[') {
                let mut j = i + 2;
                let mut params = String::new();
                while j < chars.len() && (chars[j].is_ascii_digit() || chars[j] == ';') {
                    params.push(chars[j]);
                    j += 1;
                }
                if chars.get(j) == Some(&'m') {
                    for p in params.split(';') {
                        match p.parse::<u32>().unwrap_or(0) {
                            0 => {
                                fg = None;
                                bg = None;
                                bold = false;
                            }
                            1 => bold = true,
                            22 => bold = false,
                            39 => fg = None,
                            49 => bg = None,
                            n @ 30..=37 => fg = Some((n - 30) as usize),
                            n @ 90..=97 => fg = Some((n - 90) as usize + 8),
                            n @ 40..=47 => bg = Some((n - 40) as usize),
                            n @ 100..=107 => bg = Some((n - 100) as usize + 8),
                            _ => {}
                        }
                    }
                }
                i = j + 1;
            } else {
                i += 2;
            }
            idx = fg.map(|k| if bold && k < 8 { k + 8 } else { k });
            continue;
        }
        run.push(chars[i]);
        i += 1;
    }
    let color = idx.map_or(default, |k| Self::ANSI[k]);
    flush(canvas, &mut cx, &mut run, color, bg.map(|k| Self::ANSI[k]));
}

/// What this frame shows, element by element, for damage tracking.
    fn scene_desc(&self) -> SceneDesc {
        let th = theme::current();
        let mut global = gfx::mix(theme_key(&th), self.workspace as u64);
        global = gfx::mix_bytes(global, crate::wallpaper::label().as_bytes());
        global = gfx::mix(global, (self.width as u64) << 32 | self.height as u64);
        global = gfx::mix(global, (self.rounded as u64) << 2 | (self.animations as u64) << 1);
        global = gfx::mix(global, crate::icons::cache_key());
        global = gfx::mix(global, self.cursor_scale as u64);
        global = gfx::mix(global, crate::handheld::dim_alpha() as u64 | (crate::display::generation() as u64) << 8);
        // Menus and the click ripple follow the pointer over large areas:
        // while one is up (or was, see `damage`) every frame is a full one.
        let toast = crate::notify::toast(crate::interrupts::ticks());
        let overlay = self.start_open
            || self.ctx_menu.is_some()
            || self.ripple.is_some()
            || self.confirm.is_some()
            || self.center_open
            || !self.anims.is_empty()
            || self.ws_anim.is_some()
            || self.shell_anim.is_some()
            || self.offer.is_some()
            || self.mob.recents
            || self.mob.pin.is_some()
            || toast.is_some();
        global = gfx::mix(global, toast.map_or(0, |n| n.id as u64));
        global = gfx::mix(gfx::mix(global, crate::notify::generation()), self.center_open as u64);
        global = gfx::mix(global, self.confirm.map_or(0, |c| c as u64 + 1));
        global = gfx::mix_bytes(gfx::mix(global, self.sel as u64), self.search.as_bytes());
        global = gfx::mix(global, self.results.len() as u64);
        global = gfx::mix(global, self.pad_card.map_or(0, |c| c as u64 + 1) | (self.start_cat as u64) << 8 | (self.start_open as u64) << 16 | (self.start_page as u64) << 24);
        let fs = self.fs_window().map(|w| w.id);
        global = gfx::mix(global, fs.map_or(0, |i| i as u64 + 1));
        global = gfx::mix(global, self.osk_key());
        global = gfx::mix(global, self.mobile_key());
        if let Some((text, level, _)) = &self.osd {
            global = gfx::mix(gfx::mix_bytes(global, text.as_bytes()), *level as u64 + 1);
        }
        if overlay {
            global = gfx::mix(global, (self.cursor.0 as u32 as u64) << 32 | self.cursor.1 as u32 as u64);
            global = gfx::mix(global, self.start_cat as u64);
            global = gfx::mix(global, self.frame);
        }
        let (mx, my) = self.cursor;
        let hot = (0..desktop_icons().len()).position(|i| {
            let (ix, iy) = icon_rect(i);
            mx >= ix && mx < ix + ICON_W && my >= iy && my < iy + ICON_H
        });
        let top_id = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized)
            .next_back()
            .map(|w| w.id);
        let windows = self
            .windows
            .iter()
            .filter(|w| w.workspace == self.workspace && w.state != WinState::Minimized && !self.opening(w.id))
            .filter(|w| fs.is_none_or(|f| f == w.id))
            .map(|w| {
                let mut k = gfx::mix_bytes(gfx::mix(0, (Some(w.id) == top_id) as u64), w.title.as_bytes());
                for line in &w.lines {
                    k = gfx::mix_bytes(k, line.as_bytes());
                }
                k = gfx::mix(k, w.caret.map_or(u64::MAX, |(r, c)| (r as u64) << 16 | c as u64));
                k = gfx::mix(k, w.state as u64);
                if let Some((id, b)) = self.hover {
                    if id == w.id {
                        k = gfx::mix(k, 1 + b as u64);
                    }
                }
                if let Some(c) = &w.canvas {
                    k = gfx::mix(k, c.lock().gen);
                }
                (w.id, (w.x, w.y, w.w, w.h), k)
            })
            .collect();
        SceneDesc {
            global,
            overlay,
            icons: hot.map_or(u64::MAX, |i| i as u64),
            taskbar: self.taskbar_key(&th),
            windows,
            cursor: cursor_rect(self.cursor, self.pointer_look()),
        }
    }

    /// Everything a cursor-only frame must not change: when this key is the
    /// same as at the last full frame, moving the pointer changes nothing but
    /// the cursor's own pixels. None = not eligible (a menu is open, a drag
    /// or a ripple is running: the pointer position matters to the scene).
    fn cursor_key(&self) -> Option<u64> {
        if self.layout() != Layout::Desktop || self.lock_active().is_some()
            || self.start_open
            || self.ctx_menu.is_some()
            || self.ripple.is_some()
            || self.osd.is_some()
            || self.confirm.is_some()
            || self.center_open
            || !self.anims.is_empty()
            || self.ws_anim.is_some()
            || self.shell_anim.is_some()
            || self.offer.is_some()
            || crate::notify::toast(crate::interrupts::ticks()).is_some()
            || !matches!(self.drag, Drag::None)
        {
            return None;
        }
        let th = theme::current();
        let (mx, my) = self.cursor;
        let hot = (0..desktop_icons().len()).position(|i| {
            let (ix, iy) = icon_rect(i);
            mx >= ix && mx < ix + ICON_W && my >= iy && my < iy + ICON_H
        });
        let mut k = gfx::mix(self.taskbar_key(&th), hot.map_or(u64::MAX, |i| i as u64));
        k = gfx::mix(k, self.hover.map_or(u64::MAX, |(id, b)| (id as u64) << 8 | b as u64));
        k = gfx::mix(gfx::mix(k, self.rounded as u64), self.animations as u64);
        k = gfx::mix_bytes(k, crate::wallpaper::label().as_bytes());
        // A safety net for changes made without a present: the windows of
        // this desktop, where they are and what they show.
        for w in self.windows.iter().filter(|w| w.workspace == self.workspace) {
            k = gfx::mix(k, (w.x as u32 as u64) << 32 | w.y as u32 as u64);
            k = gfx::mix(k, (w.w as u32 as u64) << 32 | w.h as u32 as u64);
            for line in &w.lines {
                k = gfx::mix_bytes(k, line.as_bytes());
            }
            k = gfx::mix(k, w.caret.map_or(u64::MAX, |(r, c)| (r as u64) << 16 | c as u64));
        }
        Some(gfx::mix(k, self.capture.map_or(u64::MAX, |c| c as u64)))
    }

    /// Draw the three title-bar buttons with a hover highlight.
    fn draw_title_buttons(&self, canvas: &mut Canvas, win: &Window, th: &theme::Theme, fg: Color) {
        let ty = win.y + BORDER;
        for (bx, btn) in self.button_rects(win) {
            let hovered = self.hover == Some((win.id, btn));
            if hovered {
                let hl = if btn == TitleButton::Close {
                    gfx::rgb(0xE0, 0x48, 0x3B)
                } else {
                    shift(th.win_title_active, 40)
                };
                canvas.fill_rect(bx, ty, BTN_W, TITLE_H - 1, hl);
            }
            let cx = bx + BTN_W / 2;
            let cy = ty + TITLE_H / 2;
            let c = if hovered && btn == TitleButton::Close { gfx::rgb(0xFF, 0xFF, 0xFF) } else { fg };
            match btn {
                TitleButton::Minimize => canvas.fill_rect(cx - 4, cy + 4, 8, 2, c),
                // two squares, one behind the other: back to its own size
                TitleButton::Maximize if win.state == WinState::Maximized => {
                    canvas.rect_outline(cx - 5, cy - 2, 8, 8, 1, c);
                    canvas.fill_rect(cx - 3, cy - 5, 8, 1, c);
                    canvas.fill_rect(cx + 4, cy - 5, 1, 8, c);
                    canvas.fill_rect(cx - 3, cy - 5, 1, 3, c);
                    canvas.fill_rect(cx + 3, cy + 2, 2, 1, c);
                }
                TitleButton::Maximize => {
                    canvas.rect_outline(cx - 5, cy - 5, 10, 10, 1, c);
                }
                TitleButton::Close => {
                    canvas.draw_line(cx - 4, cy - 4, cx + 4, cy + 4, c);
                    canvas.draw_line(cx + 4, cy - 4, cx - 4, cy + 4, c);
                }
            }
        }
    }

    /// Expanding click ripple (a micro-interaction) for a few frames.
    fn draw_ripple(&self, canvas: &mut Canvas, th: &theme::Theme) {
        if !self.animations {
            return;
        }
        if let Some((rx, ry, start)) = self.ripple {
            let age = self.frame.saturating_sub(start) as i32;
            if age <= 8 {
                let r = 4 + age * 4;
                canvas.ellipse(rx - r, ry - r, 2 * r, 2 * r, th.accent, false);
            }
        }
    }

}

/// What a presented frame showed, element by element (damage tracking).
#[derive(Clone, PartialEq)]
struct SceneDesc {
    /// Theme, wallpaper, desktop, options, open menus: any change = full frame.
    global: u64,
    /// A menu or the ripple was up (then the next frame is a full one too).
    overlay: bool,
    icons: u64,
    taskbar: u64,
    /// Visible windows back to front: id, rect, content key.
    windows: Vec<(u32, (i32, i32, i32, i32), u64)>,
    cursor: (i32, i32, i32, i32),
}

/// What is on the screen now (None = unknown: present everything next time).
static ON_SCREEN: Mutex<Option<SceneDesc>> = Mutex::new(None);
/// Numbers the scene snapshots in the order of the states they show (taken
/// under `WM`), and the newest one presented (written under `ON_SCREEN`).
static SNAPSHOT_ORDER: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
static SHOWN_ORDER: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
/// Damage frames since the last full present (a full one every so often is
/// the safety net for any change the description misses).
static SINCE_FULL: core::sync::atomic::AtomicU32 = core::sync::atomic::AtomicU32::new(0);
static DAMAGE_FRAMES: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
static DAMAGE_ROWS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// (frames presented by damage, rows they presented).
pub fn damage_stats() -> (u64, u64) {
    use core::sync::atomic::Ordering::Relaxed;
    (DAMAGE_FRAMES.load(Relaxed), DAMAGE_ROWS.load(Relaxed))
}

/// Something other than the compositor drew on the screen (screensaver,
/// splash, a direct full present): the next frame presents everything.
pub fn screen_overwritten() {
    if let Some(mut g) = ON_SCREEN.try_lock() {
        *g = None;
    } else {
        SINCE_FULL.store(u32::MAX / 2, core::sync::atomic::Ordering::Relaxed);
    }
    // the screensaver and friends must not show the pointer floating above
    hide_hw_cursors();
}

// --- Hardware cursors (G2) ---------------------------------------------------
//
// An output that can show the pointer itself gets frames without the
// software cursor and a move command per pointer move: a virtio GPU (its
// cursor queue) and the Raspberry Pi's firmware framebuffer (an HVS plane,
// through the mailbox). The other outputs keep the software cursor.

struct HwCursor {
    /// Image key (theme colors + scale) of the uploaded image; 0 = none.
    key: u64,
    gpu: bool,
    fb: bool,
    pos: (i32, i32),
}

static HW_CURSOR: Mutex<HwCursor> = Mutex::new(HwCursor { key: 0, gpu: false, fb: false, pos: (-1, -1) });
static HW_CURSOR_ENABLED: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(true);

/// Use hardware cursors where an output has one (default on).
pub fn set_hw_cursor(on: bool) {
    HW_CURSOR_ENABLED.store(on, core::sync::atomic::Ordering::Relaxed);
    if !on {
        hide_hw_cursors();
    }
}

/// (virtio GPU, board framebuffer) currently show the cursor themselves.
pub fn hw_cursor_outputs() -> (bool, bool) {
    let h = HW_CURSOR.lock();
    (h.gpu, h.fb)
}

fn hide_hw_cursors() {
    let Some(mut h) = HW_CURSOR.try_lock() else { return };
    if h.gpu {
        crate::virtio::gpu::hide_cursor();
    }
    if h.fb {
        crate::hwio::fb_cursor_state(false, 0, 0);
    }
    *h = HwCursor { key: 0, gpu: false, fb: false, pos: (-1, -1) };
}

/// The pointer as an ARGB image of `size`^2, and the hot spot inside it.
fn cursor_image(th: &theme::Theme, look: i32, size: usize) -> (Vec<u32>, (i32, i32)) {
    let mut img = vec![0u32; size * size];
    let Some(p) = pointer_picture(look) else { return (img, (0, 0)) };
    let line = crate::pointer::line_color(th.cursor);
    for y in 0..(p.h as usize).min(size) {
        for x in 0..(p.w as usize).min(size) {
            let (all, fill) = p.px[y * p.w as usize + x];
            if all != 0 {
                img[y * size + x] = (all as u32) << 24 | gfx::blend_px(line, th.cursor, fill);
            }
        }
    }
    (img, (-p.x, -p.y))
}

/// Bring the hardware cursors to `cursor` (uploading the image when the
/// theme, the scale or the shape changed). Returns (virtio GPU shows it, board fb shows it).
fn sync_hw_cursors(th: &theme::Theme, cursor: (i32, i32), scale: i32) -> (bool, bool) {
    if !HW_CURSOR_ENABLED.load(core::sync::atomic::Ordering::Relaxed) {
        return (false, false);
    }
    // the hardware planes are in panel coordinates: a turned screen draws its own pointer
    if crate::display::rotation() != 0 {
        hide_hw_cursors();
        return (false, false);
    }
    let Some(mut h) = HW_CURSOR.try_lock() else { return (false, false) };
    let key = gfx::mix(gfx::mix(gfx::mix(1, th.cursor as u64), th.win_border as u64), scale as u64);
    if key != h.key {
        h.gpu = crate::virtio::gpu::cursor_capable()
            && {
                let (img, hot) = cursor_image(th, scale, crate::virtio::gpu::CURSOR_SIZE);
                crate::virtio::gpu::set_cursor(&img, (hot.0.max(0) as u32, hot.1.max(0) as u32), cursor.0, cursor.1)
            };
        let fs = crate::hwio::fb_cursor_size();
        let was_fb = h.fb;
        let (ox, oy, pw, ph) = cursor_rect((0, 0), scale);
        // this plane has no hot spot, and does not go past the screen's
        // left or top edge: only shapes that start at the pointer itself
        h.fb = fs >= pw.max(ph) as usize
            && ox >= -1 && oy >= -1
            && crate::hwio::fb_cursor_image(&cursor_image(th, scale, fs).0)
            && crate::hwio::fb_cursor_state(true, cursor.0, cursor.1);
        if h.fb && !was_fb {
            crate::println!("[wm] firmware hardware cursor on ({}x{} ARGB plane)", fs, fs);
        }
        h.key = key;
        h.pos = cursor;
    } else if h.pos != cursor {
        if h.gpu {
            crate::virtio::gpu::move_cursor(cursor.0, cursor.1);
        }
        if h.fb {
            h.fb = crate::hwio::fb_cursor_state(true, cursor.0, cursor.1);
        }
        h.pos = cursor;
    }
    (h.gpu, h.fb)
}

/// Rows that differ between two scenes, merged; None = present everything.
fn damage(old: &SceneDesc, new: &SceneDesc, width: i32, height: i32) -> Option<Vec<(usize, usize)>> {
    if old.global != new.global || old.overlay || new.overlay {
        return None;
    }
    let mut rows: Vec<(i32, i32)> = Vec::new();
    let mut add = |r: (i32, i32, i32, i32), margin: i32| rows.push((r.1 - margin, r.1 + r.3 + margin));
    if old.icons != new.icons {
        let (_, last_y) = icon_rect(desktop_icons().len() - 1);
        add((0, 0, ICON_W + 40, last_y + ICON_H + 8), 0);
    }
    if old.taskbar != new.taskbar {
        add((0, height - TASKBAR_H, width, TASKBAR_H), 0);
    }
    if old.cursor != new.cursor {
        add(old.cursor, 0);
        add(new.cursor, 0);
    }
    // A window counts as changed when its place in the stack, its rect or
    // its content changed; its old and new rects (with the shadow) are damage.
    const SHADOW: i32 = 10;
    for (i, w) in new.windows.iter().enumerate() {
        match old.windows.iter().position(|o| o.0 == w.0) {
            Some(j) if j == i && old.windows[j] == *w => {}
            Some(j) => {
                add(old.windows[j].1, SHADOW);
                add(w.1, SHADOW);
            }
            None => add(w.1, SHADOW),
        }
    }
    for (j, o) in old.windows.iter().enumerate() {
        match new.windows.iter().position(|w| w.0 == o.0) {
            Some(i) if i == j => {}
            Some(_) => add(o.1, SHADOW),
            None => add(o.1, SHADOW),
        }
    }
    rows.sort_unstable();
    let mut out: Vec<(usize, usize)> = Vec::new();
    for (a, b) in rows {
        let (a, b) = (a.clamp(0, height) as usize, b.clamp(0, height) as usize);
        if b <= a {
            continue;
        }
        match out.last_mut() {
            Some(last) if a <= last.1 => last.1 = last.1.max(b),
            _ => out.push((a, b)),
        }
    }
    Some(out)
}

/// A composed frame's pointer: where, how large, and (for the desktop's own
/// frames) the cursor key a later cursor-only frame must match.
struct FramePointer {
    pos: (i32, i32),
    scale: i32,
    key: Option<u64>,
    /// Which state this frame shows (`SNAPSHOT_ORDER`).
    order: u64,
}

/// Present a composed frame `back` (without the pointer) showing `scene`: the
/// rows that changed since the frame on the screen, or everything when
/// unknown. Outputs with a hardware cursor get the frame as it is and a
/// cursor move; for the others the software cursor is drawn in first.
/// `record` keeps what a cursor-only frame needs (the desktop's frames).
fn present_scene(back: &mut [u32], width: usize, height: usize, scene: SceneDesc, ptr: FramePointer, record: bool) {
    use core::sync::atomic::Ordering::Relaxed;
    // a remote viewer (VNC / RDP) gets the frame before any cursor is drawn
    crate::remote::offer_frame(back, width, height);
    let th = theme::current();
    // pointer lock: no cursor on any output
    let hidden = ptr.pos.0 <= HIDDEN_POINTER.0;
    let (gpu_hw, fb_hw) = if hidden {
        hide_hw_cursors();
        (false, false)
    } else {
        sync_hw_cursors(&th, ptr.pos, ptr.scale)
    };
    let gpu_on = crate::virtio::gpu::active();
    let mut on_screen = ON_SCREEN.lock();
    // The desktop loop and `present_now` compose on different CPUs: the one
    // with the older state must not present last (the desktop then showed
    // that state, e.g. the last animation step, until the next change).
    if ptr.order < SHOWN_ORDER.load(Relaxed) {
        if record {
            *CURSOR_FRAME.lock() = None;
        }
        return;
    }
    SHOWN_ORDER.store(ptr.order, Relaxed);
    let bands = match on_screen.as_ref() {
        Some(old) if SINCE_FULL.load(Relaxed) < 64 => damage(old, &scene, width as i32, height as i32),
        _ => None,
    };
    match &bands {
        Some(bands) => {
            SINCE_FULL.fetch_add(1, Relaxed);
            DAMAGE_FRAMES.fetch_add(1, Relaxed);
            for &(y0, y1) in bands {
                DAMAGE_ROWS.fetch_add((y1 - y0) as u64, Relaxed);
            }
        }
        None => SINCE_FULL.store(0, Relaxed),
    }
    let to_gpu = |back: &[u32]| crate::framebuffer::gpu_present(back, bands.as_deref());
    // 1. a GPU that draws the pointer itself gets the frame without it
    if gpu_on && gpu_hw {
        to_gpu(back);
    }
    // 2. the software cursor, for the outputs without one
    let r = clip_rect(cursor_rect(ptr.pos, ptr.scale), width, height);
    let sw = !fb_hw || (gpu_on && !gpu_hw);
    if record {
        let mut under = Vec::new();
        save_under(back, width, r, &mut under);
        *CURSOR_FRAME.lock() = ptr.key.map(|key| CursorFrame {
            order: ptr.order,
            key,
            rect: r,
            under,
            sw,
            hw: (gpu_hw, fb_hw),
        });
    }
    if sw && !hidden {
        draw_cursor_at(&mut Canvas::new(back, width, height), &th, ptr.pos, ptr.scale);
    }
    // 3. the console framebuffer, and a GPU without its own cursor
    crate::framebuffer::present_console(back, bands.as_deref());
    if gpu_on && !gpu_hw {
        to_gpu(back);
    }
    *on_screen = Some(scene);
}

/// Where a frame's pointer is while a window holds it (pointer lock): off screen.
const HIDDEN_POINTER: (i32, i32) = (-10_000, -10_000);

/// A pointer's looks: its scale (1..=3) and, above 8 bits, its shape
/// ([`bz_abi::cursor`]).
fn look_parts(look: i32) -> (u8, i32) {
    ((look >> 8) as u8, (look & 0xFF).clamp(1, 3))
}

/// The pictures of the shapes used so far (looks, picture).
static POINTERS: Mutex<Vec<(i32, alloc::sync::Arc<crate::pointer::Picture>)>> = Mutex::new(Vec::new());

fn pointer_picture(look: i32) -> Option<alloc::sync::Arc<crate::pointer::Picture>> {
    let mut have = POINTERS.lock();
    if let Some(p) = have.iter().find(|p| p.0 == look) {
        return Some(p.1.clone());
    }
    let (shape, scale) = look_parts(look);
    let p = alloc::sync::Arc::new(crate::pointer::picture(shape, scale));
    have.push((look, p.clone()));
    Some(p)
}

/// The pointer's bounding box: (x, y, w, h).
fn cursor_rect(cursor: (i32, i32), look: i32) -> (i32, i32, i32, i32) {
    let (shape, scale) = look_parts(look);
    let (x, y, w, h) = crate::pointer::rect(shape, scale);
    (cursor.0 + x, cursor.1 + y, w, h)
}

fn draw_cursor_at(canvas: &mut Canvas, th: &theme::Theme, cursor: (i32, i32), look: i32) {
    let Some(p) = pointer_picture(look) else { return };
    let line = crate::pointer::line_color(th.cursor);
    for row in 0..p.h {
        for col in 0..p.w {
            let (all, fill) = p.px[(row * p.w + col) as usize];
            let (x, y) = (cursor.0 + p.x + col, cursor.1 + p.y + row);
            if all != 0 && x >= 0 && y >= 0 {
                canvas.blend(x as usize, y as usize, gfx::blend_px(line, th.cursor, fill), all);
            }
        }
    }
}

/// Set when a program changed the pointer's shape: the next frame is needed
/// even if nothing else happens.
static POINTER_CHANGED: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
pub fn pointer_changed() -> bool {
    POINTER_CHANGED.swap(false, core::sync::atomic::Ordering::Relaxed)
}

/// Lighten/shift a color by `amount` per channel (per-workspace wallpaper).
pub fn shift(color: Color, amount: u32) -> Color {
    let ch = |sh: u32| -> u32 { (((color >> sh) & 0xFF) + amount).min(0xFF) };
    (ch(16) << 16) | (ch(8) << 8) | ch(0)
}

/// Darken a color by `amount` per channel (saturating at 0).
pub fn darken(color: Color, amount: u32) -> Color {
    let ch = |sh: u32| -> u32 { ((color >> sh) & 0xFF).saturating_sub(amount) };
    (ch(16) << 16) | (ch(8) << 8) | ch(0)
}

/// Horizontal inset of a rounded corner at row `dy` from the nearest corner
/// (0..radius), i.e. how many pixels to skip so the corner looks round.
fn corner_inset(dy: i32, radius: i32) -> i32 {
    if radius <= 0 || dy >= radius {
        return 0;
    }
    // inset = radius - sqrt(radius^2 - (radius-1-dy)^2)
    let d = radius - 1 - dy;
    let r2 = (radius * radius) as i64;
    let inner = r2 - (d * d) as i64;
    let s = crate::shape::isqrt(inner.max(0) as u64) as i32;
    (radius - s).max(0)
}

/// A rounded window corner on a 24x24 canvas: the outer corner pixel keeps the
/// background, the fill and border are solid inside, and the curve's edge has
/// partial (anti-aliased) pixels -- between background and border.
fn corners_self_test() -> bool {
    let (bg, fill, border) = (gfx::rgb(0, 0, 0), gfx::rgb(40, 80, 60), gfx::rgb(200, 200, 200));
    let mut px = alloc::vec![bg; 24 * 24];
    let mut c = Canvas::new(&mut px, 24, 24);
    fill_rounded(&mut c, 0, 0, 24, 24, 8, fill);
    outline_rounded(&mut c, 0, 0, 24, 24, 8, 1, border);
    title_fill(&mut c, 0, 0, 24, 8, 1, fill);
    aa_corners(&mut c, 0, 0, 24, 24, 8, border);
    drop(c);
    let at = |x: usize, y: usize| px[y * 24 + x];
    let partial = (0..8).flat_map(|y| (0..8).map(move |x| (x, y))).filter(|&(x, y)| {
        let p = at(x, y);
        p != bg && p != fill && p != border
    });
    let edges = partial.count();
    let ok = at(0, 0) == bg && at(23, 23) == bg && at(12, 12) == fill && at(12, 0) == border && edges >= 4;
    crate::println!("[wm] rounded corners: {} anti-aliased edge pixels per corner{}", edges, if ok { "" } else { " -- FAILED" });
    ok
}

/// The title bar of a window `w` wide at (x, y): rows inside the border,
/// cut along the rounded top corners so the curve and its border stay.
fn title_fill(canvas: &mut Canvas, x: i32, y: i32, w: i32, radius: i32, bt: i32, color: Color) {
    for r in 0..TITLE_H {
        let row = bt + r;
        let inset = if row < radius { corner_inset(row, radius) } else { 0 };
        let cut = inset + bt;
        canvas.fill_rect(x + cut, y + row, w - 2 * cut, 1, color);
    }
}

/// Anti-alias the outside of a rounded rectangle's four corners: every pixel
/// the row fill left out (left of `corner_inset`) that the circle still
/// partly covers is blended with `color` (the border) by that coverage.
/// Coverage = radius - distance from the corner's centre + 1/2, in 1/16 px.
fn aa_corners(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, color: Color) {
    if radius <= 1 || w < 2 * radius || h < 2 * radius {
        return;
    }
    for j in 0..radius {
        let inset = corner_inset(j, radius);
        let dy = (radius * 16 - (j * 16 + 8)) as i64;
        for i in 0..inset {
            let dx = (radius * 16 - (i * 16 + 8)) as i64;
            let d = crate::shape::isqrt((dx * dx + dy * dy) as u64) as i32;
            let cov = (radius * 16 + 8 - d).clamp(0, 16);
            if cov == 0 {
                continue;
            }
            let alpha = (cov * 255 / 16).min(255) as u8;
            for (px, py) in [
                (x + i, y + j),
                (x + w - 1 - i, y + j),
                (x + i, y + h - 1 - j),
                (x + w - 1 - i, y + h - 1 - j),
            ] {
                if px >= 0 && py >= 0 {
                    canvas.blend(px as usize, py as usize, color, alpha);
                }
            }
        }
    }
}


/// Fill a rectangle with rounded corners.
pub fn fill_rounded(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, color: Color) {
    if radius <= 0 {
        canvas.fill_rect(x, y, w, h, color);
        return;
    }
    canvas.round_rect(x, y, w, h, radius, 0, color);
}

/// Rows `from..to` (relative to `y`) of a rounded rectangle.
fn fill_rounded_rows(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, color: Color, from: i32, to: i32) {
    for row in from.max(0)..to.min(h) {
        let inset = if radius > 0 && row < radius {
            corner_inset(row, radius)
        } else if radius > 0 && row >= h - radius {
            corner_inset(h - 1 - row, radius)
        } else {
            0
        };
        canvas.fill_rect(x + inset, y + row, w - 2 * inset, 1, color);
    }
}

/// The part of a rounded drop shadow (the window's shape moved by dx, dy)
/// that the window itself does not cover: everything right of / below the
/// window, plus the bands where the window's own corners are cut away.
fn shadow_rounded(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, dx: i32, dy: i32, radius: i32, color: Color) {
    let (sx, sy) = (x + dx, y + dy);
    for row in 0..h {
        let inset = if radius > 0 && row < radius {
            corner_inset(row, radius)
        } else if radius > 0 && row >= h - radius {
            corner_inset(h - 1 - row, radius)
        } else {
            0
        };
        let py = sy + row;
        let (l, r) = (sx + inset, sx + w - inset);
        // rows of the window itself (outside its corner bands) hide the
        // shadow up to the window's right edge
        let wrow = py - y;
        let covered_to = if wrow >= radius && wrow < h - radius { x + w } else { l };
        let from = l.max(covered_to);
        if r > from {
            canvas.fill_rect(from, py, r - from, 1, color);
        }
    }
}

/// Blend a rounded rectangle of `color` at `alpha` over what is underneath —
/// the glass panels of themes with `glass > 0`.
fn blend_rounded(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, color: Color, alpha: u8) {
    canvas.shape(x, y, crate::shape::Shape::round_rect(w, h, radius), 0, alpha, |_| color);
}

/// A shell panel: glass over the wallpaper, or a solid fill on classic themes.
fn panel(canvas: &mut Canvas, th: &theme::Theme, x: i32, y: i32, w: i32, h: i32, radius: i32) {
    if th.glass > 0 {
        blend_rounded(canvas, x, y, w, h, radius, th.taskbar_bg, th.glass);
    } else {
        fill_rounded(canvas, x, y, w, h, radius, shift(th.win_body, 6));
    }
}

/// Linearly interpolate each channel of `a`..`b` at row t/total.
fn lerp(a: Color, b: Color, t: i32, total: i32) -> Color {
    if total <= 0 {
        return a;
    }
    let ch = |sh: u32| -> u32 {
        let ca = ((a >> sh) & 0xFF) as i32;
        let cb = ((b >> sh) & 0xFF) as i32;
        (ca + (cb - ca) * t / total).clamp(0, 255) as u32
    };
    (ch(16) << 16) | (ch(8) << 8) | ch(0)
}

/// Fill a plain rectangle with a top→bottom vertical gradient.
fn gradient_v(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, top: Color, bottom: Color) {
    for row in 0..h {
        canvas.fill_rect(x, y + row, w, 1, lerp(top, bottom, row, h - 1));
    }
}

/// Fill a rounded rectangle with a top→bottom vertical gradient.
fn fill_rounded_gradient(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, top: Color, bottom: Color) {
    canvas.shape(x, y, crate::shape::Shape::round_rect(w, h, radius), 0, 255, |row| lerp(top, bottom, row, h - 1));
}

/// Top-left screen rect of desktop icon `i` (a vertical column).
/// Theme fields the shell layers are drawn with (a frame-cache input).
fn theme_key(th: &theme::Theme) -> u64 {
    let mut k = gfx::mix_bytes(0x7468_656d_65, th.name.as_bytes());
    for c in [th.taskbar_bg, th.win_border, th.accent, th.text, th.title_text, th.win_title_active, th.win_title_inactive, th.shadow, th.cursor] {
        k = gfx::mix(k, c as u64);
    }
    k = gfx::mix(k, crate::font::generation());
    k = gfx::mix(k, crate::pkg::generation());
    gfx::mix(gfx::mix(k, th.glass as u64), th.dark as u64)
}

/// A rectangle of the composed frame kept with the key it was drawn under.
struct LayerCache {
    key: u64,
    rect: (usize, usize, usize, usize),
    px: Vec<u32>,
}

static ICON_LAYER: Mutex<Option<LayerCache>> = Mutex::new(None);
static TASKBAR_LAYER: Mutex<Option<LayerCache>> = Mutex::new(None);
static LAYER_HITS: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
static LAYER_MISSES: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// (cache hits, misses) of the shell layers since boot.
pub fn layer_stats() -> (u64, u64) {
    use core::sync::atomic::Ordering::Relaxed;
    (LAYER_HITS.load(Relaxed), LAYER_MISSES.load(Relaxed))
}

/// Draw a layer that only touches the rectangle (x, y, w, h), reusing the last
/// result when both the pixels already there and `inputs` (everything else
/// the drawing reads) are unchanged. `draw` must not touch pixels outside the
/// rectangle: on a hit only the rectangle is restored.
fn cached_layer(cache: &Mutex<Option<LayerCache>>, canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, inputs: u64, draw: impl FnOnce(&mut Canvas)) {
    use core::sync::atomic::Ordering::Relaxed;
    // Clipped to the rows this canvas holds (a band in a parallel compose:
    // each band then caches its own part -- the rect is part of the key).
    let x0 = x.max(0) as usize;
    let y0 = (y.max(0) as usize).max(canvas.y0);
    let x1 = ((x + w).max(0) as usize).min(canvas.width);
    let y1 = ((y + h).max(0) as usize).min(canvas.y1);
    if x1 <= x0 || y1 <= y0 {
        return; // nothing of it in this band (`draw` stays inside the rect)
    }
    // Another CPU composing at the same time: just draw.
    let guard = cache.try_lock();
    let Some(mut guard) = guard else {
        draw(canvas);
        return;
    };
    let rw = x1 - x0;
    let mut key = gfx::mix(inputs, (x0 | y0 << 16 | x1 << 32 | y1 << 48) as u64);
    for row in y0..y1 {
        let r = canvas.at(x0, row);
        key = gfx::hash_px(key, &canvas.pixels[r..r + rw]);
    }
    if let Some(c) = guard.as_ref() {
        if c.key == key && c.rect == (x0, y0, x1, y1) {
            for (i, row) in (y0..y1).enumerate() {
                let r = canvas.at(x0, row);
                canvas.pixels[r..r + rw].copy_from_slice(&c.px[i * rw..(i + 1) * rw]);
            }
            LAYER_HITS.fetch_add(1, Relaxed);
            return;
        }
    }
    draw(canvas);
    LAYER_MISSES.fetch_add(1, Relaxed);
    let mut px = guard.take().map(|c| c.px).unwrap_or_default();
    px.clear();
    px.reserve(rw * (y1 - y0));
    for row in y0..y1 {
        let r = canvas.at(x0, row);
        px.extend_from_slice(&canvas.pixels[r..r + rw]);
    }
    *guard = Some(LayerCache { key, rect: (x0, y0, x1, y1), px });
}

fn icon_rect(i: usize) -> (i32, i32) {
    (14, 14 + i as i32 * (ICON_H + 8))
}

/// Outline a rounded rectangle with `thickness`-px border.
fn outline_rounded(canvas: &mut Canvas, x: i32, y: i32, w: i32, h: i32, radius: i32, thickness: i32, color: Color) {
    if radius <= 0 {
        canvas.rect_outline(x, y, w, h, thickness, color);
        return;
    }
    canvas.round_rect(x, y, w, h, radius, thickness.max(1), color);
}

// --- Parallel compose -------------------------------------------------------------
//
// A full compose is split in two row bands: the caller draws the top one and
// a helper kernel task -- running without the BKL, on another CPU when one is
// free -- the bottom one, into the two disjoint halves of the same buffer.
// Every drawing primitive clips to its canvas's band (`Canvas::band`).

/// The bottom band of a compose, for the helper. The pointers stay valid
/// because the caller waits for `BAND_DONE` before it returns.
struct BandJob {
    wm: *const Wm,
    ptr: *mut u32,
    len: usize,
    width: usize,
    height: usize,
    y0: usize,
}

// SAFETY: handed to exactly one other task, and the caller outlives its use.
unsafe impl Send for BandJob {}

static BAND_JOB: Mutex<Option<BandJob>> = Mutex::new(None);
static BAND_PENDING: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
static BAND_DONE: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(true);
/// One compose at a time uses the helper; others compose alone.
static HELPER_BUSY: Mutex<()> = Mutex::new(());
static HELPER_STARTED: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(false);
static PARALLEL_COMPOSE: core::sync::atomic::AtomicBool = core::sync::atomic::AtomicBool::new(true);
static PARALLEL_FRAMES: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);
/// Kernel futex keys (above every user address, apart from process waits).
const HELPER_KEY: u64 = 0xC0 << 48 | 1;
const DONE_KEY: u64 = 0xC0 << 48 | 2;

/// Frames composed in two bands so far.
pub fn parallel_frames() -> u64 {
    PARALLEL_FRAMES.load(core::sync::atomic::Ordering::Relaxed)
}

/// Switch parallel compose on or off (shell `prof`-style experiments).
pub fn set_parallel_compose(on: bool) {
    PARALLEL_COMPOSE.store(on, core::sync::atomic::Ordering::Relaxed);
}

/// Body of the band helper task: wait for a job, compose it, report.
fn band_helper() {
    use core::sync::atomic::Ordering;
    loop {
        crate::task::block_while(HELPER_KEY, || !BAND_PENDING.load(Ordering::Acquire));
        if !BAND_PENDING.swap(false, Ordering::AcqRel) {
            continue;
        }
        let job = BAND_JOB.lock().take();
        if let Some(j) = job {
            let _z = crate::profile::Guard::new("wm::compose-band");
            // SAFETY: kernel memory of the caller's frame buffer (its bottom
            // rows, which the caller does not touch until BAND_DONE), and its
            // Wm snapshot; both outlive the job (see BandJob).
            let pixels = unsafe { core::slice::from_raw_parts_mut(j.ptr, j.len) };
            let mut canvas = Canvas::band(pixels, j.width, j.height, j.y0, j.height);
            unsafe { (*j.wm).compose(&mut canvas) };
        }
        BAND_DONE.store(true, Ordering::Release);
        crate::task::futex_wake(DONE_KEY, 1);
    }
}

/// Compose `wm` into `back`, in two bands when a second CPU can help.
fn compose_parallel(wm: &Wm, back: &mut [u32], width: usize, height: usize) {
    use core::sync::atomic::Ordering;
    let able = PARALLEL_COMPOSE.load(Ordering::Relaxed)
        && crate::task::is_started()
        // waiting for the helper blocks: only where blocking is allowed
        && crate::arch::cpu::interrupts_enabled()
        && crate::smp::cpus_online() >= 2
        && height >= 64
        && back.len() >= width * height;
    let busy = if able { HELPER_BUSY.try_lock() } else { None };
    let Some(_busy) = busy else {
        wm.compose(&mut Canvas::new(back, width, height));
        return;
    };
    if !HELPER_STARTED.swap(true, Ordering::AcqRel) {
        crate::task::spawn_unlocked("compose-band", band_helper);
    }
    let split = height / 2;
    let (top, bottom) = back[..width * height].split_at_mut(split * width);
    *BAND_JOB.lock() = Some(BandJob {
        wm: wm as *const Wm,
        ptr: bottom.as_mut_ptr(),
        len: bottom.len(),
        width,
        height,
        y0: split,
    });
    BAND_DONE.store(false, Ordering::Release);
    BAND_PENDING.store(true, Ordering::Release);
    crate::task::futex_wake(HELPER_KEY, 1);
    wm.compose(&mut Canvas::band(top, width, height, 0, split));
    {
        let _z = crate::profile::Guard::new("wm::compose-wait");
        while !BAND_DONE.load(Ordering::Acquire) {
            crate::task::block_while(DONE_KEY, || !BAND_DONE.load(Ordering::Acquire));
        }
    }
    PARALLEL_FRAMES.fetch_add(1, Ordering::Relaxed);
}

/// Compose into `back` and present it, by damage.
fn compose_and_present(back: &mut [u32], width: usize, height: usize) {
    let composed = {
        let _z = crate::profile::Guard::new("wm::compose");
        compose_scene(back, width, height)
    };
    let _z = crate::profile::Guard::new("fb::present");
    match composed {
        Some((scene, ptr)) => present_scene(back, width, height, scene, ptr, false),
        None => crate::framebuffer::present_full(back),
    }
}

static CURSOR_ONLY_FRAMES: core::sync::atomic::AtomicU64 = core::sync::atomic::AtomicU64::new(0);

/// Cursor-only frames drawn (the pointer moved and nothing else changed).
pub fn cursor_only_frames() -> u64 {
    CURSOR_ONLY_FRAMES.load(core::sync::atomic::Ordering::Relaxed)
}

/// The desktop's last full frame: the compose it came from, its cursor key,
/// where the cursor was drawn and the pixels it covered.
struct CursorFrame {
    /// Its `SNAPSHOT_ORDER`: once anyone has begun a newer frame, the
    /// desktop's buffer is out of date and the pointer needs a full frame.
    order: u64,
    key: u64,
    rect: (usize, usize, usize, usize),
    under: Vec<u32>,
    /// A software cursor was drawn (some output has no hardware cursor).
    sw: bool,
    /// (virtio GPU, board fb) showed a hardware cursor.
    hw: (bool, bool),
}

static CURSOR_FRAME: Mutex<Option<CursorFrame>> = Mutex::new(None);

/// Snapshot the structure (cheap: canvases are shared) and compose without
/// holding `WM`, so other CPUs can create, move and draw into windows
/// meanwhile. The pointer is not drawn: `present_scene` does that per output.
fn compose_scene(back: &mut [u32], width: usize, height: usize) -> Option<(SceneDesc, FramePointer)> {
    use core::sync::atomic::Ordering;
    let (snapshot, order) = {
        let guard = WM.lock();
        (guard.clone(), SNAPSHOT_ORDER.fetch_add(1, Ordering::Relaxed) + 1)
    };
    let mut wm = snapshot?;
    wm.apply_transition();
    COMPOSING.fetch_add(1, Ordering::Relaxed);
    // Described before drawing: a canvas changed during the compose then
    // carries a newer generation than the one recorded, so the next frame
    // presents it again.
    let scene = wm.scene_desc();
    compose_parallel(&wm, back, width, height);
    COMPOSING.fetch_sub(1, Ordering::Relaxed);
    let pos = if wm.lock_active().is_some() { HIDDEN_POINTER } else { wm.cursor };
    Some((scene, FramePointer { pos, scale: wm.pointer_look(), key: wm.cursor_key(), order }))
}

fn clip_rect(r: (i32, i32, i32, i32), width: usize, height: usize) -> (usize, usize, usize, usize) {
    let x0 = r.0.clamp(0, width as i32) as usize;
    let y0 = r.1.clamp(0, height as i32) as usize;
    let x1 = (r.0 + r.2).clamp(0, width as i32) as usize;
    let y1 = (r.1 + r.3).clamp(0, height as i32) as usize;
    (x0, y0, x1.max(x0), y1.max(y0))
}

fn save_under(back: &[u32], width: usize, r: (usize, usize, usize, usize), out: &mut Vec<u32>) {
    out.clear();
    for y in r.1..r.3 {
        out.extend_from_slice(&back[y * width + r.0..y * width + r.2]);
    }
}

/// The desktop loop's frame. When only the pointer moved since its last full
/// frame (same cursor key, no compose in between), put back the pixels under
/// the old cursor, draw the new one and present just those rows -- instead of
/// composing and presenting the whole screen.
pub fn render_frame(back: &mut Vec<u32>, width: usize, height: usize) {
    render_frame_hint(back, width, height, false);
}

/// [`render_frame`] for the desktop loop, which knows whether the only input
/// since its last frame was pointer movement (`pointer_only`): typing into the
/// terminal, for one, changes the scene without changing the cursor key.
pub fn render_frame_hint(back: &mut Vec<u32>, width: usize, height: usize, pointer_only: bool) {
    use core::sync::atomic::Ordering;
    if back.len() != width * height {
        *back = vec![0u32; width * height];
        *CURSOR_FRAME.lock() = None;
    }
    let now = {
        let guard = WM.lock();
        guard.as_ref().map(|wm| (wm.cursor_key(), wm.cursor, wm.pointer_look()))
    };
    if let (true, Some((Some(key), cursor, scale))) = (pointer_only, now) {
        // The screen is held from this check to the end: a program's newer
        // frame shown in between would get rows of the old one written over
        // it. (`present_scene` takes the two locks in the same order.)
        let mut on_screen = ON_SCREEN.lock();
        let mut frame = CURSOR_FRAME.lock();
        let valid = frame.as_ref().is_some_and(|f| f.key == key && f.order == SNAPSHOT_ORDER.load(Ordering::Relaxed));
        // hardware cursors: one move command each (an output whose cursor
        // mode changed since the last full frame needs a proper one)
        let th = theme::current();
        let hw = if valid { Some(sync_hw_cursors(&th, cursor, scale)) } else { None };
        if let (Some(f), Some(hw)) = (frame.as_mut(), hw) {
            if hw == f.hw {
                let _z = crate::profile::Guard::new("wm::cursor-only");
                let new = clip_rect(cursor_rect(cursor, scale), width, height);
                let old = f.rect;
                if f.sw {
                    let rw = old.2 - old.0;
                    for (i, y) in (old.1..old.3).enumerate() {
                        back[y * width + old.0..y * width + old.2].copy_from_slice(&f.under[i * rw..(i + 1) * rw]);
                    }
                    save_under(back, width, new, &mut f.under);
                    draw_cursor_at(&mut Canvas::new(back, width, height), &th, cursor, scale);
                }
                f.rect = new;
                let (y0, y1) = (old.1.min(new.1), old.3.max(new.3));
                // The screen now shows the cursor here: tell damage tracking.
                if let Some(sc) = on_screen.as_mut() {
                    sc.cursor = cursor_rect(cursor, scale);
                }
                if f.sw {
                    let (gpu_hw, fb_hw) = hw;
                    if !fb_hw {
                        crate::framebuffer::present_console(back, Some(&[(y0, y1)]));
                    }
                    if !gpu_hw {
                        crate::framebuffer::gpu_present(back, Some(&[(y0, y1)]));
                    }
                }
                CURSOR_ONLY_FRAMES.fetch_add(1, Ordering::Relaxed);
                return;
            }
        }
    }
    full_frame(back, width, height);
}

/// The desktop loop's full frame: compose, then present by damage.
fn full_frame(back: &mut [u32], width: usize, height: usize) {
    let composed = {
        let _z = crate::profile::Guard::new("wm::compose");
        compose_scene(back, width, height)
    };
    crate::boot::phase("compose");
    let _z = crate::profile::Guard::new("fb::present");
    match composed {
        Some((scene, ptr)) => present_scene(back, width, height, scene, ptr, true),
        None => {
            *CURSOR_FRAME.lock() = None;
            crate::framebuffer::present_full(back);
        }
    }
}

/// WIN_EVENT: the next pointer event of window `id`, if `owner` owns it.
pub fn take_event(id: u32, owner: u64) -> Option<u64> {
    let mut guard = WM.lock();
    let wm = guard.as_mut()?;
    let w = wm.windows.iter_mut().find(|w| w.id == id && w.owner == owner)?;
    w.reads_events = true;
    let ev = w.events.pop_front().unwrap_or(0);
    if let Some(at) = w.event_times.pop_front() {
        w.event_taken = at;
    }
    // the program is reading: what still waits, waits from now
    w.waiting_since = if w.events.is_empty() { 0 } else { crate::arch::cpu::nanos() / 1_000_000 };
    Some(ev)
}

/// The (outer width, outer height) of a window whose client area is
/// `cw` x `ch` (WIN_CREATE with `win_flags::CLIENT_SIZE`).
pub fn outer_size(cw: i32, ch: i32) -> (i32, i32) {
    (cw + 2 * BORDER, ch + TITLE_H + 2 * BORDER)
}

// ---- displays beyond the main screen (wm_displays.rs) -------------------------

/// Set the displays beyond the main screen; returns the area a relative
/// pointer may roam (every extended display beside the main one).
pub fn set_extras(list: Vec<ExtraDisplay>) -> (i32, i32) {
    let mut guard = WM.lock();
    let Some(wm) = guard.as_mut() else { return (0, 0) };
    // windows left on a display that is gone come back to the main screen
    let gone: Vec<u32> = wm
        .windows
        .iter()
        .filter(|w| w.x + w.w / 2 >= wm.width && !list.iter().any(|d| !d.mirror && w.x + w.w / 2 >= d.x && w.x + w.w / 2 < d.x + d.w))
        .map(|w| w.id)
        .collect();
    wm.extras = list;
    for id in gone {
        wm.move_to_display(id, 0);
    }
    let (w, h) = wm.span();
    let (cx, cy) = wm.cursor;
    wm.cursor = (cx.min(w - 1), cy.min(h - 1));
    (w, h)
}

/// The displays beyond the main screen, as last set.
pub fn extras() -> Vec<ExtraDisplay> {
    WM.lock().as_ref().map(|wm| wm.extras.clone()).unwrap_or_default()
}

/// Redraw key of extra display `i` (None = no such display).
pub fn extra_key(i: usize) -> Option<u64> {
    let guard = WM.lock();
    let wm = guard.as_ref()?;
    (i < wm.extras.len()).then(|| wm.extra_key(i))
}

/// Compose extra display `i` into `back` (resized to the display).
pub fn compose_extra_frame(i: usize, back: &mut Vec<u32>) -> bool {
    let snapshot = {
        let guard = WM.lock();
        match guard.as_ref() {
            Some(wm) if i < wm.extras.len() => wm.clone(),
            _ => return false,
        }
    };
    let (w, h) = (snapshot.extras[i].w as usize, snapshot.extras[i].h as usize);
    if back.len() != w * h {
        *back = vec![0u32; w * h];
    }
    snapshot.compose_extra(i, &mut Canvas::new(back, w, h));
    true
}

/// Move window `id` to display `n` (0 = the main screen).
pub fn move_window_to_display(id: u32, n: u32) -> bool {
    let mut guard = WM.lock();
    guard.as_mut().is_some_and(|wm| wm.move_to_display(id, n))
}

/// Desktop loop: keep windows on fitted displays filling them.
pub fn extras_tick() -> bool {
    let Some(mut guard) = WM.try_lock() else { return false };
    let Some(wm) = guard.as_mut() else { return false };
    !wm.extras.is_empty() && wm.fit_extras()
}

/// Every window of the current workspace: (id, title, display -- 0 main, else
/// the extra display's number).
pub fn window_displays() -> Vec<(u32, String, u32)> {
    let guard = WM.lock();
    let Some(wm) = guard.as_ref() else { return Vec::new() };
    wm.windows
        .iter()
        .filter(|w| w.workspace == wm.workspace)
        .map(|w| (w.id, w.title.clone(), wm.extra_of(w).map_or(0, |i| wm.extras[i].id)))
        .collect()
}

/// The pointer's position in the shared coordinate space.
pub fn cursor_pos() -> (i32, i32) {
    WM.lock().as_ref().map_or((0, 0), |wm| wm.cursor)
}
