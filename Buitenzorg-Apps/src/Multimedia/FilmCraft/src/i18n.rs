//! Bilingual localization (Bahasa Indonesia & English) for FilmCraft on Buitenzorg OS.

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

/// Why an edit was refused, in the interface language: the messages of `filmcraft_edit::EditError`.
pub fn edit_error(lang: Lang, e: &str) -> String {
    let id = [
        ("handles", "bahan klipnya habis"),
        ("shorter than one frame", "klip jadi lebih pendek dari satu bingkai"),
        ("nothing to do", "tidak ada yang berubah"),
        ("break sync", "ada klip lain yang menghalangi"),
        ("locked", "treknya terkunci"),
        ("no clip", "klipnya tidak ada"),
        ("no such track", "klipnya tidak ada"),
    ];
    match (lang, id.iter().find(|(en, _)| e.contains(en))) {
        (Lang::Id, Some((_, text))) => (*text).into(),
        (Lang::En, Some(("break sync", _))) => "another clip is in the way".into(),
        _ => e.into(),
    }
}
