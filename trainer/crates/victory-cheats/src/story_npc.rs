//! The optional Story spawner lives in the launcher's client, which owns the game's NPC creation task.
use windows_sys::Win32::System::LibraryLoader::{GetModuleHandleA, GetProcAddress};

// Keep these choices in the same order as the launcher client's model IDs.
pub const MODELS: [&str; 3] = ["NEARBY PEDESTRIAN", "MANDY", "LUCIA"];

fn invoke(action: u32, model: u32, p: [f32; 3], heading: f32) -> i32 {
    if std::env::var_os("VI_STORY_NPC").is_none_or(|v| v != "1") {
        return -1;
    }
    // SAFETY: this is an optional C export from the launcher DLL already loaded into this process.
    unsafe {
        let module = GetModuleHandleA(c"vi-online.dll".as_ptr().cast());
        if module.is_null() {
            return -1;
        }
        let Some(address) = GetProcAddress(module, c"julia_story_npc_v2".as_ptr().cast()) else {
            return -1;
        };
        let request: extern "system" fn(u32, u32, f32, f32, f32, f32) -> i32 = std::mem::transmute(address);
        request(action, model, p[0], p[1], p[2], heading)
    }
}

pub fn status(action: u32) -> &'static str {
    message(invoke(action, 0, [0.0; 3], 0.0))
}

pub fn spawn(model: u8, p: [f32; 3], heading: f32) -> &'static str {
    message(invoke(1, u32::from(model), p, heading))
}

fn message(result: i32) -> &'static str {
    match result {
        0 => "ENTER",
        1 => "WORKING...",
        2 => "NPC SPAWNED",
        3 => "NPCS REMOVED",
        -1 => "NEEDS JULIA'S STORY CLIENT",
        -2 => "PLAYER NOT READY",
        -3 => "LIMIT 8: REMOVE SPAWNED NPCS FIRST",
        -4 => "NO SAFE SPOT: TRY OPEN GROUND",
        -6 => "THAT MODEL COULD NOT LOAD",
        -7 => "GAME SCRIPT NOT RESPONDING",
        _ => "THE GAME DID NOT CREATE THE NPC",
    }
}
