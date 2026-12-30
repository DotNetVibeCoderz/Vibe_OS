//! Rich flagship spreadsheet workbooks (bilingual ID/EN) powered by genuine
//! upstream `gridcraft-model` + `gridcraft-calc` (400+ live Excel formulas).

use std::sync::Arc;

use gridcraft_core::{CellRef, Value};
use gridcraft_model::{Cell, Formula, NumFmt, Sheet, Style, StyleId, Workbook};

use crate::i18n::Lang;

fn add_num_style(wb: &mut Workbook, fmt: &str, bold: bool) -> StyleId {
    let mut st = Style::default();
    st.num_fmt = NumFmt::new(fmt);
    st.font.bold = bold;
    wb.styles.intern(st)
}

fn set_txt(sh: &mut Sheet, r: u32, c: u32, s: &str, st: StyleId) {
    let mut cell = Cell::value(Value::from(s));
    cell.style = st;
    sh.set_cell(CellRef::new(r, c), cell);
}

fn set_num(sh: &mut Sheet, r: u32, c: u32, v: f64, st: StyleId) {
    let mut cell = Cell::value(Value::number(v));
    cell.style = st;
    sh.set_cell(CellRef::new(r, c), cell);
}

fn set_f(sh: &mut Sheet, r: u32, c: u32, expr: &str, st: StyleId) {
    let mut cell = Cell::formula(Formula::new(expr));
    cell.style = st;
    sh.set_cell(CellRef::new(r, c), cell);
}

/// Workbook 0: Multi-Sheet Financial P&L + Formula Engine Showcase.
pub fn financial_workbook(lang: Lang) -> Workbook {
    let mut wb = Workbook::new();
    let st_hdr = add_num_style(&mut wb, "General", true);
    let st_txt = add_num_style(&mut wb, "General", false);
    let st_cur = add_num_style(&mut wb, "#,##0", false);
    let st_cur_b = add_num_style(&mut wb, "#,##0", true);
    let st_pct = add_num_style(&mut wb, "0.0%", false);
    let st_pct_b = add_num_style(&mut wb, "0.0%", true);

    // Sheet 0: Ringkasan Keuangan / P&L Dashboard
    if let Some(sh) = wb.sheet_mut(0) {
        sh.name = lang.t("Keuangan_2026", "Finance_2026").into();
        let headers = if lang == Lang::Id {
            ["Periode", "Pendapatan", "HPP", "Laba Kotor", "Biaya Ops", "Laba Bersih", "Margin", "Status"]
        } else {
            ["Period", "Revenue", "COGS", "Gross Profit", "OpEx", "Net Profit", "Margin", "Status"]
        };
        for (c, h) in headers.iter().enumerate() {
            set_txt(sh, 0, c as u32, h, st_hdr);
        }

        let months = if lang == Lang::Id {
            [
                ("Januari", 185_000.0, 74_000.0, 42_000.0),
                ("Februari", 198_500.0, 78_200.0, 43_500.0),
                ("Maret", 224_000.0, 86_500.0, 46_000.0),
                ("April", 216_000.0, 84_000.0, 45_200.0),
                ("Mei", 248_500.0, 92_000.0, 48_000.0),
                ("Juni", 279_000.0, 101_500.0, 51_000.0),
            ]
        } else {
            [
                ("January", 185_000.0, 74_000.0, 42_000.0),
                ("February", 198_500.0, 78_200.0, 43_500.0),
                ("March", 224_000.0, 86_500.0, 46_000.0),
                ("April", 216_000.0, 84_000.0, 45_200.0),
                ("May", 248_500.0, 92_000.0, 48_000.0),
                ("June", 279_000.0, 101_500.0, 51_000.0),
            ]
        };

        for (i, (m, rev, cogs, opex)) in months.iter().enumerate() {
            let r = (i + 1) as u32;
            let er = r + 1; // 1-based Excel row
            set_txt(sh, r, 0, m, st_txt);
            set_num(sh, r, 1, *rev, st_cur);
            set_num(sh, r, 2, *cogs, st_cur);
            set_f(sh, r, 3, &format!("=B{er}-C{er}"), st_cur);
            set_num(sh, r, 4, *opex, st_cur);
            set_f(sh, r, 5, &format!("=D{er}-E{er}"), st_cur_b);
            set_f(sh, r, 6, &format!("=F{er}/B{er}"), st_pct);
            let status_f = if lang == Lang::Id {
                format!("=IF(G{er}>=0.40,\"Unggul\",IF(G{er}>=0.35,\"Tumbuh\",\"Stabil\"))")
            } else {
                format!("=IF(G{er}>=0.40,\"Star\",IF(G{er}>=0.35,\"Growth\",\"Steady\"))")
            };
            set_f(sh, r, 7, &status_f, st_txt);
        }

        // Summary KPI rows (Rows 7..10 -> Excel rows 8..11)
        set_txt(sh, 7, 0, lang.t("TOTAL S1", "H1 TOTAL"), st_hdr);
        for c in 1..=5 {
            let col = gridcraft_core::col_to_letters(c);
            set_f(sh, 7, c, &format!("=SUM({col}2:{col}7)"), st_cur_b);
        }
        set_f(sh, 7, 6, "=F8/B8", st_pct_b);
        set_f(sh, 7, 7, "=COUNTIF(G2:G7,\">=0.40\")", st_hdr);

        set_txt(sh, 8, 0, lang.t("RATA-RATA", "AVERAGE"), st_hdr);
        for c in 1..=5 {
            let col = gridcraft_core::col_to_letters(c);
            set_f(sh, 8, c, &format!("=AVERAGE({col}2:{col}7)"), st_cur);
        }
        set_f(sh, 8, 6, "=AVERAGE(G2:G7)", st_pct);
        set_f(sh, 8, 7, "=MEDIAN(F2:F7)", st_cur);

        set_txt(sh, 9, 0, lang.t("MAKSIMUM", "MAXIMUM"), st_hdr);
        for c in 1..=5 {
            let col = gridcraft_core::col_to_letters(c);
            set_f(sh, 9, c, &format!("=MAX({col}2:{col}7)"), st_cur);
        }
        set_f(sh, 9, 6, "=MAX(G2:G7)", st_pct);
        set_f(sh, 9, 7, "=STDEV(F2:F7)", st_cur);

        set_txt(sh, 10, 0, lang.t("PROYEKSI +15%", "FORECAST +15%"), st_hdr);
        set_f(sh, 10, 1, "=B8*1.15", st_cur_b);
        set_f(sh, 10, 2, "=C8*1.08", st_cur);
        set_f(sh, 10, 3, "=B11-C11", st_cur);
        set_f(sh, 10, 4, "=E8*1.05", st_cur);
        set_f(sh, 10, 5, "=D11-E11", st_cur_b);
        set_f(sh, 10, 6, "=F11/B11", st_pct_b);
        set_f(sh, 10, 7, "=IF(F11>F8,\"+OK\",\"CHECK\")", st_hdr);
    }

    // Sheet 1: Anggaran Divisi / Budget Tracker
    let mut sh2 = Sheet::new(lang.t("Anggaran", "Budget"));
    let h2 = if lang == Lang::Id {
        ["Divisi", "Anggaran", "Realisasi", "Selisih", "Serapan", "Prioritas", "Status", "Skor"]
    } else {
        ["Division", "Budget", "Actual", "Variance", "Used %", "Priority", "Status", "Score"]
    };
    for (c, h) in h2.iter().enumerate() {
        set_txt(&mut sh2, 0, c as u32, h, st_hdr);
    }
    let divs = if lang == Lang::Id {
        [
            ("Kernel Rust", 120_000.0, 108_500.0, "Tinggi"),
            ("Suite Office", 95_000.0, 89_200.0, "Tinggi"),
            ("Riset AI", 140_000.0, 134_800.0, "Tinggi"),
            ("QA & QEMU", 65_000.0, 54_000.0, "Sedang"),
            ("Desain UI", 58_000.0, 52_400.0, "Sedang"),
            ("Komunitas", 42_000.0, 39_100.0, "Normal"),
        ]
    } else {
        [
            ("Rust Kernel", 120_000.0, 108_500.0, "High"),
            ("Office Suite", 95_000.0, 89_200.0, "High"),
            ("AI Research", 140_000.0, 134_800.0, "High"),
            ("QA & QEMU", 65_000.0, 54_000.0, "Medium"),
            ("UI Design", 58_000.0, 52_400.0, "Medium"),
            ("Community", 42_000.0, 39_100.0, "Normal"),
        ]
    };
    for (i, (name, bud, act, pri)) in divs.iter().enumerate() {
        let r = (i + 1) as u32;
        let er = r + 1;
        set_txt(&mut sh2, r, 0, name, st_txt);
        set_num(&mut sh2, r, 1, *bud, st_cur);
        set_num(&mut sh2, r, 2, *act, st_cur);
        set_f(&mut sh2, r, 3, &format!("=B{er}-C{er}"), st_cur);
        set_f(&mut sh2, r, 4, &format!("=C{er}/B{er}"), st_pct);
        set_txt(&mut sh2, r, 5, pri, st_txt);
        set_f(&mut sh2, r, 6, &format!("=IF(E{er}<=0.95,\"OnTrack\",\"Tight\")"), st_txt);
        set_f(&mut sh2, r, 7, &format!("=ROUND((1-ABS(0.9-E{er}))*100,1)"), st_txt);
    }
    set_txt(&mut sh2, 7, 0, lang.t("TOTAL", "TOTAL"), st_hdr);
    set_f(&mut sh2, 7, 1, "=SUM(B2:B7)", st_cur_b);
    set_f(&mut sh2, 7, 2, "=SUM(C2:C7)", st_cur_b);
    set_f(&mut sh2, 7, 3, "=SUM(D2:D7)", st_cur_b);
    set_f(&mut sh2, 7, 4, "=C8/B8", st_pct_b);
    set_f(&mut sh2, 7, 7, "=AVERAGE(H2:H7)", st_hdr);
    wb.sheets.push(Arc::new(sh2));

    // Sheet 2: Formula Lab (400+ Excel Engine Benchmark)
    let mut sh3 = Sheet::new(lang.t("Lab_Rumus", "Formula_Lab"));
    let h3 = if lang == Lang::Id {
        ["Kategori", "Rumus Uji", "Hasil Live", "Keterangan"]
    } else {
        ["Category", "Test Formula", "Live Result", "Description"]
    };
    for (c, h) in h3.iter().enumerate() {
        set_txt(&mut sh3, 0, c as u32, h, st_hdr);
    }
    let demos = [
        ("Financial", "=ABS(PMT(0.08/12,36,-120000))", "Monthly loan payment (8% APR, 36m)"),
        ("Financial", "=FV(0.06/12,60,-2500)", "5-year savings Future Value"),
        ("Statistics", "=STDEV(12,18,22,25,31,38)", "Sample standard deviation"),
        ("Statistics", "=PERCENTILE({10,20,30,40,50},0.75)", "75th percentile (array literal)"),
        ("Math", "=ROUND(PI()*POWER(12,2),2)", "Circle area r=12"),
        ("Lookup", "=INDEX({100,250,420,680},1,3)", "Array constant INDEX lookup"),
        ("Logic", "=LET(x,144,y,SQRT(x),y*10+5)", "Modern Excel LET binding"),
        ("Text", "=UPPER(\"buitenzorg\")&\" OS\"", "String concat & transform"),
    ];
    for (i, (cat, expr, desc)) in demos.iter().enumerate() {
        let r = (i + 1) as u32;
        set_txt(&mut sh3, r, 0, cat, st_txt);
        set_txt(&mut sh3, r, 1, expr, st_txt);
        set_f(&mut sh3, r, 2, expr, st_cur_b);
        set_txt(&mut sh3, r, 3, desc, st_txt);
    }
    wb.sheets.push(Arc::new(sh3));

    wb
}
