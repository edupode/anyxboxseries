//! A site: a place in the game's exe (its offset from the image's start) and the bytes expected there in 1.0.2.1.
//! Code that uses a site checks it first; on another exe the bytes differ and that code stays off.

#[derive(Clone, Copy, Debug)]
pub struct Site {
    pub name: &'static str,
    pub rva: u32,
    pub bytes: &'static [u8],
}

/// Whether the image at `base` holds `s`'s bytes at `s`'s place.
pub fn matches(base: usize, s: &Site) -> bool {
    let mut b = vec![0u8; s.bytes.len()];
    crate::mem::read(base + s.rva as usize, &mut b) && b == s.bytes
}
