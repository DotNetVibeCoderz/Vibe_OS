//! Built-in modern HTML5/CSS4/SVG/JS showcase pages (`servo://...`) in Bahasa Indonesia & English.

use crate::i18n::Lang;

pub struct BuiltinPage {
    pub title: String,
    pub html: String,
}

pub fn load_builtin(url: &str, lang: Lang, dark: bool) -> Option<BuiltinPage> {
    let key = url.trim().to_ascii_lowercase();
    match key.as_str() {
        "servo://beranda" | "servo://home" | "about:home" => Some(page_home(lang, dark)),
        "servo://css-grid" | "servo://grid" => Some(page_css_grid(lang, dark)),
        "servo://js-lab" | "servo://js" => Some(page_js_lab(lang, dark)),
        "servo://svg-vello" | "servo://svg" => Some(page_svg_vello(lang, dark)),
        "servo://acid" | "servo://compat" => Some(page_acid(lang, dark)),
        _ => None,
    }
}

fn theme_vars(dark: bool) -> &'static str {
    if dark {
        ":root { --bg: #080d14; --surface: #101826; --raised: #162235; --line: #23354f; \
         --ink: #ecf4ff; --ink2: #9eb4d1; --ink3: #6a82a3; \
         --accent: #10b981; --accent2: #38bdf8; --gold: #f59e0b; --rose: #f43f5e; }"
    } else {
        ":root { --bg: #f3f7fb; --surface: #ffffff; --raised: #ebf1f8; --line: #cbd8e8; \
         --ink: #0e1928; --ink2: #3b4f6b; --ink3: #687d99; \
         --accent: #059669; --accent2: #0284c7; --gold: #d97706; --rose: #e11d48; }"
    }
}

fn base_css(dark: bool) -> String {
    format!(
        r###"
        {}
        * {{ box-sizing: border-box; margin: 0; padding: 0; }}
        body {{
            background: var(--bg);
            color: var(--ink);
            font-family: "Plus Jakarta Sans", sans-serif;
            font-size: 13px;
            line-height: 1.5;
            padding: 18px 22px 26px 22px;
        }}
        a {{ color: var(--accent2); text-decoration: none; }}
        .hero {{
            background: linear-gradient(135deg, #0d2b26 0%, #0d1f3a 58%, #1d1538 100%);
            border: 1px solid #22544a;
            border-radius: 16px;
            padding: 18px 22px;
            margin-bottom: 16px;
            display: flex;
            justify-content: space-between;
            align-items: center;
            gap: 18px;
            color: #f0f8ff;
        }}
        .hero-light {{
            background: linear-gradient(135deg, #065f46 0%, #075985 60%, #3730a3 100%);
            border: 1px solid #0d9488;
        }}
        .eyebrow {{
            display: inline-block;
            background: rgba(16, 185, 129, 0.22);
            border: 1px solid #34d399;
            color: #6ee7b7;
            font-size: 10px;
            font-weight: 700;
            letter-spacing: 0.7px;
            padding: 3px 10px;
            border-radius: 999px;
            margin-bottom: 8px;
        }}
        h1 {{ font-size: 23px; font-weight: 700; margin-bottom: 6px; }}
        h2 {{ font-size: 14px; font-weight: 700; margin-bottom: 6px; }}
        .lead {{ font-size: 12px; color: #cbd5e1; max-width: 640px; }}
        .grid-3 {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 13px; margin-bottom: 14px; }}
        .grid-2 {{ display: grid; grid-template-columns: repeat(2, 1fr); gap: 13px; margin-bottom: 14px; }}
        .grid-4 {{ display: grid; grid-template-columns: repeat(4, 1fr); gap: 11px; margin-bottom: 14px; }}
        .card {{
            background: var(--surface);
            border: 1px solid var(--line);
            border-radius: 12px;
            padding: 13px 15px;
        }}
        .card-accent {{ border-color: var(--accent); }}
        .card-blue {{ border-color: var(--accent2); }}
        .card-gold {{ border-color: var(--gold); }}
        .muted {{ color: var(--ink2); font-size: 12px; }}
        .mono {{ font-family: "JetBrains Mono", monospace; font-size: 11px; }}
        .pill {{
            display: inline-block;
            padding: 3px 9px;
            border-radius: 999px;
            font-size: 10px;
            font-weight: 700;
            background: var(--raised);
            border: 1px solid var(--line);
            color: var(--accent);
            margin-right: 6px;
            margin-top: 6px;
        }}
        .pill-blue {{ color: var(--accent2); }}
        .pill-gold {{ color: var(--gold); }}
        .kpi {{ font-size: 21px; font-weight: 700; color: var(--accent); margin: 4px 0; }}
        .row {{ display: flex; justify-content: space-between; align-items: center; gap: 10px; }}
        .bar-bg {{ height: 8px; background: var(--raised); border-radius: 4px; overflow: hidden; margin-top: 8px; }}
        .bar-fill {{ height: 8px; background: linear-gradient(90deg, #10b981, #38bdf8); border-radius: 4px; }}
        "###,
        theme_vars(dark)
    )
}

fn page_home(lang: Lang, dark: bool) -> BuiltinPage {
    let title = lang.t("Beranda PerambanServo", "PerambanServo Home").to_string();
    let hero_cls = if dark { "hero" } else { "hero hero-light" };
    let html = format!(
        r###"<!DOCTYPE html><html><head><title>{title}</title><style>{css}</style></head><body>
        <div class="{hero_cls}">
            <div>
                <div class="eyebrow">{eyebrow}</div>
                <h1>PerambanServo v1.0 - Buitenzorg OS</h1>
                <p class="lead">{lead}</p>
                <div>
                    <span class="pill">Servo Stylo 0.26</span>
                    <span class="pill pill-blue">html5ever 0.40</span>
                    <span class="pill pill-gold">Taffy Grid + Flexbox</span>
                    <span class="pill">Vello CPU 0.5 SIMD</span>
                    <span class="pill pill-blue">Boa ES2025 JS</span>
                </div>
            </div>
            <svg width="88" height="88" viewBox="0 0 100 100" xmlns="http://www.w3.org/2000/svg">
                <defs>
                    <linearGradient id="g1" x1="0%" y1="0%" x2="100%" y2="100%">
                        <stop offset="0%" stop-color="#10b981"/>
                        <stop offset="55%" stop-color="#38bdf8"/>
                        <stop offset="100%" stop-color="#f59e0b"/>
                    </linearGradient>
                </defs>
                <circle cx="50" cy="50" r="44" fill="#07131f" stroke="url(#g1)" stroke-width="5"/>
                <circle cx="50" cy="50" r="30" fill="none" stroke="#38bdf8" stroke-width="2" stroke-dasharray="6 4"/>
                <polygon points="50,14 60,50 50,86 40,50" fill="url(#g1)"/>
                <circle cx="50" cy="50" r="8" fill="#07131f" stroke="#f59e0b" stroke-width="3"/>
            </svg>
        </div>

        <div class="grid-4">
            <div class="card card-accent">
                <div class="muted">{k1_lbl}</div>
                <div class="kpi">Stylo 0.26</div>
                <div class="muted">{k1_sub}</div>
            </div>
            <div class="card card-blue">
                <div class="muted">{k2_lbl}</div>
                <div class="kpi" style="color:var(--accent2)">Vello CPU</div>
                <div class="muted">{k2_sub}</div>
            </div>
            <div class="card card-gold">
                <div class="muted">{k3_lbl}</div>
                <div class="kpi" style="color:var(--gold)">Boa ES2025</div>
                <div class="muted">{k3_sub}</div>
            </div>
            <div class="card">
                <div class="muted">{k4_lbl}</div>
                <div class="kpi" style="color:var(--rose)">TLS 1.3</div>
                <div class="muted">{k4_sub}</div>
            </div>
        </div>

        <div class="grid-2">
            <div class="card">
                <h2>{s1_t}</h2>
                <p class="muted" style="margin-bottom:8px">{s1_d}</p>
                <div style="margin-top:4px">
                    <a href="servo://css-grid" class="pill">{l1}</a>
                    <a href="servo://js-lab" class="pill pill-blue">{l2}</a>
                    <a href="servo://svg-vello" class="pill pill-gold">{l3}</a>
                    <a href="servo://acid" class="pill">{l4}</a>
                </div>
            </div>
            <div class="card">
                <h2>{s2_t}</h2>
                <p class="muted">{s2_d}</p>
                <div class="bar-bg"><div class="bar-fill" style="width:94%"></div></div>
                <div class="row" style="margin-top:8px">
                    <span class="mono muted">POSIX musl + libbz.a (x86_64)</span>
                    <span class="mono" style="color:var(--accent)">100% Pure Rust Native ELF</span>
                </div>
            </div>
        </div>
        </body></html>"###,
        title = title,
        css = base_css(dark),
        hero_cls = hero_cls,
        eyebrow = lang.t(
            "MESIN PERAMBAN WEB MODERN NATIVE RUST - SERVO ENGINE STACK",
            "NATIVE RUST MODERN WEB ENGINE - SERVO ENGINE STACK"
        ),
        lead = lang.t(
            "Dirancang khusus untuk Buitenzorg OS: memadukan mesin CSS Servo Stylo, parser HTML5 html5ever, layout Flexbox/CSS Grid Taffy, rasterizer CPU SIMD Vello, dan eksekusi JavaScript ES2025 Boa dalam satu biner ELF native.",
            "Built natively for Buitenzorg OS: combining Servo's Stylo CSS engine, html5ever HTML5 parser, Taffy CSS Grid/Flexbox layout, Vello CPU SIMD rasterizer, and Boa ES2025 JavaScript in one native ELF."
        ),
        k1_lbl = lang.t("MESIN CSS SERVO", "SERVO CSS ENGINE"),
        k1_sub = lang.t("Grid, Flexbox, :has(), --var", "Grid, Flexbox, :has(), --var"),
        k2_lbl = lang.t("RASTERIZER 2D", "2D RASTERIZER"),
        k2_sub = lang.t("SIMD CPU tanpa wajib OpenGL", "SIMD CPU, zero OpenGL req"),
        k3_lbl = lang.t("MESIN JAVASCRIPT", "JAVASCRIPT ENGINE"),
        k3_sub = lang.t("ECMAScript murni Rust + DOM", "Pure-Rust ECMAScript + DOM"),
        k4_lbl = lang.t("JARINGAN AMAN", "SECURE NETWORK"),
        k4_sub = lang.t("Rustls HTTP/HTTPS POSIX", "Rustls HTTP/HTTPS POSIX"),
        s1_t = lang.t("Pameran Fitur & Uji Standar Web Modern", "Modern Web Feature Showcases & Benchmarks"),
        s1_d = lang.t(
            "Klik salah satu marka di bawah atau bilah atas untuk menguji langsung CSS Grid, selector :has(), eksekusi live JavaScript ES2025, dan vektor SVG Vello CPU.",
            "Click any showcase below or on the bookmark bar to live-test CSS Grid, :has() selectors, live ES2025 JavaScript execution, and Vello CPU vector SVGs."
        ),
        l1 = lang.t("Uji CSS Grid & :has()", "CSS Grid & :has()"),
        l2 = lang.t("Lab JS ES2025", "ES2025 JS Lab"),
        l3 = lang.t("Vektor SVG Vello", "Vello SVG Gallery"),
        l4 = lang.t("Komparasi Acid", "Acid Standard Check"),
        s2_t = lang.t("Arsitektur Proses-Tunggal Buitenzorg OS", "Single-Process Buitenzorg OS Architecture"),
        s2_d = lang.t(
            "Terhubung langsung ke jendela BZ_WIN_CREATE + BZ_DRAW_BLIT dan font sistem /disk/FONTS/PJSANS-R.TTF lewat lapisan POSIX musl Buitenzorg.",
            "Directly bridged to BZ_WIN_CREATE + BZ_DRAW_BLIT and system fonts /disk/FONTS/PJSANS-R.TTF via Buitenzorg's musl POSIX layer."
        ),
    );
    BuiltinPage { title, html }
}

fn page_css_grid(lang: Lang, dark: bool) -> BuiltinPage {
    let title = lang.t("Uji CSS Grid, Flexbox & :has()", "CSS Grid, Flexbox & :has() Test").to_string();
    let extra = r###"
        .bento { display: grid; grid-template-columns: 2fr 1fr 1fr; gap: 12px; margin-bottom: 14px; }
        .span2 { grid-column: span 2; }
        .has-box { padding: 12px 14px; border-radius: 10px; border: 2px solid var(--line); background: var(--surface); }
        .has-box:has(.active-tag) {
            border-color: #10b981;
            background: linear-gradient(135deg, rgba(16,185,129,0.16), rgba(56,189,248,0.12));
        }
        .flex-strip { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 10px; }
        .chip { padding: 5px 11px; border-radius: 8px; background: var(--raised); border: 1px solid var(--line); font-weight: 700; font-size: 11px; }
        .chip:nth-child(odd) { border-color: var(--accent2); color: var(--accent2); }
        .chip:nth-child(even) { border-color: var(--gold); color: var(--gold); }
    "###;
    let html = format!(
        r###"<!DOCTYPE html><html><head><title>{title}</title><style>{css}{extra}</style></head><body>
        <div class="row" style="margin-bottom:14px">
            <div>
                <h1>{h1}</h1>
                <div class="muted">{sub}</div>
            </div>
            <span class="pill" style="font-size:11px">Servo Stylo 0.26 | Taffy 0.17</span>
        </div>

        <div class="bento">
            <div class="card card-accent span2">
                <h2>CSS Grid 3-Column Bento (grid-column: span 2)</h2>
                <p class="muted">{g1}</p>
                <div class="flex-strip">
                    <div class="chip">display: grid</div>
                    <div class="chip">grid-template-columns: 2fr 1fr 1fr</div>
                    <div class="chip">calc(100% - 24px)</div>
                    <div class="chip">var(--accent)</div>
                    <div class="chip">:nth-child(odd/even)</div>
                    <div class="chip">linear-gradient()</div>
                </div>
            </div>
            <div class="card card-blue">
                <h2>Flexbox Auto-Wrap</h2>
                <p class="muted">{g2}</p>
                <div class="kpi" style="color:var(--accent2)">60+</div>
                <div class="muted">CSS4 Properties Resolved</div>
            </div>
        </div>

        <div class="grid-2">
            <div class="has-box">
                <h2>Selector CSS4 <code>:has(.active-tag)</code> - {pass_lbl}</h2>
                <p class="muted">{has_ok}</p>
                <span class="pill active-tag">MATCHED :has(.active-tag)</span>
            </div>
            <div class="has-box">
                <h2>Selector Negasi (Tanpa .active-tag)</h2>
                <p class="muted">{has_no}</p>
                <span class="pill pill-gold">DEFAULT BORDER</span>
            </div>
        </div>
        </body></html>"###,
        title = title,
        css = base_css(dark),
        extra = extra,
        h1 = lang.t("Uji Mesin Tata Letak CSS Grid, Flexbox & :has()", "CSS Grid, Flexbox & :has() Layout Showcase"),
        sub = lang.t(
            "Seluruh kotak di bawah ini dihitung secara real-time oleh Servo Stylo 0.26 + Taffy 0.17 + Parley.",
            "Every box below is computed in real time by Servo Stylo 0.26 + Taffy 0.17 + Parley."
        ),
        g1 = lang.t(
            "Tata letak Grid 2D modern dengan unit fraksional (fr), rentang kolom (span 2), dan warna bergantian :nth-child().",
            "Modern 2D Grid layout with fractional tracks (fr), column spanning (span 2), and :nth-child() alternating styling."
        ),
        g2 = lang.t("Tata letak Flexbox responsif dengan gap & perataan dinamis.", "Responsive Flexbox layout with gap & dynamic alignment."),
        pass_lbl = lang.t("TERDETEKSI AKTIF!", "ACTIVE MATCH!"),
        has_ok = lang.t(
            "Kartu induk ini otomatis disorot border hijau zamrud & gradien karena memiliki elemen anak .active-tag!",
            "This parent card automatically highlights with an emerald border & gradient because it contains .active-tag!"
        ),
        has_no = lang.t(
            "Kartu pembanding tanpa .active-tag tetap menggunakan border netral standar.",
            "Control card without .active-tag keeps the neutral default border."
        ),
    );
    BuiltinPage { title, html }
}

fn page_js_lab(lang: Lang, dark: bool) -> BuiltinPage {
    let title = lang.t("Lab JavaScript ES2025 (Boa Engine)", "ES2025 JavaScript Lab (Boa Engine)").to_string();
    let html = format!(
        r###"<!DOCTYPE html><html><head><title>{title}</title><style>{css}</style></head><body>
        <div class="row" style="margin-bottom:12px">
            <div>
                <h1>{h1}</h1>
                <div class="muted">{sub}</div>
            </div>
            <span class="pill pill-gold">Boa ES2025 | Pure Rust VM</span>
        </div>

        <div class="grid-3">
            <div class="card card-accent">
                <div class="muted">Fibonacci(20)</div>
                <div id="js-fib" class="kpi">pending...</div>
                <div class="mono muted">fib(20) via ES2025 loop</div>
            </div>
            <div class="card card-blue">
                <div class="muted">{prime_lbl}</div>
                <div id="js-primes" class="kpi" style="color:var(--accent2)">pending...</div>
                <div class="mono muted">Array.filter + Sieve</div>
            </div>
            <div class="card card-gold">
                <div class="muted">DOM Mutation Status</div>
                <div id="js-status" class="kpi" style="color:var(--gold)">pending...</div>
                <div class="mono muted">document.getElementById()</div>
            </div>
        </div>

        <div class="card">
            <h2>{out_title}</h2>
            <p id="js-json" class="mono" style="color:var(--accent);margin-top:8px">Menunggu eksekusi skrip...</p>
            <p id="js-sum" class="muted" style="margin-top:8px">Waiting for Boa VM...</p>
        </div>

        <script>
            function fib(n) {{
                let a = 0, b = 1;
                for (let i = 0; i < n; i++) {{ let t = a + b; a = b; b = t; }}
                return a;
            }}
            const primes = [];
            for (let n = 2; n <= 100; n++) {{
                let ok = true;
                for (let d = 2; d * d <= n; d++) if (n % d === 0) {{ ok = false; break; }}
                if (ok) primes.push(n);
            }}
            const f20 = fib(20);
            const payload = JSON.stringify({{
                engine: "PerambanServo/Boa-0.20",
                fib20: f20,
                primeCount: primes.length,
                sumPrimes: primes.reduce((acc, x) => acc + x, 0)
            }});
            console.log("[Boa ES2025] fib(20) = " + f20 + ", primes<=100 = " + primes.length);
            console.log("[Boa ES2025] JSON = " + payload);
            document.setText("js-fib", String(f20));
            document.setText("js-primes", primes.length + " primes");
            document.setText("js-status", "ES2025 OK!");
            document.setText("js-json", payload);
            document.setText("js-sum", "Top primes: " + primes.slice(-6).join(", ") + " | Sum = " + primes.reduce((a, b) => a + b, 0));
        </script>
        </body></html>"###,
        title = title,
        css = base_css(dark),
        h1 = lang.t("Laboratorium JavaScript ES2025 (Boa Engine)", "ES2025 JavaScript Lab (Boa Engine)"),
        sub = lang.t(
            "Kode &lt;script&gt; pada halaman ini dieksekusi langsung oleh VM JavaScript Boa 0.20 dan memutasi DOM sebelum dirender Servo Stylo + Vello CPU.",
            "The &lt;script&gt; tag in this page runs live inside the Boa 0.20 JS VM and mutates the DOM before Servo Stylo + Vello CPU rendering."
        ),
        prime_lbl = lang.t("Bilangan Prima <= 100", "Primes <= 100"),
        out_title = lang.t("Hasil Eksekusi Live JSON & Array Reduce", "Live JSON & Array.reduce Execution Output"),
    );
    BuiltinPage { title, html }
}

fn page_svg_vello(lang: Lang, dark: bool) -> BuiltinPage {
    let title = lang.t("Galeri Vektor SVG & Vello CPU", "Vello CPU & SVG Vector Gallery").to_string();
    let html = format!(
        r###"<!DOCTYPE html><html><head><title>{title}</title><style>{css}</style></head><body>
        <div class="row" style="margin-bottom:14px">
            <div>
                <h1>{h1}</h1>
                <div class="muted">{sub}</div>
            </div>
            <span class="pill">usvg 0.51 | anyrender_svg | vello_cpu 0.5</span>
        </div>

        <div class="grid-3">
            <div class="card" style="text-align:center">
                <h2>Borobudur Stupa SVG</h2>
                <svg width="200" height="140" viewBox="0 0 200 140" xmlns="http://www.w3.org/2000/svg">
                    <defs>
                        <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
                            <stop offset="0%" stop-color="#0f172a"/>
                            <stop offset="100%" stop-color="#0d9488"/>
                        </linearGradient>
                    </defs>
                    <rect x="4" y="4" width="192" height="132" rx="12" fill="url(#sky)"/>
                    <circle cx="156" cy="34" r="16" fill="#fbbf24"/>
                    <rect x="24" y="106" width="152" height="18" rx="3" fill="#334155"/>
                    <rect x="42" y="88" width="116" height="18" rx="3" fill="#475569"/>
                    <rect x="64" y="70" width="72" height="18" rx="3" fill="#64748b"/>
                    <path d="M 80 70 Q 100 32 120 70 Z" fill="#f59e0b"/>
                    <rect x="97" y="24" width="6" height="22" fill="#fde047"/>
                </svg>
                <div class="muted">Gradien Linear + Kurva Bezier</div>
            </div>

            <div class="card" style="text-align:center">
                <h2>Grafik Performa Vello CPU</h2>
                <svg width="200" height="140" viewBox="0 0 200 140" xmlns="http://www.w3.org/2000/svg">
                    <rect x="4" y="4" width="192" height="132" rx="12" fill="#0b1320"/>
                    <line x1="22" y1="114" x2="182" y2="114" stroke="#334155" stroke-width="2"/>
                    <rect x="32" y="76" width="26" height="38" rx="4" fill="#38bdf8"/>
                    <rect x="72" y="54" width="26" height="60" rx="4" fill="#10b981"/>
                    <rect x="112" y="34" width="26" height="80" rx="4" fill="#f59e0b"/>
                    <rect x="152" y="22" width="26" height="92" rx="4" fill="#f43f5e"/>
                    <path d="M 45 72 L 85 50 L 125 30 L 165 18" fill="none" stroke="#f8fafc" stroke-width="3"/>
                </svg>
                <div class="muted">Anti-Aliased SIMD Paths</div>
            </div>

            <div class="card" style="text-align:center">
                <h2>Emblem Nusantara Orbital</h2>
                <svg width="200" height="140" viewBox="0 0 200 140" xmlns="http://www.w3.org/2000/svg">
                    <rect x="4" y="4" width="192" height="132" rx="12" fill="#101426"/>
                    <ellipse cx="100" cy="70" rx="68" ry="26" fill="none" stroke="#38bdf8" stroke-width="3" transform="rotate(-22 100 70)"/>
                    <ellipse cx="100" cy="70" rx="68" ry="26" fill="none" stroke="#10b981" stroke-width="3" transform="rotate(22 100 70)"/>
                    <circle cx="100" cy="70" r="24" fill="#f59e0b"/>
                    <circle cx="100" cy="70" r="14" fill="#0b1320"/>
                    <circle cx="100" cy="70" r="6" fill="#34d399"/>
                </svg>
                <div class="muted">SVG Transforms &amp; Strokes</div>
            </div>
        </div>
        </body></html>"###,
        title = title,
        css = base_css(dark),
        h1 = lang.t("Pameran Vektor SVG & Rasterizer Vello CPU SIMD", "SVG Vector Gallery & Vello CPU SIMD Rasterizer"),
        sub = lang.t(
            "Semua grafis SVG di bawah ini di-parse dengan usvg 0.51 dan dirender langsung di CPU tanpa GPU OpenGL.",
            "All inline SVG graphics below are parsed via usvg 0.51 and rasterized directly on CPU without OpenGL."
        ),
    );
    BuiltinPage { title, html }
}

fn page_acid(lang: Lang, dark: bool) -> BuiltinPage {
    let title = lang.t("Komparasi Standar Web Modern", "Modern Web Standards Check").to_string();
    let html = format!(
        r###"<!DOCTYPE html><html><head><title>{title}</title><style>{css}</style></head><body>
        <h1>{h1}</h1>
        <p class="muted" style="margin-bottom:14px">{sub}</p>
        <div class="grid-2">
            <div class="card card-accent">
                <h2>PerambanServo (Servo Stylo + Vello CPU + Boa)</h2>
                <div class="muted" style="margin-top:6px">
                    <p>- HTML5 WHATWG Parser: <strong>html5ever 0.40 (Servo)</strong></p>
                    <p>- CSS4 Cascade, Grid, Flexbox, :has(), --var: <strong>Stylo 0.26 (Servo)</strong></p>
                    <p>- 2D Vector &amp; SVG SIMD Software Renderer: <strong>Vello CPU 0.5</strong></p>
                    <p>- JavaScript ES2025 + DOM Bridge: <strong>Boa 0.20 (Pure Rust)</strong></p>
                    <p>- TLS 1.3 HTTPS Networking: <strong>Rustls + WebPKI</strong></p>
                </div>
            </div>
            <div class="card">
                <h2>Peramban Bawaan (NetSurf + QuickJS)</h2>
                <div class="muted" style="margin-top:6px">
                    <p>- Mesin: NetSurf C ringan (7-8 MB)</p>
                    <p>- CSS Grid &amp; :has(): Terbatas / parsial</p>
                    <p>- SVG Gradien Kompleks: Terbatas</p>
                    <p>- Peran Ekosistem: Tetap tersedia sebagai pilihan super-ringan</p>
                </div>
            </div>
        </div>
        </body></html>"###,
        title = title,
        css = base_css(dark),
        h1 = lang.t("Uji Kepatuhan Standar Web - PerambanServo vs NetSurf", "Web Standards Matrix - PerambanServo vs NetSurf"),
        sub = lang.t(
            "Menghadirkan tumpukan mesin peramban Rust/Servo modern secara native di atas POSIX musl Buitenzorg OS.",
            "Bringing the modern Rust/Servo browser engine stack natively on top of Buitenzorg OS POSIX musl."
        ),
    );
    BuiltinPage { title, html }
}
