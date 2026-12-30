//! Stand-in for the upstream `soundcraft-au-host`. Buitenzorg OS has no Audio Unit plugins (and none of the
//! desktop libraries the real host needs), so this offers the functions `soundcraft-mix` calls and
//! reports every plugin as missing. SoundCraft's built-in plugins are not affected.

use soundcraft_dsp::Plugin;

pub const ID_PREFIX: &str = "au:";

/// No plugin of this format can be loaded here.
pub fn create(_id: &str) -> Option<Box<dyn Plugin>> {
    None
}
