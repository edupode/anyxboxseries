//! The game's image in this process: whatever loaded it (VIctory, larp or another runtime), it is the allocation
//! whose bytes at a known place are the game's.

use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEMORY_BASIC_INFORMATION, VirtualQuery};

/// The base and size of the first allocation `check(base)` accepts.
pub fn find_title(check: impl Fn(usize) -> bool) -> Option<(usize, usize)> {
    let mut at = 0x1_0000usize;
    let mut bases: Vec<usize> = Vec::new();
    // Every allocation's first committed region.
    loop {
        // SAFETY: a plain struct, filled by the call.
        let mut m: MEMORY_BASIC_INFORMATION = unsafe { std::mem::zeroed() };
        // SAFETY: a query of our own address space, room for the answer.
        if unsafe { VirtualQuery(at as *const _, &mut m, std::mem::size_of::<MEMORY_BASIC_INFORMATION>()) } == 0 {
            break;
        }
        let alloc = m.AllocationBase as usize;
        if m.State == MEM_COMMIT && alloc == m.BaseAddress as usize && alloc != 0 {
            bases.push(alloc);
        }
        let next = (m.BaseAddress as usize).saturating_add(m.RegionSize);
        if next <= at || next >= 0x7FFF_FFFF_0000 {
            break;
        }
        at = next;
    }
    let base = bases.into_iter().find(|&b| check(b))?;
    Some((base, allocation_size(base)))
}

/// The bytes of the allocation at `base`, all its regions together.
pub fn allocation_size(base: usize) -> usize {
    let mut at = base;
    loop {
        // SAFETY: as in `find_title`.
        let mut m: MEMORY_BASIC_INFORMATION = unsafe { std::mem::zeroed() };
        // SAFETY: as in `find_title`.
        if unsafe { VirtualQuery(at as *const _, &mut m, std::mem::size_of::<MEMORY_BASIC_INFORMATION>()) } == 0
            || m.AllocationBase as usize != base
        {
            break;
        }
        at = (m.BaseAddress as usize).saturating_add(m.RegionSize);
    }
    at - base
}
