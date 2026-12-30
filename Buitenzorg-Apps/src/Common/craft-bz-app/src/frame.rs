//! The window around an app: layout, input, command line.

use craft_bz_fonts::FontPair;
use craft_bz_ui::win::{self as bz_win, NativeWindow, WinEvent};
use craft_bz_ui::{
    CraftPalette, DeviceClass, DeviceOverride, FrameBuf, HeaderAction, Icon, Rect, RibbonBtn, RibbonColumn, RibbonGroup, RibbonHit, RibbonSpec, RibbonState, RibbonTab,
    render_ribbon_chrome,
};

use crate::draw::{Panel, Row, Ui};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Lang {
    Id,
    En,
}

impl Lang {
    pub fn from_arg(s: &str) -> Self {
        if s.eq_ignore_ascii_case("en") || s.eq_ignore_ascii_case("english") { Self::En } else { Self::Id }
    }

    pub fn is_en(self) -> bool {
        self == Self::En
    }

    /// Pick the Indonesian or English string.
    pub fn t(self, id: &'static str, en: &'static str) -> &'static str {
        if self.is_en() { en } else { id }
    }
}

/// What a button does: something of the app, or of the frame.
#[derive(Clone, Debug, PartialEq)]
pub enum Cmd<A> {
    App(A),
    Undo,
    Redo,
    Theme,
    Lang,
    Drawer,
    NextDevice,
    Device(DeviceOverride),
    /// Show or hide the files that can be opened.
    Browse,
    OpenPath(String),
}

pub type Tab<A> = RibbonTab<Cmd<A>>;
pub type Group<A> = RibbonGroup<Cmd<A>>;
type Btn<A> = RibbonBtn<Cmd<A>>;

/// A Ribbon button for a command of the app.
pub fn big<A>(label: &str, icon: Icon, width: i32, action: A) -> Btn<A> {
    RibbonBtn::new(label, icon, width, Cmd::App(action))
}

pub fn stack<A>(top: Btn<A>, bottom: Btn<A>) -> RibbonColumn<Cmd<A>> {
    RibbonColumn::Stack2(top, Some(bottom))
}

pub fn group<A>(title: &str, columns: Vec<RibbonColumn<Cmd<A>>>) -> Group<A> {
    RibbonGroup { title: title.into(), columns }
}

pub trait Craft: Sized {
    type Act: Clone + std::fmt::Debug;
    const NAME: &'static str;
    const VERSION: &'static str;
    const BADGE: &'static str;
    /// Extensions of the files that [`Craft::open`] reads.
    const OPENS: &'static [&'static str];

    fn new(lang: Lang) -> Self;
    fn palette(dark: bool) -> CraftPalette;
    /// Shown after the name; a phone shows its first 15 characters alone.
    fn subtitle(&self, lang: Lang) -> String;
    /// File, Home, two more, View. The frame adds the undo buttons to Home and the devices to View.
    fn tabs(&self, lang: Lang, device: DeviceClass) -> Vec<Tab<Self::Act>>;
    /// The command that always has a button in the title bar.
    fn quick(&self) -> (Icon, Self::Act);
    /// Run a command and say what happened.
    fn act(&mut self, action: Self::Act, lang: Lang) -> String;
    /// Draw the work area.
    fn draw(&mut self, ui: &mut Ui<'_, Self::Act>, area: Rect);
    fn panel(&mut self, p: &mut Panel<'_, '_, Self::Act>);
    /// The right end of the status bar.
    fn status(&self, lang: Lang) -> String;
    /// Step back or forward; `None` when there is nothing.
    fn step(&mut self, back: bool) -> Option<(usize, usize)>;
    fn set_lang(&mut self, _lang: Lang) {}

    /// A slider moved. `first`: the first change of this drag, the moment to keep an undo step.
    fn slide(&mut self, _id: &str, _value: f64, _first: bool) -> String {
        String::new()
    }
    /// The pointer is on a pad of the panel ([`Panel::pad`]), at 0 to 1 from its top left corner; `size` in pixels.
    fn pad(&mut self, _id: &str, _x: f64, _y: f64, _size: (i32, i32), _first: bool) -> String {
        String::new()
    }
    /// The button was let go after a slider or a pad.
    fn settled(&mut self) {}
    /// The left button went down on the work area, with `MOD_*` bits.
    fn down(&mut self, _x: i32, _y: i32, _mods: u8, _lang: Lang) -> Option<String> {
        None
    }
    /// The other buttons.
    fn down_other(&mut self, _x: i32, _y: i32, _button: i32, _lang: Lang) -> Option<String> {
        None
    }
    /// The pointer moved with the button held; true when something changed.
    fn drag(&mut self, _x: i32, _y: i32, _mods: u8) -> bool {
        false
    }
    fn up(&mut self) {}
    /// The pointer moved with no button held; true when something new shows.
    fn hover(&mut self, _x: i32, _y: i32) -> bool {
        false
    }
    fn wheel(&mut self, _dy: i32) {}
    /// A key, before the frame looks at it; true when it was used.
    fn key(&mut self, _key: u32, _lang: Lang) -> Option<String> {
        None
    }
    /// Called often; true when there is something new to show.
    fn tick(&mut self) -> bool {
        false
    }
    /// The window was drawn and shown in `ms` milliseconds.
    fn shown(&mut self, _ms: u64) {}
    /// Something is moving, so [`Craft::tick`] should come soon again.
    fn busy(&self) -> bool {
        false
    }
    /// A line for the serial log once, when there is news (used by the tests).
    fn news(&mut self) -> Option<String> {
        None
    }
    /// An option of the command line that the frame does not know.
    fn option(&mut self, _name: &str, _value: &str, _lang: Lang) {}
    fn open(&mut self, path: &str, lang: Lang) -> Result<String, String>;
    /// The file for an extension.
    fn export(&mut self, ext: &str) -> Result<Vec<u8>, String>;
    /// Returns the exit code.
    fn selftest() -> i32;
}

pub struct Frame<T: Craft> {
    pub app: T,
    pub width: u32,
    pub height: u32,
    pub framebuffer: Vec<u8>,
    pub lang: Lang,
    pub dark: bool,
    pub ribbon: RibbonState,
    pub status: String,
    fonts: FontPair,
    ribbon_hits: Vec<(Rect, RibbonHit<Cmd<T::Act>>)>,
    hits: Vec<(Rect, Cmd<T::Act>)>,
    sliders: Vec<crate::draw::SliderSpot>,
    /// The slider under the button, and whether this drag changed something already.
    sliding: Option<(usize, bool)>,
    pads: Vec<(String, Rect)>,
    /// The pad under the button.
    padding: Option<usize>,
    files: Option<Vec<String>>,
    canvas: Rect,
    canvas_drag: bool,
}

impl<T: Craft> Frame<T> {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool) -> Self {
        Self {
            app: T::new(lang),
            width,
            height,
            framebuffer: vec![0; width as usize * height as usize * 4],
            lang,
            dark,
            ribbon: RibbonState::default(),
            status: lang.t("Siap", "Ready").into(),
            fonts: FontPair::new(),
            ribbon_hits: Vec::new(),
            hits: Vec::new(),
            sliders: Vec::new(),
            sliding: None,
            pads: Vec::new(),
            padding: None,
            files: None,
            canvas: Rect::new(0, 0, 1, 1),
            canvas_drag: false,
        }
    }

    pub fn device_class(&self) -> DeviceClass {
        self.ribbon.device_override.resolve(self.width, self.height)
    }

    pub fn set_device(&mut self, ov: DeviceOverride) {
        self.ribbon.device_override = ov;
        self.ribbon.drawer_open = false;
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        if w > 0 && h > 0 {
            (self.width, self.height) = (w, h);
            self.framebuffer.resize(w as usize * h as usize * 4, 0);
        }
    }

    pub fn act(&mut self, action: T::Act) {
        self.command(Cmd::App(action));
    }

    pub fn command(&mut self, cmd: Cmd<T::Act>) {
        let l = self.lang;
        match cmd {
            Cmd::App(a) => {
                let m = self.app.act(a, l);
                if !m.is_empty() {
                    self.status = m;
                }
            }
            Cmd::Undo | Cmd::Redo => {
                let back = cmd_is_undo(&cmd);
                self.status = match self.app.step(back) {
                    Some((u, r)) => format!("{} ({u} / {r})", if back { "Undo" } else { "Redo" }),
                    None => l.t("Tidak ada langkah lagi", "Nothing more to step through").into(),
                };
            }
            Cmd::Theme => self.dark = !self.dark,
            Cmd::Lang => {
                self.lang = if l.is_en() { Lang::Id } else { Lang::En };
                self.app.set_lang(self.lang);
                self.status = self.lang.t("Bahasa: Indonesia", "Language: English").into();
            }
            Cmd::Drawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
            Cmd::NextDevice => self.set_device(self.ribbon.device_override.cycle()),
            Cmd::Device(ov) => self.set_device(ov),
            Cmd::Browse => {
                self.files = if self.files.is_some() { None } else { Some(crate::tools::documents(T::OPENS)) };
                if self.files.is_some() && !self.device_class().metrics().sidebar_docked {
                    self.ribbon.drawer_open = true;
                }
            }
            Cmd::OpenPath(p) => {
                self.status = match self.app.open(&p, l) {
                    Ok(m) => m,
                    Err(e) => format!("{}: {e}", l.t("Gagal membuka", "Cannot open")),
                };
                self.files = None;
                self.ribbon.drawer_open = false;
            }
        }
    }

    fn spec(&self, device: DeviceClass) -> RibbonSpec<Cmd<T::Act>> {
        let l = self.lang;
        let mut tabs = self.app.tabs(l, device);
        if let Some(file) = tabs.first_mut() {
            let open = RibbonBtn::new(l.t("Buka", "Open"), Icon::Doc, 56, Cmd::Browse).active(self.files.is_some());
            file.groups.insert(0, group(l.t("Berkas", "Files"), vec![RibbonColumn::Large(open)]));
        }
        if let Some(home) = tabs.get_mut(1) {
            let undo = RibbonBtn::new("Undo", Icon::Undo, 62, Cmd::Undo);
            home.groups.push(group(l.t("Riwayat", "History"), vec![stack(undo, RibbonBtn::new("Redo", Icon::Redo, 62, Cmd::Redo))]));
        }
        let ov = self.ribbon.device_override;
        let dev = |label: &str, w: i32, o: DeviceOverride| RibbonBtn::new(label, Icon::None, w, Cmd::Device(o)).active(ov == o);
        if let Some(view) = tabs.last_mut() {
            view.groups.push(group(
                l.t("Perangkat", "Device"),
                vec![RibbonColumn::Cluster2 {
                    top: vec![dev("Auto", 46, DeviceOverride::Auto), dev("HP", 38, DeviceOverride::Phone), dev("TAB", 42, DeviceOverride::Tablet)],
                    bottom: vec![dev("PC", 46, DeviceOverride::Desktop), dev("TV", 38, DeviceOverride::Tv)],
                }],
            ));
        }
        let head = |label: &str, icon: Icon, width: i32, action: Cmd<T::Act>| HeaderAction { label: label.into(), icon, width, accent: false, action };
        let mut right = vec![
            head(ov.pill_label(device), Icon::Device, 78, Cmd::NextDevice),
            head(if l.is_en() { "EN" } else { "ID" }, Icon::None, 38, Cmd::Lang),
            head(if self.dark { l.t("Terang", "Light") } else { l.t("Gelap", "Dark") }, if self.dark { Icon::Sun } else { Icon::Moon }, 78, Cmd::Theme),
        ];
        if !device.metrics().sidebar_docked {
            right.insert(0, HeaderAction { accent: self.ribbon.drawer_open, ..head("Panel", Icon::Sidebar, 66, Cmd::Drawer) });
        }
        let (icon, quick) = self.app.quick();
        RibbonSpec {
            badge: T::BADGE,
            app_title: T::NAME,
            // a phone has room for the first part only, or the buttons on the right would go
            subtitle: if device.metrics().sidebar_docked { self.app.subtitle(l) } else { self.app.subtitle(l).split(" · ").next().unwrap_or("").to_string() },
            tabs,
            qat: vec![RibbonBtn::new("", icon, 24, Cmd::App(quick)).accent(true), RibbonBtn::new("U", Icon::Undo, 24, Cmd::Undo)],
            right_actions: right,
        }
    }

    pub fn render(&mut self) {
        let (w, h) = (self.width as i32, self.height as i32);
        let device = self.device_class();
        let m = device.metrics();
        let pal = T::palette(self.dark);
        let scale = device.font_scale();
        let spec = self.spec(device);
        let mut raw = std::mem::take(&mut self.framebuffer);
        let mut fb = FrameBuf::new(&mut raw, self.width, self.height);
        fb.fill_rect(0, 0, w, h, pal.desk);
        self.ribbon_hits = render_ribbon_chrome(&mut fb, &mut self.fonts, pal, &self.ribbon, &spec).hits;

        let top = m.chrome_h();
        let body = (h - top - m.status_h).max(60);
        let side = if m.sidebar_docked { m.sidebar_w } else { 0 };
        self.canvas = Rect::new(0, top, (w - side).max(60), body);
        let mut ui = Ui { fb, fonts: &mut self.fonts, pal, scale, lang: self.lang, dark: self.dark, hits: Vec::new(), sliders: Vec::new(), pads: Vec::new() };
        self.app.draw(&mut ui, self.canvas);
        // nothing of the work area stands over the bars and the panel
        ui.hits.retain(|h| h.0.y >= top && h.0.y < top + body);
        if m.sidebar_docked {
            let mut p = Panel::new(&mut ui, Rect::new(w - side, top, side, body));
            match &self.files {
                Some(f) => file_panel(&mut p, f, T::OPENS),
                None => self.app.panel(&mut p),
            }
        } else if self.ribbon.drawer_open {
            ui.fb.fill_rect_alpha(0, top, w, body, [4, 7, 14], 150);
            let dw = (m.sidebar_w + 24).min(w - 32);
            ui.hits.clear();
            ui.sliders.clear();
            ui.hits.push((Rect::new(0, top, (w - dw).max(1), body), Cmd::Drawer));
            let mut p = Panel::new(&mut ui, Rect::new(w - dw, top, dw, body));
            match &self.files {
                Some(f) => file_panel(&mut p, f, T::OPENS),
                None => self.app.panel(&mut p),
            }
        }
        let sy = h - m.status_h;
        ui.fb.fill_rect(0, sy, w, m.status_h, pal.bar);
        ui.fb.fill_rect(0, sy, w, 1, pal.border);
        let right = self.app.status(self.lang);
        let rw = ui.text_width(2, &right, 10.0);
        let left = if w > 480 { w - rw - 26 } else { w - 20 };
        ui.text(0, &self.status, 10.5, 10, sy + 6, left.max(60), pal.muted);
        if w > 480 {
            ui.text(2, &right, 10.0, w - rw - 10, sy + 6, rw + 6, pal.accent);
        }
        (self.hits, self.sliders, self.pads) = (ui.hits, ui.sliders, ui.pads);
        self.framebuffer = raw;
    }

    // ---- input -----------------------------------------------------------------------------------

    pub fn click(&mut self, x: i32, y: i32, mods: u8) {
        (self.sliding, self.padding, self.canvas_drag) = (None, None, false);
        if let Some((_, hit)) = self.ribbon_hits.iter().rev().find(|h| h.0.contains(x, y)).cloned() {
            match hit {
                RibbonHit::SelectTab(t) => (self.ribbon.active_tab, self.ribbon.phone_page) = (t, 0),
                RibbonHit::ToggleDrawer => self.ribbon.drawer_open = !self.ribbon.drawer_open,
                RibbonHit::CyclePhonePage => self.ribbon.phone_page = self.ribbon.phone_page.wrapping_add(1),
                RibbonHit::AppAction(a) => self.command(a),
            }
            return;
        }
        if let Some(i) = self.sliders.iter().rposition(|s| s.grab.contains(x, y)) {
            self.sliding = Some((i, false));
            self.slide_to(x);
            return;
        }
        if let Some(i) = self.pads.iter().rposition(|p| p.1.contains(x, y)) {
            self.padding = Some(i);
            self.pad_to(x, y, true);
            return;
        }
        if let Some((_, cmd)) = self.hits.iter().rev().find(|h| h.0.contains(x, y)).cloned() {
            self.command(cmd);
            return;
        }
        if self.ribbon.drawer_open {
            // a click between the widgets of the drawer
            return;
        }
        if self.canvas.contains(x, y) {
            self.canvas_drag = true;
            if let Some(m) = self.app.down(x, y, mods, self.lang) {
                self.status = m;
            }
        }
    }

    fn pad_to(&mut self, x: i32, y: i32, first: bool) -> bool {
        let Some((id, r)) = self.padding.and_then(|i| self.pads.get(i)).cloned() else { return false };
        let at = |v: i32, from: i32, len: i32| ((v - from) as f64 / (len - 1).max(1) as f64).clamp(0.0, 1.0);
        let m = self.app.pad(&id, at(x, r.x, r.w), at(y, r.y, r.h), (r.w, r.h), first);
        if !m.is_empty() {
            self.status = m;
        }
        true
    }

    fn slide_to(&mut self, x: i32) -> bool {
        let Some((i, moved)) = self.sliding else { return false };
        let Some(s) = self.sliders.get(i).cloned() else { return false };
        let v = s.value_at(x);
        if v == s.value && moved {
            return false;
        }
        self.sliders[i].value = v;
        self.sliding = Some((i, true));
        let m = self.app.slide(&s.id, v, !moved);
        self.status = if m.is_empty() { format!("{}: {}", s.label, s.text(v)) } else { m };
        true
    }

    /// Returns true when there is something new to show.
    pub fn dragged(&mut self, x: i32, y: i32, mods: u8) -> bool {
        if self.sliding.is_some() {
            return self.slide_to(x);
        }
        if self.padding.is_some() {
            return self.pad_to(x, y, false);
        }
        self.canvas_drag && self.app.drag(x, y, mods)
    }

    pub fn released(&mut self) {
        if self.sliding.take().is_some() | self.padding.take().is_some() {
            self.app.settled();
        }
        if std::mem::take(&mut self.canvas_drag) {
            self.app.up();
        }
    }

    /// Where a slider is on the screen, for tests.
    pub fn slider(&self, id: &str) -> Option<Rect> {
        self.sliders.iter().find(|s| s.id == id).map(|s| s.bar)
    }

    pub fn pad_area(&self, id: &str) -> Option<Rect> {
        self.pads.iter().find(|p| p.0 == id).map(|p| p.1)
    }

    pub(crate) fn sliders_for_test(&self) -> (usize, usize) {
        (self.sliders.len(), self.hits.len())
    }

    pub fn canvas_area(&self) -> Rect {
        self.canvas
    }

    /// The part of the window that is not of the background color.
    pub fn share_painted(&self) -> f64 {
        let bg = T::palette(self.dark).desk;
        let n = self.framebuffer.len() / 4;
        self.framebuffer.chunks_exact(4).filter(|p| p[..3] != bg).count() as f64 / n.max(1) as f64
    }

    /// Returns true when the program should end.
    pub fn key(&mut self, key: u32) -> bool {
        if let Some(m) = self.app.key(key, self.lang) {
            if !m.is_empty() {
                self.status = m;
            }
            return false;
        }
        match key {
            27 | 113 => return true,
            122 => self.command(Cmd::Undo),
            121 => self.command(Cmd::Redo),
            _ => {}
        }
        false
    }
}

/// The files that can be opened, in place of the panel.
fn file_panel<A: Clone>(p: &mut Panel<'_, '_, A>, files: &[String], exts: &[&str]) {
    let l = p.ui.lang;
    p.title(l.t("BUKA BERKAS", "OPEN A FILE"));
    if files.is_empty() {
        p.card(&[l.t("Belum ada berkas", "No files yet").into(), l.t("Taruh di /disk/DOCS:", "Put them in /disk/DOCS:").into(), exts.join(" ")]);
    }
    let rows = files
        .iter()
        .map(|f| {
            let (dir, name) = f.rsplit_once('/').unwrap_or(("", f));
            Row { note: dir.into(), action: Some(Cmd::OpenPath(f.clone())), ..Row::new(name) }
        })
        .collect();
    p.list(rows);
    p.space(6.0);
    p.chips(&[(l.t("Tutup", "Close").into(), false, Cmd::Browse)]);
}

fn cmd_is_undo<A>(c: &Cmd<A>) -> bool {
    matches!(c, Cmd::Undo)
}

/// The `main` of an app.
pub fn run<T: Craft>() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let tag = T::NAME.to_ascii_uppercase();
    if args.iter().any(|a| a == "--selftest") {
        std::process::exit(T::selftest());
    }
    let find = |name: &str| args.iter().position(|a| a == name).and_then(|i| args.get(i + 1)).cloned();
    let lang = find("--lang").map_or(if bz_win::system_lang_is_en() { Lang::En } else { Lang::Id }, |v| Lang::from_arg(&v));
    let dark = !find("--theme").is_some_and(|v| v.eq_ignore_ascii_case("light"));
    let size = args.iter().position(|a| a == "--size").and_then(|i| Some((args.get(i + 1)?.parse::<u32>().ok()?, args.get(i + 2)?.parse::<u32>().ok()?)));
    let (width, height) = size.map_or((1080, 640), |(w, h)| (w.clamp(380, 1260), h.clamp(420, 700)));
    let mut frame = Frame::<T>::new(width, height, lang, dark);

    let fail = |what: &str, e: String| -> ! {
        eprintln!("{tag}: {what} ERROR: {e}");
        std::process::exit(1)
    };
    if let Some(p) = find("--open") {
        match frame.app.open(&p, lang) {
            Ok(m) => {
                println!("{tag}: OPENED {p} ({m})");
                frame.status = m;
            }
            Err(e) => fail("OPEN", e),
        }
    }
    let mut i = 0;
    while i < args.len() {
        let known = ["--lang", "--theme", "--size", "--open", "--export", "--device", "--ribbon-tab", "--drawer"];
        if let Some(name) = args[i].strip_prefix("--").filter(|_| !known.contains(&args[i].as_str())) {
            let value = args.get(i + 1).filter(|v| !v.starts_with("--")).cloned().unwrap_or_default();
            frame.app.option(name, &value, lang);
        }
        i += 1;
    }
    if let Some(p) = find("--export") {
        let ext = p.rsplit('.').next().unwrap_or("").to_ascii_lowercase();
        match frame.app.export(&ext).and_then(|b| std::fs::write(&p, &b).map(|_| b.len()).map_err(|e| e.to_string())) {
            Ok(n) => println!("{tag}: EXPORTED {p} ({n} bytes)"),
            Err(e) => fail("EXPORT", e),
        }
        return;
    }
    if let Some(d) = find("--device") {
        frame.set_device(DeviceOverride::from_arg(&d));
    }
    if let Some(t) = find("--ribbon-tab").and_then(|v| v.parse::<usize>().ok()) {
        frame.ribbon.active_tab = t.min(4);
    }
    frame.ribbon.drawer_open = args.iter().any(|a| a == "--drawer");
    frame.render();

    let Some(mut win) = NativeWindow::open(&format!("{} — Buitenzorg OS", T::NAME), width, height) else {
        println!("{tag}: HEADLESS FRAME READY ({width}x{height})");
        #[cfg(not(all(target_os = "linux", target_env = "musl")))]
        if let Ok(p) = std::env::var("CRAFT_FRAME_DUMP") {
            let _ = std::fs::write(p, crate::tools::png(width as usize, height as usize, &frame.framebuffer).unwrap_or_default());
        }
        return;
    };
    win.track_drag(true);
    win.present_rgba(&frame.framebuffer);
    println!("{tag}: FRAME READY");
    loop {
        let mut got = false;
        while let Some(ev) = win.poll_event() {
            got |= !matches!(ev, WinEvent::Drag { .. });
            match ev {
                WinEvent::Close => return,
                WinEvent::Resize { w, h } if w > 0 && h > 0 => {
                    win.resize(w as u32, h as u32);
                    frame.resize(w as u32, h as u32);
                }
                WinEvent::Resize { .. } => {}
                WinEvent::Down { x, y, button: bz_win::BUTTON_LEFT, mods } => frame.click(x, y, mods),
                WinEvent::Down { x, y, button, .. } => {
                    if frame.canvas.contains(x, y) && !frame.ribbon.drawer_open {
                        if let Some(m) = frame.app.down_other(x, y, button, frame.lang) {
                            frame.status = m;
                        }
                    }
                }
                WinEvent::Drag { x, y, mods } => got |= frame.dragged(x, y, mods),
                WinEvent::Up { .. } => frame.released(),
                WinEvent::Wheel { dy } => frame.app.wheel(dy),
                WinEvent::Key(k) => {
                    if frame.key(k) {
                        return;
                    }
                }
            }
        }
        if let Some((x, y)) = win.take_hover() {
            got |= frame.app.hover(x, y);
        }
        got |= frame.app.tick();
        if got {
            let t0 = bz_win::now_ms();
            frame.render();
            win.present_rgba(&frame.framebuffer);
            frame.app.shown(bz_win::now_ms() - t0);
        } else {
            bz_win::sleep_ms(if frame.app.busy() { 4 } else { 16 });
        }
        if let Some(n) = frame.app.news() {
            println!("{tag}: {n}");
        }
    }
}
