//! `<id>.ini`: `key = value` lines; `#` and `;` start a comment line; keys are compared without case.

#[derive(Clone, Debug, Default)]
pub struct Ini {
    pairs: Vec<(String, String)>,
}

impl Ini {
    pub fn parse(text: &str) -> Ini {
        let pairs = text
            .lines()
            .map(str::trim)
            .filter(|l| !l.is_empty() && !l.starts_with('#') && !l.starts_with(';'))
            .filter_map(|l| l.split_once('='))
            .map(|(k, v)| (k.trim().to_ascii_lowercase(), v.split_once(';').map_or(v, |(value, _)| value).trim().to_string()))
            .collect();
        Ini { pairs }
    }

    fn raw(&self, key: &str) -> Option<&str> {
        let key = key.to_ascii_lowercase();
        self.pairs.iter().rev().find(|(k, _)| *k == key).map(|(_, v)| v.as_str())
    }

    /// on/off, true/false, yes/no, 1/0; anything else gives `default`.
    pub fn get_bool(&self, key: &str, default: bool) -> bool {
        match self.raw(key).map(str::to_ascii_lowercase).as_deref() {
            Some("on" | "true" | "yes" | "1") => true,
            Some("off" | "false" | "no" | "0") => false,
            _ => default,
        }
    }

    pub fn get_f32(&self, key: &str, default: f32) -> f32 {
        self.raw(key).and_then(|v| v.parse().ok()).filter(|v: &f32| v.is_finite()).unwrap_or(default)
    }

    pub fn get_str<'a>(&'a self, key: &str, default: &'a str) -> &'a str {
        self.raw(key).unwrap_or(default)
    }
}
