//! VectorCraft's plug-in crate for Buitenzorg OS. The upstream crate runs third-party WebAssembly and JavaScript
//! plug-ins with two interpreters (`wasmi`, `vectorcraft-js`). This port has no way to install one, so here the
//! list of plug-ins is always empty. An object that carries a plug-in's live effect is drawn without that effect
//! and keeps it in the file, as upstream does when the plug-in is not installed.
#![forbid(unsafe_code)]

/// What stands before a plug-in's id in the name of its live effect.
pub const PREFIX: &str = "plugin.";

/// No value of this type exists.
pub enum Plugin {}

impl Plugin {
    pub fn id(&self) -> &str {
        match *self {}
    }

    pub fn manifest(&self) -> &Manifest {
        match *self {}
    }
}

pub struct Manifest {
    pub id: String,
    pub name: String,
    pub params: Vec<String>,
}

impl Manifest {
    pub fn defaults(&self) -> serde_json::Map<String, serde_json::Value> {
        serde_json::Map::new()
    }

    pub fn params_doc(&self) -> String {
        String::new()
    }
}

pub mod deferred {
    #[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
    pub struct Stage {
        pub object: u64,
        pub effect: usize,
        pub item: Option<usize>,
    }

    pub fn revision() -> u64 {
        0
    }
}

pub mod objects {
    pub const MAX_OBJECTS: usize = 100_000;
}

pub mod registry {
    use std::collections::HashSet;
    use std::sync::{Arc, Mutex, PoisonError};

    use crate::Plugin;

    pub fn list() -> Vec<Arc<Plugin>> {
        Vec::new()
    }

    pub fn revision() -> u64 {
        0
    }

    pub fn intern(s: &str) -> &'static str {
        static KNOWN: Mutex<Option<HashSet<&'static str>>> = Mutex::new(None);
        let mut known = KNOWN.lock().unwrap_or_else(PoisonError::into_inner);
        let known = known.get_or_insert_default();
        if let Some(&k) = known.get(s) {
            return k;
        }
        let k: &'static str = Box::leak(s.to_owned().into_boxed_str());
        known.insert(k);
        k
    }
}

pub mod effect {
    use std::sync::Arc;

    use craft_geom::{FillRule, PathData, Rect};
    use serde_json::Value;
    use vectorcraft_doc::{Appearance, Document};

    use crate::Plugin;
    use crate::deferred::Stage;
    use crate::painted::Piece;

    pub const PREFIX: &str = crate::PREFIX;

    /// Lines that a plug-in shows on the canvas beside an object.
    #[derive(Clone, Debug, Default, PartialEq)]
    pub struct Overlay {
        pub lines: Vec<Line>,
    }

    #[derive(Clone, Debug, PartialEq)]
    pub struct Line {
        pub color: [u8; 4],
        pub width: f32,
        pub points: Vec<[f32; 2]>,
    }

    #[derive(Clone, Copy, Debug, Default, PartialEq)]
    pub struct Paints<'a> {
        pub appearance: Option<&'a Appearance>,
        pub item: Option<usize>,
        pub at: Option<Stage>,
    }

    #[derive(Clone, Debug, PartialEq)]
    pub struct Ran {
        pub path: PathData,
        pub overlay: Option<Arc<Overlay>>,
    }

    pub fn plugin_id(effect_id: &str) -> Option<&str> {
        effect_id.strip_prefix(PREFIX)
    }

    pub fn effect_id(plugin_id: &str) -> String {
        format!("{PREFIX}{plugin_id}")
    }

    pub fn skipped(_effect_id: &str) -> bool {
        false
    }

    pub fn installed(_effect_id: &str) -> Option<Arc<Plugin>> {
        None
    }

    pub fn paints_output(_id: &str) -> bool {
        false
    }

    pub fn needs_document(_id: &str, _params: &Value, _path: &PathData, _bounds: Rect, _rule: FillRule, _paints: Paints) -> bool {
        false
    }

    pub fn apply(_id: &str, _params: &Value, _path: &PathData, _bounds: Rect, _rule: FillRule, _paints: Paints, _doc: Option<&Document>) -> Option<PathData> {
        None
    }

    pub fn apply_painted(_id: &str, _params: &Value, _path: &PathData, _bounds: Rect, _rule: FillRule, _paints: Paints, _doc: Option<&Document>) -> Option<Arc<Vec<Piece>>> {
        None
    }

    pub fn cached(_id: &str, _params: &Value, _path: &PathData, _bounds: Rect, _rule: FillRule, _paints: Paints) -> Option<Ran> {
        None
    }
}

pub mod painted {
    use craft_geom::{FillRule, PathData};
    use vectorcraft_doc::color::{BlendMode, Paint};
    use vectorcraft_doc::{Appearance, AppearanceItem, Effect};

    pub type CheckEffect = fn(&Effect, bool) -> Result<(), String>;

    pub fn set_effect_check(_check: CheckEffect) {}

    #[derive(Clone, Debug, Default, PartialEq)]
    pub struct Look {
        pub opacity: Option<f32>,
        pub blend: Option<BlendMode>,
        pub effects: Vec<Effect>,
    }

    impl Look {
        pub fn is_empty(&self) -> bool {
            self.opacity.is_none() && self.blend.is_none() && self.effects.is_empty()
        }
    }

    /// One path that a plug-in returns. Nothing makes one here.
    #[derive(Clone, Debug, PartialEq)]
    pub struct Piece {
        pub path: PathData,
        pub rule: FillRule,
        pub fills: Option<Vec<Paint>>,
        pub strokes: Option<Vec<Paint>>,
        pub look: Look,
    }

    pub fn appearance(base: &Appearance, _p: &Piece) -> Appearance {
        base.clone()
    }

    pub fn items(item: &AppearanceItem, _p: &Piece) -> Vec<AppearanceItem> {
        vec![item.clone()]
    }
}
