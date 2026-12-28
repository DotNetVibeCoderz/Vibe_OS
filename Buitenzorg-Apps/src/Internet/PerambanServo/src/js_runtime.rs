//! Pure-Rust ECMAScript ES2025 JavaScript runtime powered by Boa Engine 0.20
//! with console capture and DOM mutation bridge for PerambanServo.

use boa_engine::property::Attribute;
use boa_engine::{Context, JsArgs, JsResult, JsString, JsValue, NativeFunction, Source};
use std::cell::RefCell;

#[derive(Default)]
struct BridgeState {
    logs: Vec<String>,
    patches: Vec<(String, String)>,
}

thread_local! {
    static BRIDGE: RefCell<BridgeState> = RefCell::new(BridgeState::default());
}

fn native_log(_this: &JsValue, args: &[JsValue], ctx: &mut Context) -> JsResult<JsValue> {
    let mut parts = Vec::with_capacity(args.len());
    for a in args {
        parts.push(a.to_string(ctx)?.to_std_string_escaped());
    }
    let line = parts.join(" ");
    BRIDGE.with(|b| b.borrow_mut().logs.push(line));
    Ok(JsValue::undefined())
}

fn native_set_text(_this: &JsValue, args: &[JsValue], ctx: &mut Context) -> JsResult<JsValue> {
    let id = args.get_or_undefined(0).to_string(ctx)?.to_std_string_escaped();
    let val = args.get_or_undefined(1).to_string(ctx)?.to_std_string_escaped();
    BRIDGE.with(|b| b.borrow_mut().patches.push((id, val)));
    Ok(JsValue::undefined())
}

#[allow(dead_code)]
pub struct JsRunReport {
    pub patched_html: String,
    pub console_logs: Vec<String>,
    pub scripts_executed: usize,
    pub mutations_applied: usize,
    pub errors: Vec<String>,
}

/// Extracts all inline `<script>...</script>` blocks, executes them in Boa ES2025,
/// and applies DOM `setText` / `getElementById().textContent` mutations into HTML.
pub fn run_page_scripts(html: &str) -> JsRunReport {
    let scripts = extract_scripts(html);
    if scripts.is_empty() {
        return JsRunReport {
            patched_html: html.to_string(),
            console_logs: Vec::new(),
            scripts_executed: 0,
            mutations_applied: 0,
            errors: Vec::new(),
        };
    }

    BRIDGE.with(|b| {
        let mut st = b.borrow_mut();
        st.logs.clear();
        st.patches.clear();
    });

    let mut ctx = Context::default();
    let _ = ctx.register_global_builtin_callable(
        JsString::from("__bz_log"),
        1,
        NativeFunction::from_fn_ptr(native_log),
    );
    let _ = ctx.register_global_builtin_callable(
        JsString::from("__bz_set_text"),
        2,
        NativeFunction::from_fn_ptr(native_set_text),
    );
    let _ = ctx.register_global_property(
        JsString::from("__bz_engine"),
        JsString::from("PerambanServo/1.0"),
        Attribute::READONLY,
    );

    let shim = r#"
        globalThis.console = {
            log: (...args) => __bz_log(args.map(String).join(" ")),
            info: (...args) => __bz_log("[info] " + args.map(String).join(" ")),
            warn: (...args) => __bz_log("[warn] " + args.map(String).join(" ")),
            error: (...args) => __bz_log("[error] " + args.map(String).join(" ")),
        };
        globalThis.document = {
            setText: (id, txt) => __bz_set_text(String(id), String(txt)),
            getElementById: (id) => ({
                set textContent(v) { __bz_set_text(String(id), String(v)); },
                set innerHTML(v) { __bz_set_text(String(id), String(v)); },
            }),
        };
    "#;
    if let Err(e) = ctx.eval(Source::from_bytes(shim.as_bytes())) {
        eprintln!("[PerambanServo JS shim err] {e}");
    }

    let mut errors = Vec::new();
    let mut executed = 0usize;
    for code in &scripts {
        executed += 1;
        if let Err(e) = ctx.eval(Source::from_bytes(code.as_bytes())) {
            eprintln!("[PerambanServo JS script err] {e}");
            errors.push(format!("{e}"));
        }
    }

    let (logs, patches) = BRIDGE.with(|b| {
        let mut st = b.borrow_mut();
        (std::mem::take(&mut st.logs), std::mem::take(&mut st.patches))
    });

    let mut out = html.to_string();
    let mut applied = 0usize;
    for (id, val) in &patches {
        if replace_element_inner(&mut out, id, val) {
            applied += 1;
        }
    }

    JsRunReport {
        patched_html: out,
        console_logs: logs,
        scripts_executed: executed,
        mutations_applied: applied,
        errors,
    }
}

fn extract_scripts(html: &str) -> Vec<String> {
    let mut out = Vec::new();
    let lower = html.to_ascii_lowercase();
    let mut pos = 0;
    while let Some(rel_start) = lower[pos..].find("<script") {
        let start = pos + rel_start;
        let Some(rel_gt) = lower[start..].find('>') else { break };
        let body_start = start + rel_gt + 1;
        let Some(rel_end) = lower[body_start..].find("</script>") else { break };
        let body_end = body_start + rel_end;
        let code = html[body_start..body_end].trim();
        if !code.is_empty() {
            out.push(code.to_string());
        }
        pos = body_end + "</script>".len();
    }
    out
}

fn replace_element_inner(html: &mut String, id: &str, new_text: &str) -> bool {
    let needle1 = format!("id=\"{id}\"");
    let needle2 = format!("id='{id}'");
    let Some(id_pos) = html.find(&needle1).or_else(|| html.find(&needle2)) else {
        return false;
    };
    let Some(open_end_rel) = html[id_pos..].find('>') else {
        return false;
    };
    let content_start = id_pos + open_end_rel + 1;
    let Some(close_rel) = html[content_start..].find("</") else {
        return false;
    };
    let content_end = content_start + close_rel;
    let escaped = new_text
        .replace('&', "&amp;")
        .replace('<', "&lt;")
        .replace('>', "&gt;");
    html.replace_range(content_start..content_end, &escaped);
    true
}
