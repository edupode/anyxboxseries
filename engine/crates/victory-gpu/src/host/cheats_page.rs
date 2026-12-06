//! The F8 page in the F1 menu's box, as the cheats mod draws it (`victory_cheats.dll`, through version 2
//! of the mod API: `crate::cheats`). The mod reads its own keys, opens and closes the page and sends its
//! lines; here they are only shown. Without the mod F8 opens nothing.

use std::sync::atomic::Ordering;

use super::{Line, TONES, Tone};

pub(super) struct Page;

impl Page {
    pub(super) fn new() -> Page {
        Page
    }

    pub(super) fn open() -> bool {
        crate::cheats::CHEATS_OPEN.load(Ordering::Relaxed)
    }

    /// Whether the mod sent new lines since the last frame (the box is drawn again).
    pub(super) fn frame(&mut self) -> bool {
        crate::cheats::take_page().is_some()
    }

    pub(super) fn rows(&self) -> Vec<Line> {
        crate::cheats::page()
            .into_iter()
            .map(|p| {
                let mut line = Line::new(tone(p.bg));
                for (c, t) in p.text.chars().zip(p.tones) {
                    let mut b = [0u8; 4];
                    line.push(c.encode_utf8(&mut b), tone(t));
                }
                line
            })
            .collect()
    }
}

fn tone(n: u8) -> Tone {
    TONES.get(n as usize).copied().unwrap_or(Tone::Label)
}
