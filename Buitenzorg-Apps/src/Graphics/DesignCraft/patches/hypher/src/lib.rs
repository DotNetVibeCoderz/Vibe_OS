//! Lean `hypher` stub for Buitenzorg OS DesignCraft.
//! Keeps whole-word Knuth–Plass justification intact while omitting ~750 KiB of
//! 24 European/Indic binary hyphenation tries from static `.rodata`.

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum Lang {
    Assamese,
    Bengali,
    Croatian,
    Danish,
    Dutch,
    English,
    Estonian,
    French,
    German,
    Greek,
    Gujarati,
    Hindi,
    Italian,
    Kannada,
    Malayalam,
    Marathi,
    Norwegian,
    Oriya,
    Panjabi,
    Portuguese,
    Spanish,
    Tamil,
    Telugu,
}

impl Lang {
    pub fn from_iso(code: [u8; 2]) -> Option<Self> {
        match &code {
            b"as" => Some(Self::Assamese),
            b"bn" => Some(Self::Bengali),
            b"hr" => Some(Self::Croatian),
            b"da" => Some(Self::Danish),
            b"nl" => Some(Self::Dutch),
            b"en" => Some(Self::English),
            b"et" => Some(Self::Estonian),
            b"fr" => Some(Self::French),
            b"de" => Some(Self::German),
            b"el" => Some(Self::Greek),
            b"gu" => Some(Self::Gujarati),
            b"hi" => Some(Self::Hindi),
            b"it" => Some(Self::Italian),
            b"kn" => Some(Self::Kannada),
            b"ml" => Some(Self::Malayalam),
            b"mr" => Some(Self::Marathi),
            b"nb" | b"nn" | b"no" => Some(Self::Norwegian),
            b"or" => Some(Self::Oriya),
            b"pa" => Some(Self::Panjabi),
            b"pt" => Some(Self::Portuguese),
            b"es" => Some(Self::Spanish),
            b"ta" => Some(Self::Tamil),
            b"te" => Some(Self::Telugu),
            _ => None,
        }
    }
}

pub fn hyphenate_bounded<'a>(
    word: &'a str,
    _lang: Lang,
    _left_min: usize,
    _right_min: usize,
) -> impl Iterator<Item = &'a str> {
    core::iter::once(word)
}
