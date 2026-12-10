//! Keys for mods: a key named in a mod's ini (`laser_key = X`), whether it is held while the game's window is in
//! front, and a press seen once. Read from the keyboard itself, so a mod does not depend on the game's input names.

use windows_sys::Win32::System::Threading::GetCurrentProcessId;
use windows_sys::Win32::UI::Input::KeyboardAndMouse::GetAsyncKeyState;
use windows_sys::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, GetWindowThreadProcessId};

/// The virtual-key code of a key name: a letter or digit, F1 to F12, NUMPAD0 to NUMPAD9, SPACE, SHIFT, CTRL, ALT,
/// TAB, ENTER, MOUSE1 to MOUSE5. Case and spaces around do not matter.
pub fn vk_from_name(name: &str) -> Option<u16> {
    let n = name.trim().to_ascii_uppercase();
    let b = n.as_bytes();
    if b.len() == 1 && (b[0].is_ascii_uppercase() || b[0].is_ascii_digit()) {
        return Some(u16::from(b[0]));
    }
    if let Some(f) = n.strip_prefix('F').and_then(|d| d.parse::<u16>().ok()) {
        return (1..=12).contains(&f).then(|| 0x6F + f);
    }
    if let Some(d) = n.strip_prefix("NUMPAD").and_then(|d| d.parse::<u16>().ok()) {
        return (d <= 9).then(|| 0x60 + d);
    }
    Some(match n.as_str() {
        "SPACE" => 0x20,
        "SHIFT" => 0x10,
        "CTRL" | "CONTROL" => 0x11,
        "ALT" => 0x12,
        "TAB" => 0x09,
        "ENTER" | "RETURN" => 0x0D,
        "MOUSE1" | "LBUTTON" => 0x01,
        "MOUSE2" | "RBUTTON" => 0x02,
        "MOUSE3" | "MBUTTON" => 0x04,
        "MOUSE4" | "XBUTTON1" => 0x05,
        "MOUSE5" | "XBUTTON2" => 0x06,
        _ => return None,
    })
}

/// Whether the game's own window is the one in front (keys typed elsewhere do nothing).
pub fn game_in_front() -> bool {
    let mut pid = 0u32;
    // SAFETY: plain Win32 queries with a valid out pointer.
    unsafe {
        let w = GetForegroundWindow();
        !w.is_null() && GetWindowThreadProcessId(w, &mut pid) != 0 && pid == GetCurrentProcessId()
    }
}

/// Whether `vk` is held down now, with the game in front.
pub fn held(vk: u16) -> bool {
    // SAFETY: a plain Win32 query.
    game_in_front() && unsafe { GetAsyncKeyState(i32::from(vk)) } as u16 & 0x8000 != 0
}

/// A press seen once: true on the frame the key goes down, not while it stays down.
#[derive(Default, Clone, Copy, Debug)]
pub struct Edge {
    down: bool,
}

impl Edge {
    pub fn pressed(&mut self, down_now: bool) -> bool {
        let fired = down_now && !self.down;
        self.down = down_now;
        fired
    }
}

/// The key named by `name` in the mod's ini, or `default` when it is absent or not a key name.
pub fn from_ini(ini: &crate::Ini, name: &str, default: u16) -> u16 {
    vk_from_name(ini.get_str(name, "")).unwrap_or(default)
}
