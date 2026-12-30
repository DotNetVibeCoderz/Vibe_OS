//! Example drawings, made with the engine's own commands.

use cadcraft_doc::Drawing;
use cadcraft_engine::Session;
use serde_json::{Value, json};

struct Pen(Session);

impl Pen {
    fn new(layers: &[(&str, u8, f64, &str)]) -> Self {
        let mut s = Session::new();
        s.no_file_system = true;
        s.new_drawing(true);
        let mut p = Self(s);
        p.run("linetype", json!({"load": "*"}));
        for (name, color, weight, line) in layers {
            p.run("layer.new", json!({"name": name, "color": color, "lineweight": weight, "linetype": line}));
        }
        p
    }

    fn run(&mut self, id: &str, p: Value) -> Value {
        match self.0.execute(id, &p) {
            Ok(v) => v,
            Err(e) => {
                eprintln!("[sample] {id} {p}: {e}");
                Value::Null
            }
        }
    }

    fn on(&mut self, layer: &str) {
        self.run("layer.current", json!({ "name": layer }));
    }

    fn rect(&mut self, x0: f64, y0: f64, x1: f64, y1: f64) {
        self.run("rectang", json!({"p1": [x0, y0], "p2": [x1, y1]}));
    }

    fn line(&mut self, x0: f64, y0: f64, x1: f64, y1: f64) {
        self.run("line", json!({"points": [[x0, y0], [x1, y1]]}));
    }

    fn text(&mut self, x: f64, y: f64, height: f64, s: &str) {
        self.run("text", json!({"at": [x, y], "text": s, "height": height, "justify": "MC"}));
    }

    fn dims(&mut self, size: f64, decimals: u8) {
        self.run("dimstyle", json!({"name": "Standard", "DIMTXT": size, "DIMASZ": size * 0.8, "DIMEXO": size * 0.6, "DIMEXE": size * 0.6, "DIMGAP": size * 0.35, "DIMTAD": 1, "DIMDEC": decimals, "DIMTIH": false, "DIMTOH": false}));
    }

    fn done(self) -> Drawing {
        self.0.doc().cloned().unwrap_or_else(|_| Drawing::new_metric())
    }
}

/// A small house of 6 by 6 metres ("tipe 36"), in millimetres.
pub fn house() -> Drawing {
    let mut p = Pen::new(&[
        ("LANTAI", 252, 0.09, "Continuous"),
        ("DINDING", 7, 0.5, "Continuous"),
        ("ARSIR", 8, 0.09, "Continuous"),
        ("PINTU", 3, 0.25, "Continuous"),
        ("JENDELA", 4, 0.25, "Continuous"),
        ("PERABOT", 32, 0.18, "Continuous"),
        ("TEKS", 2, 0.18, "Continuous"),
        ("UKURAN", 1, 0.13, "Continuous"),
        ("AS", 6, 0.13, "CENTER"),
    ]);
    p.run("ltscale", json!({"scale": 12.0}));
    p.dims(150.0, 0);
    // walls 150 thick; the openings are gaps between pieces of wall
    p.on("DINDING");
    let walls: [[f64; 4]; 14] = [
        // outer walls: south, north, west, east
        [0.0, 0.0, 900.0, 150.0],
        [2100.0, 0.0, 3750.0, 150.0],
        [4650.0, 0.0, 6000.0, 150.0],
        [0.0, 5850.0, 750.0, 6000.0],
        [1950.0, 5850.0, 3300.0, 6000.0],
        [4200.0, 5850.0, 6000.0, 6000.0],
        [0.0, 150.0, 150.0, 5850.0],
        [5850.0, 150.0, 6000.0, 5850.0],
        // inside
        [2925.0, 150.0, 3075.0, 1800.0],
        [2925.0, 2700.0, 3075.0, 3300.0],
        [2925.0, 4200.0, 3075.0, 5850.0],
        [150.0, 2925.0, 2925.0, 3075.0],
        [4350.0, 4050.0, 4500.0, 4950.0],
        [4500.0, 4050.0, 5850.0, 4200.0],
    ];
    for w in walls {
        p.rect(w[0], w[1], w[2], w[3]);
    }
    let handles: Vec<_> = p.0.doc().map(|d| d.model.handles().iter().map(|h| json!(format!("{:X}", h.0))).collect()).unwrap_or_default();
    p.on("ARSIR");
    p.run("hatch", json!({"handles": handles, "pattern": "SOLID"}));
    p.on("LANTAI");
    let tiles = p.run("rectang", json!({"p1": [4500.0, 4200.0], "p2": [5850.0, 5850.0]}));
    p.run("hatch", json!({"handles": [tiles["handle"].clone()], "pattern": "NET", "scale": 60.0}));
    p.on("PINTU");
    // hinge, the arc that the leaf sweeps, and where the open leaf stands
    for (x, y, from, to, leaf) in [(3750.0, 150.0, 0.0, 90.0, 90.0f64), (2925.0, 1800.0, 90.0, 180.0, 180.0), (2925.0, 4200.0, 180.0, 270.0, 180.0), (3300.0, 5850.0, 270.0, 360.0, 270.0), (4500.0, 4950.0, 0.0, 90.0, 0.0)] {
        let (s, c) = leaf.to_radians().sin_cos();
        p.line(x, y, x + 900.0 * c, y + 900.0 * s);
        p.run("arc", json!({"center": [x, y], "radius": 900.0, "start": from, "end": to}));
    }
    p.on("JENDELA");
    for (x0, y0, x1, y1) in [(900.0, 0.0, 2100.0, 150.0), (750.0, 5850.0, 1950.0, 6000.0)] {
        p.rect(x0, y0, x1, y1);
        p.line(x0, (y0 + y1) / 2.0, x1, (y0 + y1) / 2.0);
    }
    p.on("PERABOT");
    for (x, y) in [(300.0, 300.0), (300.0, 3750.0)] {
        p.rect(x, y, x + 1600.0, y + 2000.0);
        p.run("rectang", json!({"p1": [x + 120.0, y + 1480.0], "p2": [x + 740.0, y + 1880.0], "fillet": 80.0}));
        p.run("rectang", json!({"p1": [x + 860.0, y + 1480.0], "p2": [x + 1480.0, y + 1880.0], "fillet": 80.0}));
        p.line(x, y + 1300.0, x + 1600.0, y + 1300.0);
    }
    p.run("rectang", json!({"p1": [5050.0, 1500.0], "p2": [5750.0, 3500.0], "fillet": 120.0}));
    p.line(5250.0, 1500.0, 5250.0, 3500.0);
    p.run("circle", json!({"center": [3950.0, 2700.0], "radius": 450.0}));
    let chair = p.run("rectang", json!({"p1": [3780.0, 3230.0], "p2": [4120.0, 3530.0], "fillet": 60.0}));
    let h = chair.get("handle").cloned().unwrap_or_default();
    p.run("arraypolar", json!({"handles": [h], "center": [3950.0, 2700.0], "count": 4, "associative": false}));
    p.run("ellipse", json!({"center": [5450.0, 4650.0], "major": [240.0, 0.0], "ratio": 0.75}));
    p.rect(5650.0, 4420.0, 5830.0, 4880.0);
    p.on("TEKS");
    for (x, y, s) in [(1500.0, 2660.0, "KAMAR 1"), (1500.0, 3480.0, "KAMAR 2"), (4350.0, 1250.0, "RUANG TAMU"), (3800.0, 5250.0, "DAPUR"), (5100.0, 5350.0, "KM")] {
        p.text(x, y, 190.0, s);
    }
    p.text(3000.0, -2150.0, 300.0, "DENAH RUMAH TIPE 36");
    p.text(3000.0, -2550.0, 180.0, "SKALA 1:100");
    p.on("AS");
    for v in [75.0, 3000.0, 5925.0] {
        p.line(v, -700.0, v, 6700.0);
        p.line(-700.0, v, 6700.0, v);
    }
    p.on("UKURAN");
    for (a, b) in [(75.0, 3000.0), (3000.0, 5925.0)] {
        p.run("dimlinear", json!({"p1": [a, 0.0], "p2": [b, 0.0], "at": [(a + b) / 2.0, -900.0]}));
        p.run("dimlinear", json!({"p1": [0.0, a], "p2": [0.0, b], "at": [-900.0, (a + b) / 2.0], "rotation": 90}));
    }
    p.run("dimlinear", json!({"p1": [0.0, 0.0], "p2": [6000.0, 0.0], "at": [3000.0, -1450.0]}));
    p.run("dimlinear", json!({"p1": [0.0, 0.0], "p2": [0.0, 6000.0], "at": [-1450.0, 3000.0], "rotation": 90}));
    p.on("DINDING");
    p.done()
}

/// A gear with 24 teeth: arcs, a polar array, a keyway and dimensions, in millimetres.
pub fn gear() -> Drawing {
    let mut p = Pen::new(&[("BENDA", 7, 0.5, "Continuous"), ("SUMBU", 1, 0.18, "CENTER"), ("BANTU", 8, 0.13, "DASHED"), ("ARSIR", 5, 0.09, "Continuous"), ("UKURAN", 4, 0.18, "Continuous")]);
    p.run("ltscale", json!({"scale": 0.6}));
    p.dims(3.5, 1);
    let teeth = 24.0f64;
    let step = 360.0 / teeth;
    let polar = |r: f64, a: f64| json!([r * a.to_radians().cos(), r * a.to_radians().sin()]);
    p.on("BENDA");
    let mut v = Vec::new();
    for i in 0..24 {
        let a = f64::from(i) * step;
        for (r, d) in [(43.5, -5.2), (48.0, -3.4), (52.0, -1.7), (52.0, 1.7), (48.0, 3.4), (43.5, 5.2)] {
            v.push(polar(r, 90.0 + a + d));
        }
    }
    let rim = p.run("pline", json!({"vertices": v, "closed": true}));
    p.run("circle", json!({"center": [0, 0], "radius": 36.0}));
    // the bore with its keyway
    let half = 3.0f64;
    let y = (100.0 - half * half).sqrt();
    p.run("pline", json!({"vertices": [[-half, y], [-half, 13.0], [half, 13.0], {"p": [half, y], "bulge": -(((360.0 - 2.0 * (half / 10.0).asin().to_degrees()) / 4.0).to_radians().tan())}], "closed": true}));
    let hub = p.run("circle", json!({"center": [0, 0], "radius": 17.0}));
    let hole = p.run("circle", json!({"center": [0, 26.5], "radius": 6.0}));
    p.run("arraypolar", json!({"handles": [hole["handle"].clone()], "center": [0, 0], "count": 6, "associative": false}));
    p.on("BANTU");
    p.run("circle", json!({"center": [0, 0], "radius": 48.0}));
    p.on("SUMBU");
    p.run("circle", json!({"center": [0, 0], "radius": 26.5}));
    p.line(-58.0, 0.0, 58.0, 0.0);
    p.line(0.0, -58.0, 0.0, 58.0);
    p.on("ARSIR");
    p.run("hatch", json!({"points": [[-39.5, 3.0]], "pattern": "ANSI31", "scale": 1.0}));
    p.on("UKURAN");
    p.run("dimdiameter", json!({"handle": hub["handle"].clone(), "point": [12.02, -12.02], "at": [52.0, -52.0]}));
    p.run("dimradius", json!({"center": [0, 0], "point": [-36.77, 36.77], "at": [-55.0, 55.0]}));
    p.run("dimlinear", json!({"p1": [-52, 0], "p2": [52, 0], "at": [0, -70]}));
    p.run("dimlinear", json!({"p1": [-3, 13], "p2": [3, 13], "at": [0, 66]}));
    p.run("mtext", json!({"at": [64, 52], "text": "RODA GIGI\\PZ = 24, m = 4\\PBaja S45C", "height": 4.5}));
    let _ = rim;
    p.on("BENDA");
    p.done()
}
