//! Bilingual UI string catalog for WordCraft (Bahasa Indonesia & English).

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Lang {
    Id,
    En,
}

impl Lang {
    pub fn from_arg(s: &str) -> Self {
        if s.eq_ignore_ascii_case("en") || s.eq_ignore_ascii_case("english") {
            Self::En
        } else {
            Self::Id
        }
    }

    pub fn toggle(self) -> Self {
        match self {
            Self::Id => Self::En,
            Self::En => Self::Id,
        }
    }

    pub fn code(self) -> &'static str {
        match self {
            Self::Id => "ID",
            Self::En => "EN",
        }
    }

    pub fn t<'a>(self, id: &'a str, en: &'a str) -> &'a str {
        match self {
            Self::Id => id,
            Self::En => en,
        }
    }
}
