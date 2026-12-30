//! The self-test every app runs on the PC and in Buitenzorg OS.

use craft_bz_ui::{DeviceClass, DeviceOverride};

use crate::frame::{Craft, Frame, Lang};

pub struct Checks {
    name: &'static str,
    passed: usize,
    run: usize,
    total: usize,
}

impl Checks {
    pub fn new<T: Craft>(total: usize) -> Self {
        println!("=== {} v{} Self-Test (storytold/{} + craft-bz-ui) ===", T::NAME, T::VERSION, T::NAME.to_ascii_lowercase());
        Self { name: T::NAME, passed: 0, run: 0, total }
    }

    pub fn check(&mut self, name: &str, ok: bool, detail: &str) {
        self.run += 1;
        self.passed += ok as usize;
        println!("  [{}] {:02}. {name}: {detail}", if ok { "PASS" } else { "FAIL" }, self.run);
        let _ = std::io::Write::flush(&mut std::io::stdout());
    }

    /// The interface on a phone in English and light with its drawer, and on a TV.
    pub fn screens<T: Craft>(&mut self) {
        let mut phone = Frame::<T>::new(430, 660, Lang::En, false);
        phone.render();
        let page = phone.share_painted();
        phone.ribbon.drawer_open = true;
        phone.render();
        let drawer = phone.slider_count() + phone.hit_count();
        let mut tv = Frame::<T>::new(1440, 820, Lang::Id, true);
        tv.set_device(DeviceOverride::Tv);
        tv.render();
        let ok = phone.device_class() == DeviceClass::Phone && tv.device_class() == DeviceClass::Tv && page > 0.3 && tv.share_painted() > 0.3 && drawer > 2;
        self.check("Phone 430x660 & TV 1440x820", ok, &format!("{:.0}% / {:.0}% painted, {drawer} controls in the drawer", page * 100.0, tv.share_painted() * 100.0));
    }

    /// Prints the result and the milestone, and returns the exit code.
    pub fn finish(self) -> i32 {
        println!("=== Result: {}/{} passed ===", self.passed, self.total);
        if self.passed == self.total && self.run == self.total {
            println!("MILESTONE: {} OK", self.name.to_ascii_uppercase());
            0
        } else {
            1
        }
    }
}

impl<T: Craft> Frame<T> {
    fn slider_count(&self) -> usize {
        self.sliders_for_test().0
    }

    fn hit_count(&self) -> usize {
        self.sliders_for_test().1
    }
}

/// `ok` or the error, with the size of a result.
pub fn size(r: &Result<Vec<u8>, String>) -> String {
    match r {
        Ok(b) => format!("{} bytes", b.len()),
        Err(e) => format!("error: {e}"),
    }
}
