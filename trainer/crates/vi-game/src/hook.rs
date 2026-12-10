//! Hooks: a jump over a function's first bytes to a stub that calls ours, then runs them. Moved from the trainer.

/// Machine code of the stub: saves the volatile registers, calls `hook`, restores them, runs the
/// `original` bytes and jumps to `back`. Entered with `rsp` = 8 mod 16 (a function's entry); the
/// seven pushes leave it at 0 mod 16 for the call.
pub fn stub_code(hook: usize, original: &[u8], back: usize) -> Vec<u8> {
    let mut c = vec![
        0x51, // push rcx
        0x52, // push rdx
        0x41, 0x50, // push r8
        0x41, 0x51, // push r9
        0x41, 0x52, // push r10
        0x41, 0x53, // push r11
        0x50, // push rax
        0x48, 0x83, 0xEC, 0x20, // sub rsp, 0x20 (the callee's home space)
        0x48, 0xB8, // mov rax, imm64
    ];
    c.extend_from_slice(&(hook as u64).to_le_bytes());
    c.extend_from_slice(&[
        0xFF, 0xD0, // call rax
        0x48, 0x83, 0xC4, 0x20, // add rsp, 0x20
        0x58, // pop rax
        0x41, 0x5B, // pop r11
        0x41, 0x5A, // pop r10
        0x41, 0x59, // pop r9
        0x41, 0x58, // pop r8
        0x5A, // pop rdx
        0x59, // pop rcx
    ]);
    c.extend_from_slice(original);
    c.extend_from_slice(&[0xFF, 0x25, 0, 0, 0, 0]); // jmp [rip+0]
    c.extend_from_slice(&(back as u64).to_le_bytes());
    c
}

/// Executable memory within a 32-bit jump of `near`.
pub fn alloc_near(near: usize, size: usize) -> Option<usize> {
    use windows_sys::Win32::System::Memory::{MEM_COMMIT, MEM_RELEASE, MEM_RESERVE, PAGE_EXECUTE_READWRITE, VirtualAlloc, VirtualFree};
    const STEP: usize = 0x1_0000;
    for i in 1..0x6000usize {
        for at in [near.checked_sub(i * STEP), near.checked_add(i * STEP)].into_iter().flatten() {
            let at = at & !(STEP - 1);
            // SAFETY: asks for fresh pages at a hint; fails if the range is taken.
            let p = unsafe { VirtualAlloc(at as *const _, size, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE) } as usize;
            if p == 0 {
                continue;
            }
            if p.abs_diff(near) < 0x7000_0000 {
                return Some(p);
            }
            // SAFETY: just allocated, not used.
            unsafe { VirtualFree(p as *mut _, 0, MEM_RELEASE) };
        }
    }
    None
}

/// Writes a jump to `stub` over the `len` bytes at `site` (nops after it), every other thread stopped.
///
/// # Safety
/// `site..site + len` must be whole instructions that `stub` runs in their place.
pub unsafe fn jump_to(site: usize, len: usize, stub: usize, stub_len: usize) -> Result<(), &'static str> {
    use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
    use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    let rel = (stub as i64 - (site as i64 + 5)) as i32;
    let mut jump = vec![0xE9];
    jump.extend_from_slice(&rel.to_le_bytes());
    jump.resize(len, 0x90);
    let mut old = 0;
    // SAFETY: the function's own page, made writable for the jump and set back.
    unsafe {
        if VirtualProtect(site as *const _, len, PAGE_EXECUTE_READWRITE, &mut old) == 0 {
            return Err("the function's page cannot be made writable");
        }
    }
    let written = threads_stopped(site, len, || {
        // SAFETY: the page is writable; no thread runs these bytes now.
        unsafe { std::ptr::copy_nonoverlapping(jump.as_ptr(), site as *mut u8, len) };
    });
    // SAFETY: as above.
    unsafe {
        VirtualProtect(site as *const _, len, old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), site as *const _, len);
        FlushInstructionCache(GetCurrentProcess(), stub as *const _, stub_len);
    }
    if written { Ok(()) } else { Err("a game thread kept running the bytes") }
}

/// Replaces the first `len` (5 or more, position independent) bytes at `site` with a jump to a stub that
/// calls `hook` and then runs them. Returns the stub's address.
///
/// # Safety
/// `site` must be the start of a function whose first `len` bytes are whole, position-independent
/// instructions, and no thread may be running them while they are replaced.
pub unsafe fn detour(site: usize, len: usize, hook: extern "C" fn()) -> Result<usize, &'static str> {
    use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
    use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    if len < 5 {
        return Err("fewer than 5 bytes");
    }
    let mut original = vec![0u8; len];
    if !crate::mem::read(site, &mut original) {
        return Err("the function cannot be read");
    }
    let code = stub_code(hook as usize, &original, site + len);
    let stub = alloc_near(site, 4096).ok_or("no memory within a jump of the function")?;
    // SAFETY: fresh executable pages of 4096 bytes, more than the stub.
    unsafe { std::ptr::copy_nonoverlapping(code.as_ptr(), stub as *mut u8, code.len()) };
    let rel = (stub as i64 - (site as i64 + 5)) as i32;
    let mut jump = vec![0xE9];
    jump.extend_from_slice(&rel.to_le_bytes());
    jump.resize(len, 0x90);
    let mut old = 0;
    // SAFETY: the function's own page, made writable for the jump and set back.
    unsafe {
        if VirtualProtect(site as *const _, len, PAGE_EXECUTE_READWRITE, &mut old) == 0 {
            return Err("the function's page cannot be made writable");
        }
    }
    // The title may already run (the DLL put in a running game): every other thread is stopped while the
    // jump is written, and none of them may stand in the bytes replaced.
    let written = threads_stopped(site, len, || {
        // SAFETY: the page is writable; no thread runs these bytes now.
        unsafe { std::ptr::copy_nonoverlapping(jump.as_ptr(), site as *mut u8, len) };
    });
    // SAFETY: as above.
    unsafe {
        VirtualProtect(site as *const _, len, old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), site as *const _, len);
        FlushInstructionCache(GetCurrentProcess(), stub as *const _, code.len());
    }
    if !written {
        return Err("a game thread kept running the function's first bytes");
    }
    Ok(stub)
}

/// Runs `f` with every other thread of the process stopped, at a moment when none of them is at an instruction
/// in `site..site + len`; false when that moment did not come (it is tried 200 times). Nothing is allocated
/// while the threads are stopped: one of them may hold the heap's lock.
pub fn threads_stopped(site: usize, len: usize, f: impl FnOnce()) -> bool {
    use windows_sys::Win32::Foundation::{CloseHandle, HANDLE, INVALID_HANDLE_VALUE};
    use windows_sys::Win32::System::Diagnostics::Debug::{CONTEXT, CONTEXT_CONTROL_AMD64, GetThreadContext};
    use windows_sys::Win32::System::Diagnostics::ToolHelp::{CreateToolhelp32Snapshot, TH32CS_SNAPTHREAD, THREADENTRY32, Thread32First, Thread32Next};
    use windows_sys::Win32::System::Threading::{GetCurrentThreadId, OpenThread, ResumeThread, SuspendThread, THREAD_GET_CONTEXT, THREAD_SUSPEND_RESUME};
    // SAFETY: a plain query.
    let me = unsafe { GetCurrentThreadId() };
    let mut f = Some(f);
    for _ in 0..200 {
        // The threads, listed and opened before any is stopped.
        let mut handles: Vec<HANDLE> = Vec::with_capacity(512);
        // SAFETY: a snapshot of the system's threads, walked with a sized entry and closed; ours are opened.
        unsafe {
            let snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if snap == INVALID_HANDLE_VALUE {
                return false;
            }
            let mut e: THREADENTRY32 = std::mem::zeroed();
            e.dwSize = std::mem::size_of::<THREADENTRY32>() as u32;
            let mut more = Thread32First(snap, &mut e) != 0;
            while more {
                if e.th32OwnerProcessID == std::process::id() && e.th32ThreadID != me {
                    let h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT, 0, e.th32ThreadID);
                    if !h.is_null() {
                        handles.push(h);
                    }
                }
                more = Thread32Next(snap, &mut e) != 0;
            }
            CloseHandle(snap);
        }
        let mut stopped: Vec<bool> = vec![false; handles.len()];
        let mut clear = true;
        // SAFETY: threads of our own process, stopped and let go again; contexts on the stack.
        unsafe {
            for (i, &h) in handles.iter().enumerate() {
                if SuspendThread(h) != u32::MAX {
                    stopped[i] = true;
                    let mut c: CONTEXT = std::mem::zeroed();
                    c.ContextFlags = CONTEXT_CONTROL_AMD64;
                    if GetThreadContext(h, &mut c) != 0 && (site..site + len).contains(&(c.Rip as usize)) {
                        clear = false;
                    }
                }
            }
            if clear && let Some(f) = f.take() {
                f();
            }
            for (&h, _) in handles.iter().zip(&stopped).filter(|(_, s)| **s) {
                ResumeThread(h);
            }
            for &h in &handles {
                CloseHandle(h);
            }
        }
        if clear {
            return true;
        }
        std::thread::sleep(std::time::Duration::from_millis(2));
    }
    false
}
