//! Natives: the game's script commands, called straight at their handler with the context the script VM passes.
//! An entity is a 16-byte script handle (two cells) and a vector two cells (x, y; z, 0) in this game.

/// A native of the 1.0.2.1 exe: its handler's offset and the 64-bit hash the handler holds.
#[derive(Clone, Copy, Debug)]
pub struct Native {
    pub name: &'static str,
    pub rva: u32,
    pub hash: u64,
}

#[repr(C)]
struct CallContext {
    args: *mut u64,
    results: *mut u64,
    arg_cells: u32,
    result_cells: u32,
    /// Room for what the VM's context holds after these (zero).
    rest: [u64; 16],
}

/// Calls the handler at `base + rva` with its argument cells (no result).
pub fn call(base: usize, rva: u32, args: &mut [u64]) {
    let _ = call_ret(base, rva, args, 0);
}

/// Calls the handler at `base + rva` and returns its first result cells.
pub fn call_ret(base: usize, rva: u32, args: &mut [u64], result_cells: u32) -> [u64; 4] {
    let mut results = [0u64; 4];
    let mut ctx = CallContext { args: args.as_mut_ptr(), results: results.as_mut_ptr(), arg_cells: args.len() as u32, result_cells, rest: [0; 16] };
    // SAFETY (the caller's): the handler was checked with `handler_ok`; the context is what the VM passes.
    let f: extern "C" fn(*mut CallContext) = unsafe { std::mem::transmute(base + rva as usize) };
    f(&mut ctx);
    results
}

impl Native {
    pub fn ok(&self, base: usize) -> bool {
        handler_ok(base, self.rva, self.hash)
    }
    pub fn call(&self, base: usize, args: &mut [u64]) {
        call(base, self.rva, args)
    }
    pub fn call_ret(&self, base: usize, args: &mut [u64], cells: u32) -> [u64; 4] {
        call_ret(base, self.rva, args, cells)
    }
}

/// Whether the handler at `base + rva` is this native's: it checks its argument count early (`cmp dword
/// [rcx+0x10], 0`) and holds its hash (`mov rcx, hash`) within its first 0x100 bytes.
pub fn handler_ok(base: usize, rva: u32, hash: u64) -> bool {
    let Some(b) = crate::mem::rd_bytes(base + rva as usize, 0x100) else { return false };
    let mut held = vec![0x48, 0xB9];
    held.extend_from_slice(&hash.to_le_bytes());
    // The args check comes first, after at most a few saves (two xmm saves put it at byte 17).
    let checks = b[..32].windows(4).any(|w| w == [0x83, 0x79, 0x10, 0x00]);
    checks && b.windows(held.len()).any(|w| w == held.as_slice())
}

/// A float in a cell.
pub fn fcell(v: f32) -> u64 {
    u64::from(v.to_bits())
}

/// A vector in two cells (x, y; z, 0).
pub fn vcells(v: [f32; 3]) -> [u64; 2] {
    [u64::from(v[0].to_bits()) | u64::from(v[1].to_bits()) << 32, u64::from(v[2].to_bits())]
}
