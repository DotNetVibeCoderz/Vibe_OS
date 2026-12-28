//! PerambanServo core browser engine:
//! Servo html5ever + Servo Stylo 0.26 + Taffy 0.17 + Parley 0.14 + Vello CPU 0.5 + Boa ES2025 JS.

use std::sync::Arc;

use anyrender::ImageRenderer;
use anyrender_vello_cpu::VelloCpuImageRenderer;
use blitz_dom::{BaseDocument, DocumentConfig, NodeId};
use blitz_html::HtmlDocument;
use blitz_paint::paint_scene;
use blitz_traits::shell::{ColorScheme, Viewport};
use fontique::{Collection, CollectionOptions, GenericFamily};
use linebender_resource_handle::Blob;
use parley::FontContext;

use crate::bz_win;
use crate::i18n::Lang;
use crate::js_runtime;
use crate::net;
use crate::pages;

pub const CHROME_H: u32 = 96;
pub const DEVTOOLS_H: u32 = 114;

pub struct FontBank {
    pub sans: Vec<Arc<Vec<u8>>>,
    pub mono: Vec<Arc<Vec<u8>>>,
}

impl FontBank {
    pub fn load() -> Self {
        let sans_candidates = [
            "/disk/FONTS/PJSANS-R.TTF",
            "/disk/FONTS/PJSANS-B.TTF",
            "/disk/PERAMBAN/ARIMO.TTF",
            "tools/app-browser/Assets/Fonts/PlusJakartaSans-Regular.ttf",
            "tools/app-browser/Assets/Fonts/PlusJakartaSans-Bold.ttf",
            "../../../tools/app-browser/Assets/Fonts/PlusJakartaSans-Regular.ttf",
            "../../../tools/app-browser/Assets/Fonts/PlusJakartaSans-Bold.ttf",
            r"C:\experiment\VibeCoding\Vibe_OS\Buitenzorg-Apps\tools\app-browser\Assets\Fonts\PlusJakartaSans-Regular.ttf",
            r"C:\experiment\VibeCoding\Vibe_OS\Buitenzorg-Apps\tools\app-browser\Assets\Fonts\PlusJakartaSans-Bold.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
            r"C:\Windows\Fonts\segoeui.ttf",
            r"C:\Windows\Fonts\segoeuib.ttf",
        ];
        let mono_candidates = [
            "/disk/FONTS/JBMONO-R.TTF",
            "/disk/FONTS/JBMONO-B.TTF",
            "tools/app-browser/Assets/Fonts/JetBrainsMono-Regular.ttf",
            "../../../tools/app-browser/Assets/Fonts/JetBrainsMono-Regular.ttf",
            r"C:\experiment\VibeCoding\Vibe_OS\Buitenzorg-Apps\tools\app-browser\Assets\Fonts\JetBrainsMono-Regular.ttf",
            "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
            r"C:\Windows\Fonts\consola.ttf",
        ];

        let mut sans = Vec::new();
        for p in sans_candidates {
            if sans.len() >= 2 {
                break;
            }
            if let Ok(bytes) = std::fs::read(p) {
                if !bytes.is_empty() {
                    sans.push(Arc::new(bytes));
                }
            }
        }
        let mut mono = Vec::new();
        for p in mono_candidates {
            if mono.len() >= 2 {
                break;
            }
            if let Ok(bytes) = std::fs::read(p) {
                if !bytes.is_empty() {
                    mono.push(Arc::new(bytes));
                }
            }
        }
        Self { sans, mono }
    }

    pub fn make_font_context(&self) -> FontContext {
        let mut collection = Collection::new(CollectionOptions {
            shared: false,
            system_fonts: false,
        });
        let mut sans_ids = Vec::new();
        for data in &self.sans {
            let registered = collection.register_fonts(Blob::new(data.clone()), None);
            for (fid, _) in registered {
                if !sans_ids.contains(&fid) {
                    sans_ids.push(fid);
                }
            }
        }
        let mut mono_ids = Vec::new();
        for data in &self.mono {
            let registered = collection.register_fonts(Blob::new(data.clone()), None);
            for (fid, _) in registered {
                if !mono_ids.contains(&fid) {
                    mono_ids.push(fid);
                }
            }
        }
        if !sans_ids.is_empty() {
            collection.set_generic_families(GenericFamily::SansSerif, sans_ids.iter().copied());
            collection.set_generic_families(GenericFamily::SystemUi, sans_ids.iter().copied());
            collection.set_generic_families(GenericFamily::Serif, sans_ids.iter().copied());
            collection.set_generic_families(GenericFamily::UiSansSerif, sans_ids.iter().copied());
        }
        if !mono_ids.is_empty() {
            collection.set_generic_families(GenericFamily::Monospace, mono_ids.iter().copied());
            collection.set_generic_families(GenericFamily::UiMonospace, mono_ids.iter().copied());
        } else if !sans_ids.is_empty() {
            collection.set_generic_families(GenericFamily::Monospace, sans_ids.iter().copied());
        }
        FontContext {
            collection,
            source_cache: Default::default(),
        }
    }
}

pub struct Tab {
    pub title: String,
    pub url: String,
    pub history: Vec<String>,
    pub hist_idx: usize,
    pub scroll_y: u32,
    pub html: String,
    pub doc: Option<HtmlDocument>,
    pub dom_nodes: usize,
    pub js_logs: Vec<String>,
    pub js_mutations: usize,
    pub render_ms: u64,
}

impl Tab {
    pub fn new(url: &str) -> Self {
        Self {
            title: "PerambanServo".to_string(),
            url: url.to_string(),
            history: vec![url.to_string()],
            hist_idx: 0,
            scroll_y: 0,
            html: String::new(),
            doc: None,
            dom_nodes: 0,
            js_logs: Vec::new(),
            js_mutations: 0,
            render_ms: 0,
        }
    }
}

pub struct ServoBrowser {
    pub fonts: FontBank,
    pub tabs: Vec<Tab>,
    pub active_tab: usize,
    pub lang: Lang,
    pub dark: bool,
    pub show_devtools: bool,
    pub width: u32,
    pub height: u32,
    pub chrome_doc: Option<HtmlDocument>,
    pub framebuffer: Vec<u8>,
    pub dirty: bool,
}

impl ServoBrowser {
    pub fn new(width: u32, height: u32, lang: Lang, dark: bool, show_devtools: bool, initial_url: &str) -> Self {
        let fonts = FontBank::load();
        let mut browser = Self {
            fonts,
            tabs: vec![Tab::new(initial_url)],
            active_tab: 0,
            lang,
            dark,
            show_devtools,
            width: width.max(480),
            height: height.max(360),
            chrome_doc: None,
            framebuffer: vec![0u8; (width.max(480) as usize) * (height.max(360) as usize) * 4],
            dirty: true,
        };
        browser.load_current_url(initial_url, false);
        browser
    }

    pub fn viewport_height(&self) -> u32 {
        let dev = if self.show_devtools { DEVTOOLS_H } else { 0 };
        self.height.saturating_sub(CHROME_H + dev).max(120)
    }

    pub fn tab(&self) -> &Tab {
        &self.tabs[self.active_tab]
    }

    pub fn tab_mut(&mut self) -> &mut Tab {
        &mut self.tabs[self.active_tab]
    }

    pub fn resize(&mut self, w: u32, h: u32) {
        let nw = w.max(480);
        let nh = h.max(360);
        if nw != self.width || nh != self.height {
            self.width = nw;
            self.height = nh;
            self.framebuffer.resize((nw as usize) * (nh as usize) * 4, 0);
            self.rebuild_active_doc();
            self.dirty = true;
        }
    }

    pub fn toggle_lang(&mut self) {
        self.lang = self.lang.toggle();
        let url = self.tab().url.clone();
        self.load_current_url(&url, false);
    }

    pub fn toggle_theme(&mut self) {
        self.dark = !self.dark;
        let url = self.tab().url.clone();
        self.load_current_url(&url, false);
    }

    pub fn toggle_devtools(&mut self) {
        self.show_devtools = !self.show_devtools;
        self.rebuild_active_doc();
        self.dirty = true;
    }

    pub fn new_tab(&mut self, url: &str) {
        if self.tabs.len() < 4 {
            self.tabs.push(Tab::new(url));
            self.active_tab = self.tabs.len() - 1;
            self.load_current_url(url, false);
        } else {
            self.load_current_url(url, true);
        }
    }

    pub fn switch_tab(&mut self, idx: usize) {
        if idx < self.tabs.len() && idx != self.active_tab {
            self.active_tab = idx;
            let url = self.tab().url.clone();
            if self.tab().doc.is_none() {
                self.load_current_url(&url, false);
            } else {
                self.dirty = true;
            }
        }
    }

    pub fn go_back(&mut self) {
        let target = {
            let t = self.tab_mut();
            if t.hist_idx > 0 {
                t.hist_idx -= 1;
                Some(t.history[t.hist_idx].clone())
            } else {
                None
            }
        };
        if let Some(u) = target {
            self.load_current_url(&u, false);
        }
    }

    pub fn go_forward(&mut self) {
        let target = {
            let t = self.tab_mut();
            if t.hist_idx + 1 < t.history.len() {
                t.hist_idx += 1;
                Some(t.history[t.hist_idx].clone())
            } else {
                None
            }
        };
        if let Some(u) = target {
            self.load_current_url(&u, false);
        }
    }

    pub fn scroll_by(&mut self, delta: i32) {
        let t = self.tab_mut();
        let next = (t.scroll_y as i64 + delta as i64).clamp(0, 2400) as u32;
        if next != t.scroll_y {
            t.scroll_y = next;
            self.dirty = true;
        }
    }

    pub fn load_current_url(&mut self, url: &str, push_history: bool) {
        let t0 = bz_win::now_ms();
        let (title, raw_html) = if let Some(bp) = pages::load_builtin(url, self.lang, self.dark) {
            (bp.title, bp.html)
        } else if url.starts_with("http://") || url.starts_with("https://") || url.starts_with("file://") {
            match net::fetch_url(url) {
                Ok(body) => (extract_title(&body).unwrap_or_else(|| url.to_string()), body),
                Err(err) => (
                    self.lang.t("Galat Jaringan", "Network Error").to_string(),
                    error_page(url, &err, self.lang, self.dark),
                ),
            }
        } else {
            let bp = pages::load_builtin("servo://beranda", self.lang, self.dark).unwrap();
            (bp.title, bp.html)
        };

        let js_rep = js_runtime::run_page_scripts(&raw_html);

        {
            let tab = self.tab_mut();
            tab.url = url.to_string();
            tab.title = title;
            tab.scroll_y = 0;
            tab.html = js_rep.patched_html;
            tab.js_logs = js_rep.console_logs;
            tab.js_mutations = js_rep.mutations_applied;
            if push_history {
                tab.history.truncate(tab.hist_idx + 1);
                tab.history.push(url.to_string());
                tab.hist_idx = tab.history.len() - 1;
            }
        }

        self.rebuild_active_doc();
        let elapsed = bz_win::now_ms().saturating_sub(t0);
        self.tab_mut().render_ms = elapsed.max(1);
        self.dirty = true;
    }

    fn rebuild_active_doc(&mut self) {
        let w = self.width;
        let vh = self.viewport_height();
        let scheme = if self.dark { ColorScheme::Dark } else { ColorScheme::Light };
        let html = self.tab().html.clone();
        let base_url = self.tab().url.clone();

        let cfg = DocumentConfig {
            viewport: Some(Viewport::new(w, vh, 1.0, scheme)),
            base_url: Some(base_url),
            font_ctx: Some(self.fonts.make_font_context()),
            ..Default::default()
        };
        let mut doc = HtmlDocument::from_html(&html, cfg);
        doc.resolve_at_time_origin();
        let nodes = count_nodes(&doc);
        let tab = self.tab_mut();
        tab.dom_nodes = nodes;
        tab.doc = Some(doc);
    }

    pub fn render_frame(&mut self) {
        let t0 = bz_win::now_ms();
        let w = self.width;
        let h = self.height;
        let vh = self.viewport_height();
        let scheme = if self.dark { ColorScheme::Dark } else { ColorScheme::Light };

        // 1. Render Chrome Strip via Servo Stylo + Vello CPU
        let chrome_html = self.build_chrome_html();
        let chrome_cfg = DocumentConfig {
            viewport: Some(Viewport::new(w, CHROME_H, 1.0, scheme)),
            font_ctx: Some(self.fonts.make_font_context()),
            ..Default::default()
        };
        let mut chrome_doc = HtmlDocument::from_html(&chrome_html, chrome_cfg);
        chrome_doc.resolve_at_time_origin();

        let mut chrome_buf = vec![0u8; (w as usize) * (CHROME_H as usize) * 4];
        {
            let mut r = VelloCpuImageRenderer::new(w, CHROME_H);
            r.render(
                |scene| paint_scene(scene, &mut chrome_doc, 1.0, w, CHROME_H, 0, 0),
                &mut chrome_buf,
            );
        }
        self.chrome_doc = Some(chrome_doc);

        // 2. Render WebView Page via Servo Stylo + Taffy + Parley + Vello CPU
        let mut page_buf = vec![0u8; (w as usize) * (vh as usize) * 4];
        let scroll_y = self.tab().scroll_y;
        if let Some(doc) = self.tab_mut().doc.as_mut() {
            let mut r = VelloCpuImageRenderer::new(w, vh);
            r.render(
                |scene| paint_scene(scene, doc, 1.0, w, vh, 0, scroll_y),
                &mut page_buf,
            );
        }

        // 3. Composite into main RGBA framebuffer
        let total = (w as usize) * (h as usize) * 4;
        if self.framebuffer.len() != total {
            self.framebuffer.resize(total, 0);
        }
        let chrome_bytes = chrome_buf.len().min(self.framebuffer.len());
        self.framebuffer[..chrome_bytes].copy_from_slice(&chrome_buf[..chrome_bytes]);

        let page_off = chrome_bytes;
        let page_end = (page_off + page_buf.len()).min(self.framebuffer.len());
        self.framebuffer[page_off..page_end].copy_from_slice(&page_buf[..(page_end - page_off)]);

        // 4. Optional DevTools Console Drawer
        if self.show_devtools {
            let dev_h = h.saturating_sub(CHROME_H + vh);
            if dev_h > 0 {
                let dt_html = self.build_devtools_html();
                let dt_cfg = DocumentConfig {
                    viewport: Some(Viewport::new(w, dev_h, 1.0, scheme)),
                    font_ctx: Some(self.fonts.make_font_context()),
                    ..Default::default()
                };
                let mut dt_doc = HtmlDocument::from_html(&dt_html, dt_cfg);
                dt_doc.resolve_at_time_origin();
                let mut dt_buf = vec![0u8; (w as usize) * (dev_h as usize) * 4];
                let mut r = VelloCpuImageRenderer::new(w, dev_h);
                r.render(
                    |scene| paint_scene(scene, &mut dt_doc, 1.0, w, dev_h, 0, 0),
                    &mut dt_buf,
                );
                let dt_off = page_end;
                let dt_end = (dt_off + dt_buf.len()).min(self.framebuffer.len());
                self.framebuffer[dt_off..dt_end].copy_from_slice(&dt_buf[..(dt_end - dt_off)]);
            }
        }

        let dt = bz_win::now_ms().saturating_sub(t0);
        if dt > 0 {
            self.tab_mut().render_ms = dt;
        }
        self.dirty = false;
    }

    pub fn handle_click(&mut self, x: i32, y: i32) {
        if y < CHROME_H as i32 {
            let hit_id = self
                .chrome_doc
                .as_ref()
                .and_then(|d| hit_attr(d, x as f32, y as f32, "id"));
            if let Some(id) = hit_id {
                match id.as_str() {
                    "btn-back" => self.go_back(),
                    "btn-fwd" => self.go_forward(),
                    "btn-reload" => {
                        let u = self.tab().url.clone();
                        self.load_current_url(&u, false);
                    }
                    "btn-home" => self.load_current_url("servo://beranda", true),
                    "btn-lang" => self.toggle_lang(),
                    "btn-theme" => self.toggle_theme(),
                    "btn-dev" => self.toggle_devtools(),
                    "btn-newtab" => self.new_tab("servo://css-grid"),
                    "bm-home" => self.load_current_url("servo://beranda", true),
                    "bm-grid" => self.load_current_url("servo://css-grid", true),
                    "bm-js" => self.load_current_url("servo://js-lab", true),
                    "bm-svg" => self.load_current_url("servo://svg-vello", true),
                    "bm-acid" => self.load_current_url("servo://acid", true),
                    other if other.starts_with("tab-") => {
                        if let Ok(idx) = other[4..].parse::<usize>() {
                            self.switch_tab(idx);
                        }
                    }
                    _ => {}
                }
            }
            return;
        }

        // Click inside WebView viewport: check for <a href="...">
        let vy = (y - CHROME_H as i32) as f32 + self.tab().scroll_y as f32;
        let href = self
            .tab()
            .doc
            .as_ref()
            .and_then(|d| hit_attr(d, x as f32, vy, "href"));
        if let Some(link) = href {
            if !link.is_empty() {
                self.load_current_url(&link, true);
            }
        }
    }

    fn build_chrome_html(&self) -> String {
        let (bg, bar, surf, line, ink, ink2, acc, acc_bg) = if self.dark {
            ("#0a1019", "#101826", "#172336", "#243650", "#edf5ff", "#93acc9", "#10b981", "#0d3328")
        } else {
            ("#e4ecf4", "#f8fafd", "#ffffff", "#c5d4e6", "#0f1c2e", "#4b6280", "#059669", "#d1fae5")
        };

        let mut tabs_html = String::new();
        for (i, t) in self.tabs.iter().enumerate() {
            let active = i == self.active_tab;
            let cls = if active { "tab active" } else { "tab" };
            let short = if t.title.len() > 22 { format!("{}...", &t.title[..20]) } else { t.title.clone() };
            tabs_html.push_str(&format!(
                r###"<div id="tab-{i}" class="{cls}">{short}</div>"###
            ));
        }

        let cur = self.tab();
        let proto = if cur.url.starts_with("https://") {
            "TLS 1.3"
        } else if cur.url.starts_with("servo://") {
            "SERVO"
        } else {
            "HTTP"
        };

        format!(
            r###"<!DOCTYPE html><html><head><style>
            * {{ box-sizing:border-box; margin:0; padding:0; }}
            body {{ background:{bg}; color:{ink}; font-family:"Plus Jakarta Sans",sans-serif; font-size:11px; overflow:hidden; }}
            .strip {{ height:34px; display:flex; align-items:center; justify-content:space-between; padding:0 10px; gap:6px; background:{bg}; }}
            .left {{ display:flex; align-items:center; gap:6px; }}
            .brand {{ background:{acc}; color:#041a12; font-weight:700; padding:4px 9px; border-radius:7px; font-size:11px; }}
            .tab {{ padding:5px 12px; border-radius:8px; background:{surf}; border:1px solid {line}; color:{ink2}; font-weight:600; }}
            .tab.active {{ background:{bar}; border-color:{acc}; color:{ink}; }}
            .btn {{ padding:4px 9px; border-radius:6px; background:{surf}; border:1px solid {line}; color:{ink}; font-weight:700; font-size:11px; }}
            .btn-acc {{ background:{acc_bg}; border-color:{acc}; color:{acc}; }}
            .nav {{ height:36px; display:flex; align-items:center; padding:0 10px; gap:6px; background:{bar}; border-top:1px solid {line}; }}
            .url {{ flex:1; height:26px; display:flex; align-items:center; gap:8px; padding:0 10px; border-radius:8px; background:{surf}; border:1px solid {line}; font-family:"JetBrains Mono",monospace; font-size:11px; color:{ink}; }}
            .badge {{ background:{acc_bg}; color:{acc}; border:1px solid {acc}; border-radius:5px; padding:1px 6px; font-size:9px; font-weight:700; }}
            .bms {{ height:26px; display:flex; align-items:center; padding:0 10px; gap:8px; background:{bar}; border-top:1px solid {line}; border-bottom:1px solid {line}; }}
            .bm {{ padding:2px 8px; border-radius:6px; background:{surf}; border:1px solid {line}; color:{ink2}; font-size:10px; font-weight:600; }}
            </style></head><body>
            <div class="strip">
                <div class="left">
                    <div id="btn-home" class="brand">PS</div>
                    {tabs_html}
                    <div id="btn-newtab" class="btn">+</div>
                </div>
                <div class="left">
                    <div id="btn-dev" class="btn {dev_cls}">DevTools</div>
                    <div id="btn-lang" class="btn btn-acc">{lang_code}</div>
                    <div id="btn-theme" class="btn">{theme_lbl}</div>
                </div>
            </div>
            <div class="nav">
                <div id="btn-back" class="btn">&lt;-</div>
                <div id="btn-fwd" class="btn">-&gt;</div>
                <div id="btn-reload" class="btn">R</div>
                <div id="url-bar" class="url">
                    <span class="badge">{proto}</span>
                    <span>{url}</span>
                </div>
                <div class="badge">STYLO 0.26 | VELLO CPU</div>
            </div>
            <div class="bms">
                <div id="bm-home" class="bm">{b1}</div>
                <div id="bm-grid" class="bm">{b2}</div>
                <div id="bm-js" class="bm">{b3}</div>
                <div id="bm-svg" class="bm">{b4}</div>
                <div id="bm-acid" class="bm">{b5}</div>
            </div>
            </body></html>"###,
            dev_cls = if self.show_devtools { "btn-acc" } else { "" },
            lang_code = self.lang.code(),
            theme_lbl = if self.dark { self.lang.t("Terang", "Light") } else { self.lang.t("Gelap", "Dark") },
            url = cur.url,
            b1 = self.lang.t("Beranda", "Home"),
            b2 = self.lang.t("CSS Grid & :has()", "CSS Grid & :has()"),
            b3 = self.lang.t("Lab JS ES2025", "ES2025 JS Lab"),
            b4 = self.lang.t("Vektor SVG", "SVG Gallery"),
            b5 = self.lang.t("Tes Acid", "Acid Check"),
        )
    }

    fn build_devtools_html(&self) -> String {
        let (bg, surf, line, ink, ink2, acc) = if self.dark {
            ("#0a1019", "#121b2b", "#243650", "#e8f1ff", "#94adc9", "#10b981")
        } else {
            ("#eaf0f7", "#ffffff", "#c5d4e6", "#0f1c2e", "#4b6280", "#059669")
        };
        let t = self.tab();
        let logs = if t.js_logs.is_empty() {
            self.lang
                .t("Konsol Boa ES2025 siap - buka servo://js-lab untuk melihat log live.",
                   "Boa ES2025 Console ready - open servo://js-lab for live script logs.")
                .to_string()
        } else {
            t.js_logs.iter().take(3).cloned().collect::<Vec<_>>().join("  |  ")
        };
        format!(
            r###"<!DOCTYPE html><html><head><style>
            * {{ box-sizing:border-box; margin:0; padding:0; }}
            body {{ background:{bg}; color:{ink}; font-family:"JetBrains Mono",monospace; font-size:10px; border-top:2px solid {acc}; padding:8px 14px; }}
            .row {{ display:flex; justify-content:space-between; align-items:center; margin-bottom:6px; }}
            .pill {{ background:{surf}; border:1px solid {line}; border-radius:6px; padding:3px 8px; color:{acc}; font-weight:700; }}
            .box {{ background:{surf}; border:1px solid {line}; border-radius:8px; padding:7px 10px; color:{ink2}; line-height:1.45; }}
            </style></head><body>
            <div class="row">
                <span style="font-weight:700;color:{acc}">DEVTOOLS INSPECTOR - SERVO STYLO 0.26 + VELLO CPU 0.5 + BOA ES2025</span>
                <div>
                    <span class="pill">DOM: {nodes} nodes</span>
                    <span class="pill">JS DOM patches: {muts}</span>
                    <span class="pill">Frame: {ms} ms</span>
                </div>
            </div>
            <div class="box">&gt; {logs}</div>
            </body></html>"###,
            nodes = t.dom_nodes,
            muts = t.js_mutations,
            ms = t.render_ms,
            logs = logs.replace('<', "&lt;").replace('>', "&gt;"),
        )
    }
}

fn count_nodes(doc: &BaseDocument) -> usize {
    fn walk(doc: &BaseDocument, id: NodeId) -> usize {
        let Some(node) = doc.get_node(id) else { return 0 };
        1 + node.children.iter().map(|&c| walk(doc, c)).sum::<usize>()
    }
    walk(doc, doc.root_node().id)
}

fn hit_attr(doc: &BaseDocument, x: f32, y: f32, attr_name: &str) -> Option<String> {
    let hit = doc.hit(x, y)?;
    let mut cur = Some(hit.node_id);
    while let Some(nid) = cur {
        if let Some(node) = doc.get_node(nid) {
            if let Some(el) = node.element_data() {
                for a in el.attrs.iter() {
                    if AsRef::<str>::as_ref(&a.name.local).eq_ignore_ascii_case(attr_name) {
                        return Some(a.value.clone());
                    }
                }
            }
            cur = node.parent;
        } else {
            break;
        }
    }
    None
}

fn extract_title(html: &str) -> Option<String> {
    let low = html.to_ascii_lowercase();
    let s = low.find("<title>")? + 7;
    let e = low[s..].find("</title>")? + s;
    let t = html[s..e].trim();
    if t.is_empty() { None } else { Some(t.to_string()) }
}

fn error_page(url: &str, err: &str, lang: Lang, dark: bool) -> String {
    let bg = if dark { "#080d14" } else { "#f3f7fb" };
    let ink = if dark { "#ecf4ff" } else { "#0e1928" };
    format!(
        r###"<!DOCTYPE html><html><body style="background:{bg};color:{ink};font-family:sans-serif;padding:28px">
        <h1>{h1}</h1><p style="margin-top:10px">{url}</p><p style="margin-top:8px;color:#f43f5e">{err}</p>
        </body></html>"###,
        h1 = lang.t("Tidak dapat memuat halaman", "Unable to load page"),
    )
}
