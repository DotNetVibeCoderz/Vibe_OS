//! Bilingual localization (Bahasa Indonesia & English) for VectorCraft on Buitenzorg OS.

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Lang {
    Id,
    En,
}

impl Lang {
    pub fn from_arg(s: &str) -> Self {
        if s.eq_ignore_ascii_case("en") || s.eq_ignore_ascii_case("english") { Self::En } else { Self::Id }
    }

    pub fn toggle(self) -> Self {
        match self {
            Self::Id => Self::En,
            Self::En => Self::Id,
        }
    }

    pub fn is_en(self) -> bool {
        self == Self::En
    }

    /// Pick the Indonesian or English string.
    pub fn t(self, id: &'static str, en: &'static str) -> &'static str {
        if self.is_en() { en } else { id }
    }
}
