//! The frame of a Craft Suite app on Buitenzorg OS. An app implements [`Craft`]: its Ribbon tabs, its canvas, its
//! panel and what its commands do. [`run`] adds the rest: the window, mouse and keyboard, Phone / Tablet / PC / TV
//! layout, light and dark, Indonesian and English, the command line and the frame of the self-test.

pub mod draw;
pub mod frame;
pub mod test;
pub mod tools;

pub use craft_bz_ui::win as bz_win;
pub use craft_bz_ui::{CraftPalette, DeviceClass, DeviceOverride, FrameBuf, Icon, Rect, RibbonBtn, RibbonColumn, RibbonGroup, RibbonTab, save_document};
pub use draw::{Panel, Row, Slider, Ui, mix};
pub use frame::{Cmd, Craft, Frame, Group, Lang, Tab, big, group, run, stack};
pub use test::Checks;
pub use tools::{History, View};
