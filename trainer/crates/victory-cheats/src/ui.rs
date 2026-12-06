//! The lines of the F8 page, as the engine's box shows them: ASCII letters, a tone each, a tone behind.

pub use victory_mod_api::{COLUMNS, ROWS, Tone};

/// A line of the box: its letters, the colour of each, and the colour behind them.
#[derive(Clone, Debug)]
pub struct Line {
    pub text: String,
    pub fg: Vec<Tone>,
    pub bg: Tone,
}

impl Line {
    pub fn new(bg: Tone) -> Line {
        Line { text: String::new(), fg: Vec::new(), bg }
    }

    pub fn plain(text: &str, fg: Tone, bg: Tone) -> Line {
        let mut line = Line::new(bg);
        line.push(text, fg);
        line
    }

    /// Adds `text` in `tone`, as much of it as fits the box (ASCII only: anything else shows as '?').
    pub fn push(&mut self, text: &str, tone: Tone) {
        for c in text.chars() {
            if self.text.len() >= COLUMNS {
                break;
            }
            self.text.push(if c.is_ascii() && !c.is_ascii_control() { c } else { '?' });
            self.fg.push(tone);
        }
    }
}

/// The box's title bar: a title on the left, a hint on the right.
pub fn title_line(left: &str, right: &str) -> Line {
    let gap = COLUMNS.saturating_sub(left.len() + right.len() + 2);
    Line::plain(&format!(" {left}{}{right} ", " ".repeat(gap)), Tone::Title, Tone::TitleBar)
}
