//! Opt-in compatibility hooks for known title builds.
//!
//! LOCAL: copied from vitutu1/victory-perf crates/victory-loader/src/hooks.rs, which ported it from
//! ZigZagBoi1/ScarlettPort (`runtime/victory`, GPL-3.0-or-later).
//! Only per-build offsets and short byte signatures live here (asset policy:
//! nothing of the title itself). Every hook checks the build's hash and the
//! exact bytes it replaces, and does nothing otherwise.

use windows_sys::Win32::System::Diagnostics::Debug::FlushInstructionCache;
use windows_sys::Win32::System::Memory::{PAGE_EXECUTE_READWRITE, VirtualProtect};
use windows_sys::Win32::System::Threading::GetCurrentProcess;

/// First 16 hex digits of the BLAKE3 of the Series X 1.0.2.1 executable.
const BUILD_1_0_2_1: &str = "b99f876b74d4a77f";

/// Environment variable that turns the watchdog hook on.
pub(crate) const NO_WATCHDOG_ENV: &str = "VICTORY_NO_WATCHDOG";

/// One code patch: `rva` must hold exactly `expect` before `new` is written.
struct Patch<'a> {
    what: &'static str,
    rva: usize,
    expect: &'a [u8],
    new: &'a [u8],
}

/// The title's watchdog thread ends the process on purpose when its main
/// thread has not advanced for about 30 one-second ticks. Two places do it:
/// the handler it calls (`mov dword ptr [0], imm32`) and, when the handler
/// returns or is unset, a fallback right after the call (`mov dword ptr [0],
/// 0; int3`). Jumping over the whole block returns the loop to its normal
/// path; the first patch makes the handler harmless if something else calls it.
const WATCHDOG: &[Patch<'static>] = &[
    Patch {
        what: "watchdog: skip the call and the fallback fault",
        rva: 0x2215c27,
        // mov rax, [rip + disp32] (the handler pointer)
        expect: &[0x48, 0x8B, 0x05, 0x1A, 0x07, 0xFA, 0x04],
        // jmp +0x18 (to the loop's normal continuation), then NOPs
        new: &[0xEB, 0x18, 0x90, 0x90, 0x90, 0x90, 0x90],
    },
    Patch {
        what: "watchdog: handler's deliberate fault",
        rva: 0x23cf683,
        expect: &[0xC7, 0x04, 0x25, 0, 0, 0, 0, 0x21, 0xD4, 0x8B, 0x4D],
        // an eleven-byte NOP
        new: &[0x66, 0x66, 0x2E, 0x0F, 0x1F, 0x84, 0, 0, 0, 0, 0],
    },
];

/// The title's asserts after one of its components did not start (a manager of
/// components keyed by 4-byte ids, under one lock, with its routines at
/// +0x292d0b0..+0x292d370). Each is an `int3` that only a failed start reaches,
/// on the path that then returns from its function: everyone else's run never
/// executes these bytes. On some PCs one of them ends every start a second in:
/// - +0x1dac734, under the title's FidelityFX setup (callers +0x221c29c,
///   +0x2215eca): an RTX 4060 since 0.3.16 with every preset, an RX 6500 XT;
/// - +0x1ce6e13, after +0x292d370: an RTX 3050 laptop (4 GB) since 0.3.16;
/// - +0x1ddf97f, a flag tested after +0x3c9020: an RX 6500 XT on Belobug's engine.
///
/// Each entry: the `int3`'s offset, and the bytes from `before` bytes ahead of
/// it (its test and jump, the `int3`, the start of the epilogue), which must
/// match exactly. [`FEATURE_ASSERTS_AT`] holds their addresses while they are
/// taken as "go on without that component" (`crate::crash`);
/// `VICTORY_FEATURE_ASSERT=1` keeps the title's own stops.
const FEATURE_ASSERTS: [(usize, usize, &[u8]); 3] = [
    // test al, al; jne +1; int3; add rsp, 28h
    (0x1dac734, 4, &[0x84, 0xC0, 0x75, 0x01, 0xCC, 0x48]),
    (0x1ce6e13, 4, &[0x84, 0xC0, 0x75, 0x01, 0xCC, 0x48]),
    // cmp byte ptr [rsi], 0; jne +0xc; int3; add rsp, 0e0h
    (0x1ddf97f, 5, &[0x80, 0x3E, 0x00, 0x75, 0x0C, 0xCC, 0x48, 0x81]),
];

/// The addresses of those `int3`s in this process (0: not this build, or kept).
pub(crate) static FEATURE_ASSERTS_AT: [std::sync::atomic::AtomicUsize; 3] =
    [const { std::sync::atomic::AtomicUsize::new(0) }; 3];

/// Arms [`FEATURE_ASSERTS_AT`] for the 1.0.2.1 executable, each site whose
/// bytes are exactly the expected ones. Returns how many.
///
/// # Safety
/// As `disarm_watchdog`.
pub(crate) unsafe fn arm_feature_assert(base: usize, hash: &blake3::Hash) -> usize {
    if !hash.to_hex().starts_with(BUILD_1_0_2_1) || std::env::var_os("VICTORY_FEATURE_ASSERT").is_some_and(|v| v == "1") {
        return 0;
    }
    let mut armed = 0;
    for (i, &(rva, before, expect)) in FEATURE_ASSERTS.iter().enumerate() {
        let at = base + rva;
        // SAFETY: inside the mapped .text of this exact build.
        let bytes = unsafe { std::slice::from_raw_parts((at - before) as *const u8, expect.len()) };
        if !feature_assert_bytes(bytes, before, expect) {
            tracing::warn!(rva = format_args!("{rva:#x}"), "component start assert: the bytes are not the expected ones; the title's stop is kept");
            continue;
        }
        FEATURE_ASSERTS_AT[i].store(at, std::sync::atomic::Ordering::Relaxed);
        armed += 1;
    }
    armed
}

/// The site's bytes as expected, with the `int3` where it should be.
fn feature_assert_bytes(bytes: &[u8], before: usize, expect: &[u8]) -> bool {
    bytes == expect && expect.get(before) == Some(&0xCC)
}

/// The armed site at `address` (an `int3` that raised a breakpoint), if any.
pub(crate) fn feature_assert_at(address: usize) -> Option<usize> {
    FEATURE_ASSERTS_AT
        .iter()
        .zip(FEATURE_ASSERTS.iter())
        .find(|(at, _)| address != 0 && at.load(std::sync::atomic::Ordering::Relaxed) == address)
        .map(|(_, &(rva, ..))| rva)
}

/// Applies the watchdog patches whose bytes match. Returns how many applied.
///
/// # Safety
/// `base` is the mapped image whose original BLAKE3 is `hash`, and no title
/// code is running yet.
pub(crate) unsafe fn disarm_watchdog(base: usize, hash: &blake3::Hash) -> usize {
    if !hash.to_hex().starts_with(BUILD_1_0_2_1) {
        return 0;
    }
    WATCHDOG
        .iter()
        // SAFETY: forwarded from this function's contract.
        .filter(|p| unsafe { apply(base, p) })
        .count()
}

/// Environment variable that pins the title's internal render scale
/// (`0.2..=1.0` of the output size). Testing lever, off by default.
pub(crate) const RENDER_SCALE_ENV: &str = "VICTORY_RENDER_SCALE";
/// Environment variable that makes the title use its own temporal upscaler
/// on every console profile (Series S otherwise picks FSR).
pub(crate) const OWN_UPSCALER_ENV: &str = "VICTORY_OWN_UPSCALER";

/// A patch whose bytes are computed at load time.
struct OwnedPatch {
    what: &'static str,
    rva: usize,
    expect: Vec<u8>,
    new: Vec<u8>,
}

/// The upscaler choice: `mov eax, 6` (own upscaler) then `cmovne eax, ecx`
/// (FSR when the profile asks for it). NOPing the cmovne keeps 6.
const OWN_UPSCALER: Patch<'static> = Patch {
    what: "upscaler: always the title's own",
    rva: 0x7e9426,
    expect: &[0x0F, 0x45, 0xC1],
    new: &[0x0F, 0x1F, 0x00],
};

/// Read-only float constants of this build usable as the FSR scale:
/// value, RVA.
const FSR_SCALES: [(f32, usize); 4] = [
    (0.5, 0x5fc6edc),
    (0.4, 0x5fc6f90),
    (1.0 / 3.0, 0x615a240),
    (0.75, 0x6159b04),
];

/// The render-scale patches for `scale`, with the image at `base`:
/// - the own upscaler's minimum scale (an immediate, 2/3 by default) set to
///   `scale` and its maximum made equal to the minimum (`vmaxss` → `vmovss`),
///   so the scale is fixed;
/// - FSR's scale (a load of 2/3 on Series S) pointed at a constant equal to
///   `scale`, when this build has one, and its maximum size made the scaled
///   size (vtable slot 11 → slot 10's function).
fn render_scale_patches(base: usize, scale: f32, fsr: bool) -> Vec<OwnedPatch> {
    let mut patches = vec![
        OwnedPatch {
            what: "render scale: own upscaler minimum",
            rva: 0x28f1e7e,
            expect: vec![0xAB, 0xAA, 0x2A, 0x3F],
            new: scale.to_le_bytes().to_vec(),
        },
        OwnedPatch {
            what: "render scale: own upscaler maximum = minimum",
            rva: 0x28f1e87,
            expect: vec![0xC5, 0xFA, 0x5F, 0x86, 0x90, 0, 0, 0],
            new: vec![0xC5, 0xFA, 0x10, 0x86, 0x90, 0, 0, 0],
        },
    ];
    if !fsr {
        return patches;
    }
    match FSR_SCALES.iter().find(|(v, _)| (v - scale).abs() < 1e-3) {
        Some(&(_, constant)) => {
            // vmovss xmm0, [rip + disp32]; the next instruction is at +8.
            const LOAD: usize = 0x28ef6b2;
            let disp = (constant as i64 - (LOAD as i64 + 8)) as i32;
            let mut new = vec![0xC5, 0xFA, 0x10, 0x05];
            new.extend_from_slice(&disp.to_le_bytes());
            patches.push(OwnedPatch {
                what: "render scale: FSR scale",
                rva: LOAD,
                expect: vec![0xC5, 0xFA, 0x10, 0x05, 0xA2, 0xE2, 0x86, 0x03],
                new,
            });
            patches.push(OwnedPatch {
                what: "render scale: FSR maximum = scaled size",
                rva: 0x6300ba8,
                expect: ((base + 0x28ef6f0) as u64).to_le_bytes().to_vec(),
                new: ((base + 0x28ef680) as u64).to_le_bytes().to_vec(),
            });
        }
        None => tracing::warn!(
            scale,
            "no FSR constant for this scale (0.5, 0.4, 1/3, 0.75); FSR keeps its own (use {OWN_UPSCALER_ENV}=1)"
        ),
    }
    patches
}

/// The scale `VICTORY_RENDER_SCALE` asks for, if valid.
fn parse_scale(text: &str) -> Option<f32> {
    let v: f32 = text.trim().parse().ok()?;
    (0.2..=1.0).contains(&v).then_some(v)
}

/// Environment variable with the title's output size (`<w>x<h>`): the size is
/// written into its settings and applied (`output_size`). Unset: the title's
/// own (its settings.xml, 1920x1080 here), whatever display mode is reported.
pub(crate) const OUTPUT_ENV: &str = "VICTORY_OUTPUT";

/// The screen size setter, the screen height it keeps, and what the title
/// calls when that height changed (image offsets, 1.0.2.1).
const SET_SCREEN_SIZE: usize = 0x2478130;
const SCREEN_HEIGHT: usize = 0xa9438d0;
const HEIGHT_CHANGED: usize = 0xd8c3a0;

/// +0x22434a0 from +0x224352b: the title hands the size in its settings
/// (+0x204/+0x208 of them) to the screen size setter. From Belobug's
/// VIctory-Belobug-AMD (crates/victory-loader/src/resolution.rs), where the
/// title's own analysis is: the display mode list it matches against is its
/// own (1280x720 to 3840x2160), not the DXGI output's, which is why
/// `VICTORY_DISPLAY_MODE` alone changes nothing.
const OUTPUT_SITE: usize = 0x224352b;
const OUTPUT_BYTES: &[u8] = &[
    0x8b, 0x0d, 0x9b, 0x03, 0x70, 0x08, // mov ecx, [+0xa9438cc]
    0x8b, 0x86, 0x04, 0x02, 0x00, 0x00, // mov eax, [rsi+204h]
    0x39, 0xc1, 0x75, 0x0d, // cmp ecx, eax ; jne
    0x8b, 0x96, 0x08, 0x02, 0x00, 0x00, // mov edx, [rsi+208h]
    0xe8, 0xea, 0x4b, 0x23, 0x00, 0xeb, 0x20, // call +0x2478130 ; jmp +0x2243568
    0x8b, 0xbe, 0x08, 0x02, 0x00, 0x00, // mov edi, [rsi+208h]
    0x8b, 0x2d, 0x7c, 0x03, 0x70, 0x08, // mov ebp, [+0xa9438d0]
    0x89, 0xc1, 0x89, 0xfa, // mov ecx, eax ; mov edx, edi
    0xe8, 0xd3, 0x4b, 0x23, 0x00, // call +0x2478130
    0x39, 0xfd, 0x74, 0x07, 0xb1, 0x01, // cmp ebp, edi ; je ; mov cl, 1
    0xe8, 0x38, 0x8e, 0xb4, 0xfe, // call +0xd8c3a0
];

/// +0x247ad10, after the back buffers are made in their pool (64 MB on Series
/// X, 82 MB on Series S): `int3` unless less than 2 MB of it is left over.
/// Sized for 3840x2160; with another output size it is jumped over.
const POOL_CHECK_SITE: usize = 0x247af25;
const POOL_CHECK_BYTES: &[u8] = &[0x48, 0x3d, 0xff, 0xff, 0x1f, 0x00, 0x76, 0x01, 0xcc]; // cmp rax, 1FFFFFh ; jbe +1 ; int3

/// +0x247ad45, before the back buffers are made: the size of the pool they are
/// made in, 82 MB or 64 MB by console, picked by a `cmovne`. Both
/// are sized for 1920x1080; above it the pool runs out and its allocator
/// (+0x56a2a60) stops at its `int3` (+0x56a2afd). Both sizes are grown by
/// the output's pixels over 1920x1080's.
const POOL_SIZE_SITE: usize = 0x247ad45;
const POOL_SIZE_BYTES: &[u8] = &[0xb8, 0x00, 0x00, 0x20, 0x05, 0xb9, 0x00, 0x00, 0x00, 0x04]; // mov eax, 5200000h ; mov ecx, 4000000h

/// [`POOL_SIZE_BYTES`] for `width` x `height`: each size times the output's
/// pixels over 1920x1080's (never less), in whole MB.
fn pool_size_code(width: u32, height: u32) -> Vec<u8> {
    let grow = |mb: u64| -> u32 {
        let pixels = u64::from(width) * u64::from(height);
        let bytes = (mb << 20).max((mb << 20) * pixels / (1920 * 1080));
        u32::try_from(bytes.div_ceil(1 << 20) << 20).unwrap_or(u32::MAX & !0xfffff)
    };
    let mut c = vec![0xb8];
    c.extend(grow(82).to_le_bytes());
    c.push(0xb9);
    c.extend(grow(64).to_le_bytes());
    c
}

/// `rel32` from the end of an instruction at image offset `next` to `to`.
fn rel32(to: usize, next: usize) -> [u8; 4] {
    ((to as i64 - next as i64) as i32).to_le_bytes()
}

/// What goes at [`OUTPUT_SITE`] for `width` x `height` (as long as the bytes
/// it replaces): the size written into the settings, then the title's own
/// path (screen size set, the height-changed call if it changed).
fn output_code(width: u32, height: u32) -> Vec<u8> {
    let at = OUTPUT_SITE;
    let mut c = Vec::with_capacity(OUTPUT_BYTES.len());
    c.push(0xb8); // mov eax, width
    c.extend(width.to_le_bytes());
    c.extend([0x89, 0x86, 0x04, 0x02, 0x00, 0x00]); // mov [rsi+204h], eax
    c.push(0xbf); // mov edi, height
    c.extend(height.to_le_bytes());
    c.extend([0x89, 0xbe, 0x08, 0x02, 0x00, 0x00]); // mov [rsi+208h], edi
    c.extend([0x8b, 0x2d]); // mov ebp, [screen height]
    c.extend(rel32(SCREEN_HEIGHT, at + c.len() + 4));
    c.extend([0x89, 0xc1, 0x89, 0xfa]); // mov ecx, eax ; mov edx, edi
    c.push(0xe8); // call the setter
    c.extend(rel32(SET_SCREEN_SIZE, at + c.len() + 4));
    let end = OUTPUT_BYTES.len();
    c.extend([0x39, 0xfd, 0x74, (end - (c.len() + 4)) as u8]); // cmp ebp, edi ; je end
    c.extend([0xb1, 0x01, 0xe8]); // mov cl, 1 ; call
    c.extend(rel32(HEIGHT_CHANGED, at + c.len() + 4));
    c.extend([0xeb, (end - (c.len() + 2)) as u8]); // jmp end
    c.resize(end, 0xcc);
    c
}

/// `VICTORY_OUTPUT=<w>x<h>` (640x360 to 7680x4320, 16:9 or not), or `None`.
fn parse_output(spec: &str) -> Option<(u32, u32)> {
    let (w, h) = spec.trim().split_once(['x', 'X'])?;
    let size: (u32, u32) = (w.trim().parse().ok()?, h.trim().parse().ok()?);
    ((640..=7680).contains(&size.0) && (360..=4320).contains(&size.1)).then_some(size)
}

/// The title's output size (`VICTORY_OUTPUT`): its settings' size replaced
/// and applied, the back buffer pool grown for it and its left-over check
/// jumped over. Each
/// place compared with the 1.0.2.1 bytes first. Returns how many were
/// changed.
///
/// # Safety
/// `base` is the mapped executable; no title code has run.
pub(crate) unsafe fn output_size(base: usize, hash: &blake3::Hash) -> usize {
    let Some(spec) = std::env::var(OUTPUT_ENV).ok() else { return 0 };
    if !hash.to_hex().starts_with(BUILD_1_0_2_1) {
        return 0;
    }
    let Some((width, height)) = parse_output(&spec) else {
        tracing::warn!(spec, "VICTORY_OUTPUT: expected <width>x<height>, 640x360 to 7680x4320; the title's own size is kept");
        return 0;
    };
    let code = output_code(width, height);
    let pool_size = pool_size_code(width, height);
    let mut pool = POOL_CHECK_BYTES[..8].to_vec();
    pool[6] = 0xeb; // jmp +1 in place of jbe +1
    let mut applied = 0;
    for p in [
        Patch { what: "output size: the settings' size replaced and applied", rva: OUTPUT_SITE, expect: OUTPUT_BYTES, new: &code },
        Patch { what: "output size: the back buffer pool's left-over check jumped over", rva: POOL_CHECK_SITE, expect: &POOL_CHECK_BYTES[..8], new: &pool },
        Patch { what: "output size: the back buffer pool grown for it", rva: POOL_SIZE_SITE, expect: POOL_SIZE_BYTES, new: &pool_size },
    ] {
        // SAFETY: forwarded from this function's contract.
        applied += usize::from(unsafe { apply(base, &p) });
    }
    tracing::warn!(width, height, applied, "the title's output size (VICTORY_OUTPUT)");
    // What the title's screen size is in play: read from its own variables 90 s in and every minute after,
    // three times, so a log says whether the size took.
    let screen = base + SCREEN_HEIGHT - 4;
    let _ = std::thread::Builder::new().name("victory-output-check".into()).spawn(move || {
        for wait in [90u64, 60, 60] {
            std::thread::sleep(std::time::Duration::from_secs(wait));
            // SAFETY: two u32 of the mapped image's data section, read whole.
            let (w, h) = unsafe { (std::ptr::read_volatile(screen as *const u32), std::ptr::read_volatile((screen + 4) as *const u32)) };
            tracing::warn!(width = w, height = h, asked_width = width, asked_height = height, "the title's screen size now");
        }
    });
    applied
}

/// Applies the resolution levers asked for in the environment
/// ([`RENDER_SCALE_ENV`], [`OWN_UPSCALER_ENV`]). Returns how many applied.
///
/// # Safety
/// As `disarm_watchdog`.
pub(crate) unsafe fn resolution_levers(base: usize, hash: &blake3::Hash) -> usize {
    let scale = std::env::var(RENDER_SCALE_ENV).ok();
    let own = std::env::var_os(OWN_UPSCALER_ENV).is_some_and(|v| v != "0");
    if scale.is_none() && !own {
        return 0;
    }
    // Every image the loader maps comes here (the title's DLLs too); only
    // the 1.0.2.1 executable has the patched places.
    if !hash.to_hex().starts_with(BUILD_1_0_2_1) {
        tracing::debug!("resolution levers: not the 1.0.2.1 executable; nothing patched");
        return 0;
    }
    let mut applied = 0;
    if own {
        // SAFETY: forwarded from this function's contract.
        applied += usize::from(unsafe { apply(base, &OWN_UPSCALER) });
    }
    if let Some(text) = scale {
        match parse_scale(&text) {
            Some(scale) => {
                // With the own upscaler forced, FSR is left as it is.
                for p in render_scale_patches(base, scale, !own) {
                    let p = Patch {
                        what: p.what,
                        rva: p.rva,
                        expect: &p.expect,
                        new: &p.new,
                    };
                    // SAFETY: forwarded from this function's contract.
                    applied += usize::from(unsafe { apply(base, &p) });
                }
            }
            None => tracing::warn!(text, "{RENDER_SCALE_ENV} wants a number in 0.2..=1.0"),
        }
    }
    applied
}

/// # Safety
/// See `disarm_watchdog`.
unsafe fn apply(base: usize, p: &Patch<'_>) -> bool {
    let at = (base + p.rva) as *mut u8;
    // SAFETY: the offset is inside the mapped .text of this exact build.
    let now = unsafe { std::slice::from_raw_parts(at, p.expect.len()) };
    if now != p.expect || p.new.len() != p.expect.len() {
        tracing::warn!(what = p.what, "hook skipped: the bytes are not the expected ones");
        return false;
    }
    let mut old = 0;
    // SAFETY: changing the protection of those bytes only, restored below.
    if unsafe { VirtualProtect(at as _, p.new.len(), PAGE_EXECUTE_READWRITE, &mut old) } == 0 {
        return false;
    }
    // SAFETY: writable now; the bytes are the ones checked above.
    unsafe {
        std::ptr::copy_nonoverlapping(p.new.as_ptr(), at, p.new.len());
        VirtualProtect(at as _, p.new.len(), old, &mut old);
        FlushInstructionCache(GetCurrentProcess(), at as _, p.new.len());
    }
    tracing::info!(what = p.what, "hook applied");
    true
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn scales_outside_the_floor_are_refused() {
        assert_eq!(parse_scale("0.5"), Some(0.5));
        assert_eq!(parse_scale(" 1 "), Some(1.0));
        assert_eq!(parse_scale("0.1"), None);
        assert_eq!(parse_scale("1.5"), None);
        assert_eq!(parse_scale("half"), None);
    }

    #[test]
    fn half_scale_patches_both_upscalers() {
        let base = 0x7ff0_0000_0000;
        let p = render_scale_patches(base, 0.5, true);
        assert_eq!(p.len(), 4);
        assert_eq!(p[0].new, 0.5f32.to_le_bytes());
        // The FSR load now reads 0.5 at 0x5fc6edc: disp from the next instruction.
        assert_eq!(p[2].new, [0xC5, 0xFA, 0x10, 0x05, 0x22, 0x78, 0x6D, 0x03]);
        assert_eq!(p[3].new, ((base + 0x28ef680) as u64).to_le_bytes());
        assert!(p.iter().all(|p| p.new.len() == p.expect.len()));
    }

    #[test]
    fn the_component_assert_is_recognised_only_as_it_is() {
        // From the 1.0.2.1 executable at +0x1dac730: test al,al; jne +1; int3; add rsp,28h.
        let (_, before, expect) = FEATURE_ASSERTS[0];
        assert!(feature_assert_bytes(&[0x84, 0xC0, 0x75, 0x01, 0xCC, 0x48], before, expect));
        assert!(!feature_assert_bytes(&[0x84, 0xC0, 0x75, 0x01, 0x90, 0x48], before, expect));
        assert!(!feature_assert_bytes(&[0x84, 0xC0, 0x74, 0x01, 0xCC, 0x48], before, expect));
        // Every entry has its int3 where it says.
        for (rva, before, expect) in FEATURE_ASSERTS {
            assert_eq!(expect[before], 0xCC, "{rva:#x}");
        }
        // Not armed: no address is taken for one.
        assert_eq!(feature_assert_at(0x1234), None);
        assert_eq!(feature_assert_at(0), None);
    }

    #[test]
    fn odd_scales_patch_only_the_own_upscaler() {
        assert_eq!(render_scale_patches(0, 0.6, true).len(), 2);
        assert_eq!(render_scale_patches(0, 0.5, false).len(), 2);
    }
}


#[cfg(test)]
mod output_pool_tests {
    use super::*;

    #[test]
    fn pool_size_grows_with_the_output() {
        assert_eq!(pool_size_code(1920, 1080), POOL_SIZE_BYTES.to_vec());
        assert_eq!(pool_size_code(1280, 720), POOL_SIZE_BYTES.to_vec());
        let c = pool_size_code(3840, 2160);
        assert_eq!(c.len(), POOL_SIZE_BYTES.len());
        assert_eq!(u32::from_le_bytes(c[1..5].try_into().unwrap()), 4 * 0x5200000);
        assert_eq!(u32::from_le_bytes(c[6..10].try_into().unwrap()), 4 * 0x4000000);
        let c = pool_size_code(7680, 4320);
        assert_eq!(u32::from_le_bytes(c[1..5].try_into().unwrap()), 16 * 0x5200000);
    }
}
