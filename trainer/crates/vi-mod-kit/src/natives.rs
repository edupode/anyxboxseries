//! Natives a mod calls, each checked once against the running exe: a native whose handler is not the table's is
//! never called (the mod logs it and does without it).

use std::collections::HashSet;

use vi_game::native::Native;

/// A vector a native returned in two cells (x and y in the first, z in the second).
pub fn from_cells(c: [u64; 2]) -> [f32; 3] {
    [f32::from_bits(c[0] as u32), f32::from_bits((c[0] >> 32) as u32), f32::from_bits(c[1] as u32)]
}

pub struct Checked {
    base: usize,
    good: HashSet<&'static str>,
}

impl Checked {
    /// Checks every native of `all` against the exe at `base`.
    pub fn check(base: usize, all: &[Native]) -> Checked {
        Checked { base, good: all.iter().filter(|n| n.ok(base)).map(|n| n.name).collect() }
    }

    /// Natives taken as checked by name (for tests).
    pub fn with(base: usize, names: &[&'static str]) -> Checked {
        Checked { base, good: names.iter().copied().collect() }
    }

    /// The natives of `all` that failed the check, for the log.
    pub fn missing(&self, all: &[Native]) -> Vec<&'static str> {
        all.iter().filter(|n| !self.good.contains(n.name)).map(|n| n.name).collect()
    }

    pub fn can(&self, n: &Native) -> bool {
        self.good.contains(n.name)
    }

    pub fn call(&self, n: &Native, args: &mut [u64]) {
        if self.can(n) {
            n.call(self.base, args);
        }
    }

    /// A native returning a BOOL; false when it cannot be called.
    pub fn yes(&self, n: &Native, args: &mut [u64]) -> bool {
        self.can(n) && n.call_ret(self.base, args, 1)[0] & 1 != 0
    }

    /// A native returning an int (one cell); None when it cannot be called.
    pub fn int(&self, n: &Native, args: &mut [u64]) -> Option<u64> {
        self.can(n).then(|| n.call_ret(self.base, args, 1)[0])
    }

    /// A native returning a float; 0 when it cannot be called.
    pub fn float(&self, n: &Native, args: &mut [u64]) -> f32 {
        if self.can(n) { f32::from_bits(n.call_ret(self.base, args, 1)[0] as u32) } else { 0.0 }
    }

    /// A native returning a Vector3 (two cells); None when it cannot be called.
    pub fn vec(&self, n: &Native, args: &mut [u64]) -> Option<[f32; 3]> {
        if !self.can(n) {
            return None;
        }
        let r = n.call_ret(self.base, args, 2);
        Some(from_cells([r[0], r[1]]))
    }
}
