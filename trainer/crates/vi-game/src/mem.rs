//! Our own memory, read and written without faulting: a page that is not there makes the call fail.

use std::ffi::c_void;

use windows_sys::Win32::System::Diagnostics::Debug::{ReadProcessMemory, WriteProcessMemory};
use windows_sys::Win32::System::Threading::GetCurrentProcess;

/// Reads `out.len()` bytes at `at`; false when any of them cannot be read.
pub fn read(at: usize, out: &mut [u8]) -> bool {
    let mut n = 0;
    // SAFETY: our own process; the call checks the pages and fails instead of faulting.
    unsafe { ReadProcessMemory(GetCurrentProcess(), at as *const c_void, out.as_mut_ptr().cast(), out.len(), &mut n) != 0 && n == out.len() }
}

/// Writes `data` at `at`; false when it could not.
pub fn write(at: usize, data: &[u8]) -> bool {
    let mut n = 0;
    // SAFETY: as in `read`.
    unsafe { WriteProcessMemory(GetCurrentProcess(), at as *const c_void, data.as_ptr().cast(), data.len(), &mut n) != 0 && n == data.len() }
}

pub fn rd_u64(at: usize) -> Option<u64> {
    let mut b = [0u8; 8];
    read(at, &mut b).then(|| u64::from_le_bytes(b))
}

pub fn rd_u32(at: usize) -> Option<u32> {
    let mut b = [0u8; 4];
    read(at, &mut b).then(|| u32::from_le_bytes(b))
}

pub fn rd_f32(at: usize) -> Option<f32> {
    rd_u32(at).map(f32::from_bits)
}

/// `len` bytes at `at`, if they can all be read.
pub fn rd_bytes(at: usize, len: usize) -> Option<Vec<u8>> {
    let mut b = vec![0u8; len];
    read(at, &mut b).then_some(b)
}
