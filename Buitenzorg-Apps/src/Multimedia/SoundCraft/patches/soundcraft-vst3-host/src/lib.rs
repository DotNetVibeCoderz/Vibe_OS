//! Stand-in for the upstream `soundcraft-vst3-host`. Buitenzorg OS has no VST3 plugins (and none of the
//! desktop libraries the real host needs), so this offers the functions `soundcraft-mix` calls and
//! reports every plugin as missing. SoundCraft's built-in plugins are not affected.

use soundcraft_dsp::Plugin;

pub const ID_PREFIX: &str = "vst3:";

/// No plugin of this format can be loaded here.
pub fn create(_id: &str) -> Option<Box<dyn Plugin>> {
    None
}

/// What the mixer asks about a scanned plugin; there are none.
pub struct PluginInfo;

pub fn plugin_info(_id: &str) -> Option<&'static PluginInfo> {
    None
}

/// Is a plugin being loaded in the background? Never.
pub fn trying(_id: &str) -> bool {
    false
}

pub fn tries() -> (usize, u64) {
    (0, 0)
}

/// Whether this thread waits for plugins to load. Returns the previous setting.
pub fn set_waiting(_on: bool) -> bool {
    false
}

pub fn param_text_on_this_thread() -> bool {
    true
}

pub fn component_state(state: &[u8]) -> &[u8] {
    state
}

pub fn reads_of_process() -> Option<u64> {
    None
}
