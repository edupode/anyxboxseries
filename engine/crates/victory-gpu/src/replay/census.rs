//! `VICTORY_CARD_CENSUS=1` (diagnostics): what was asked of the card's memory and is alive, by kind.
//!
//! The system's count of what we use is far above the sum of what our own
//! lines name (4,120 MB against 2,670 on a 4 GB budget, 2026-12-04). Every
//! committed resource, heap, descriptor heap and query heap made through the
//! device, by whoever made it (the frame generation's and DLSS's too), is
//! counted here from when it is made until the runtime destroys it. What is
//! left of the system's count is the driver's own: pipelines, command memory.

use std::collections::BTreeMap;
use std::ffi::c_void;
use std::fmt::Write;
use std::sync::Mutex;
use std::sync::atomic::{AtomicU32, AtomicU64, Ordering};

use windows::Win32::Graphics::Direct3D12::*;
use windows::core::{GUID, HRESULT, IUnknown, Interface};

use super::hook::{self, method, orig};

/// Sets a method of a table to a function of its type.
macro_rules! set {
    ($t:ident, $vtbl:ident . $name:ident = $f:expr) => {{
        let _ = |v: &mut $vtbl| v.$name = $f;
        $t[method!($vtbl.$name)] = $f as *const () as usize;
    }};
}

type Ptr = *mut c_void;
type Out = *mut *mut c_void;
/// Kind and bytes of one thing (a size class, for the many small ones).
type Key = (&'static str, u64);

static ALIVE: Mutex<BTreeMap<Key, (u64, u64)>> = Mutex::new(BTreeMap::new());
static PIPELINES: AtomicU64 = AtomicU64::new(0);

fn on() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("VICTORY_CARD_CENSUS").is_some_and(|v| v == "1"))
}

/// The next power of two of 64 KiB and more: the classes of the lines.
fn class(bytes: u64) -> u64 {
    bytes.max(1 << 16).next_power_of_two()
}

fn count(key: Key, bytes: u64, made: bool) {
    let mut alive = ALIVE.lock().unwrap_or_else(|e| e.into_inner());
    let e = alive.entry(key).or_default();
    if made {
        *e = (e.0 + 1, e.1 + bytes);
    } else {
        *e = (e.0.saturating_sub(1), e.1.saturating_sub(bytes));
    }
}

#[repr(C)]
struct Notice {
    methods: &'static [*const (); 3],
    references: AtomicU32,
    key: Key,
    bytes: u64,
}

struct Methods([*const (); 3]);
// SAFETY: function addresses only.
unsafe impl Sync for Methods {}
static NOTICE: Methods = Methods([ask as *const (), add_ref as *const (), release as *const ()]);

unsafe extern "system" fn ask(this: Ptr, iid: *const GUID, out: Out) -> HRESULT {
    // SAFETY: COM's arguments.
    unsafe {
        if out.is_null() {
            return HRESULT(0x8000_4003_u32 as i32);
        }
        if iid.as_ref().is_some_and(|iid| *iid == IUnknown::IID) {
            add_ref(this);
            *out = this;
            return HRESULT(0);
        }
        *out = std::ptr::null_mut();
    }
    HRESULT(0x8000_4002_u32 as i32)
}

unsafe extern "system" fn add_ref(this: Ptr) -> u32 {
    // SAFETY: one of ours, alive while a reference to it is.
    unsafe { (*this.cast::<Notice>()).references.fetch_add(1, Ordering::Relaxed) + 1 }
}

unsafe extern "system" fn release(this: Ptr) -> u32 {
    // SAFETY: as above; the last reference frees the box it was made as.
    unsafe {
        let left = (*this.cast::<Notice>()).references.fetch_sub(1, Ordering::AcqRel) - 1;
        if left == 0 {
            let gone = Box::from_raw(this.cast::<Notice>());
            count(gone.key, gone.bytes, false);
        }
        left
    }
}

/// `*out` was made if `hr` says so: counted until it is destroyed.
///
/// # Safety
/// The arguments and the answer of a creating method.
unsafe fn made(hr: HRESULT, out: Out, kind: &'static str, bytes: u64) {
    const KEY: GUID = GUID::from_u128(0x71c3b0de_4a52_4f0e_9d37_2f6a1be8c045);
    // SAFETY: the caller's.
    unsafe {
        if hr.is_err() || out.is_null() || (*out).is_null() {
            return;
        }
        let Some(object) = IUnknown::from_raw_borrowed(&*out).and_then(|o| o.cast::<ID3D12Object>().ok()) else {
            return;
        };
        let key = (kind, class(bytes));
        count(key, bytes, true);
        let notice = Box::into_raw(Box::new(Notice { methods: &NOTICE.0, references: AtomicU32::new(1), key, bytes }));
        let notice = IUnknown::from_raw(notice.cast());
        // Not taken: our reference goes at the end and takes the entry with it.
        let _ = object.SetPrivateDataInterface(&KEY, &notice);
    }
}

/// Whether a heap of `props` lies in the card's memory, as a word.
fn place(props: &D3D12_HEAP_PROPERTIES) -> u8 {
    match (props.Type.0, props.MemoryPoolPreference.0) {
        (1, _) | (4, 2) => 0, // default, or custom in the card's pool
        (5, _) => 1,          // the card's memory the CPU writes (ReBAR)
        _ => 2,               // the PC's
    }
}

fn of_resource(place: u8, d: &D3D12_RESOURCE_DESC) -> &'static str {
    let buffer = d.Dimension == D3D12_RESOURCE_DIMENSION_BUFFER;
    let target = d.Flags.0 & 3 != 0;
    let write = d.Flags.0 & 4 != 0;
    match (place, buffer, target, write) {
        (0, true, _, true) => "card: buffers with unordered access",
        (0, true, _, false) => "card: buffers",
        (0, false, true, _) => "card: render targets and depth of their own",
        (0, false, false, true) => "card: textures with unordered access of their own",
        (0, false, false, false) => "card: textures of their own",
        (1, ..) => "card through ReBAR: resources",
        _ => "PC: resources",
    }
}

#[allow(clippy::too_many_arguments)]
unsafe extern "system" fn committed(
    this: Ptr,
    props: *const D3D12_HEAP_PROPERTIES,
    flags: D3D12_HEAP_FLAGS,
    desc: *const D3D12_RESOURCE_DESC,
    state: D3D12_RESOURCE_STATES,
    clear: *const D3D12_CLEAR_VALUE,
    iid: *const GUID,
    out: Out,
) -> HRESULT {
    // SAFETY: the caller's arguments, given on to the device's own method.
    unsafe {
        let hr = (orig::<ID3D12Device_Vtbl>(this).CreateCommittedResource)(this, props, flags, desc, state, clear, iid, out);
        if hr.is_ok() && !out.is_null() && !(*out).is_null() {
            let d = &*desc;
            let bytes = if d.Dimension == D3D12_RESOURCE_DIMENSION_BUFFER {
                d.Width.next_multiple_of(1 << 16)
            } else {
                ID3D12Device::from_raw_borrowed(&this).map_or(0, |device| device.GetResourceAllocationInfo(0, &[*d]).SizeInBytes)
            };
            made(hr, out, of_resource(place(&*props), d), if bytes == u64::MAX { 0 } else { bytes });
        }
        hr
    }
}

unsafe extern "system" fn heap(this: Ptr, desc: *const D3D12_HEAP_DESC, iid: *const GUID, out: Out) -> HRESULT {
    // SAFETY: as above.
    unsafe {
        let hr = (orig::<ID3D12Device_Vtbl>(this).CreateHeap)(this, desc, iid, out);
        let d = &*desc;
        let kind = match place(&d.Properties) {
            0 => "card: heaps (blocks)",
            1 => "card through ReBAR: heaps",
            _ => "PC: heaps",
        };
        made(hr, out, kind, d.SizeInBytes);
        hr
    }
}

unsafe extern "system" fn descriptors(this: Ptr, desc: *const D3D12_DESCRIPTOR_HEAP_DESC, iid: *const GUID, out: Out) -> HRESULT {
    // SAFETY: as above.
    unsafe {
        let hr = (orig::<ID3D12Device_Vtbl>(this).CreateDescriptorHeap)(this, desc, iid, out);
        let d = &*desc;
        let step = ID3D12Device::from_raw_borrowed(&this).map_or(32, |device| device.GetDescriptorHandleIncrementSize(d.Type));
        let seen = d.Flags.0 & D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE.0 != 0;
        made(hr, out, if seen { "descriptor heaps shaders see" } else { "descriptor heaps" }, u64::from(d.NumDescriptors) * u64::from(step));
        hr
    }
}

unsafe extern "system" fn graphics(this: Ptr, desc: *const D3D12_GRAPHICS_PIPELINE_STATE_DESC, iid: *const GUID, out: Out) -> HRESULT {
    PIPELINES.fetch_add(1, Ordering::Relaxed);
    // SAFETY: as above.
    unsafe { (orig::<ID3D12Device_Vtbl>(this).CreateGraphicsPipelineState)(this, desc, iid, out) }
}

unsafe extern "system" fn compute(this: Ptr, desc: *const D3D12_COMPUTE_PIPELINE_STATE_DESC, iid: *const GUID, out: Out) -> HRESULT {
    PIPELINES.fetch_add(1, Ordering::Relaxed);
    // SAFETY: as above.
    unsafe { (orig::<ID3D12Device_Vtbl>(this).CreateComputePipelineState)(this, desc, iid, out) }
}

unsafe extern "system" fn stream(this: Ptr, desc: *const D3D12_PIPELINE_STATE_STREAM_DESC, iid: *const GUID, out: Out) -> HRESULT {
    PIPELINES.fetch_add(1, Ordering::Relaxed);
    // SAFETY: as above.
    unsafe { (orig::<ID3D12Device2_Vtbl>(this).CreatePipelineState)(this, desc, iid, out) }
}

/// Pipelines the pipeline library had.
static LOADED: AtomicU64 = AtomicU64::new(0);

unsafe extern "system" fn library(this: Ptr, blob: *const c_void, len: usize, iid: *const GUID, out: Out) -> HRESULT {
    // SAFETY: as above; the library is new, so nobody else uses it yet.
    unsafe {
        let hr = (orig::<ID3D12Device1_Vtbl>(this).CreatePipelineLibrary)(this, blob, len, iid, out);
        if hr.is_ok() && !out.is_null() && !(*out).is_null() {
            hook::install(*out, std::ptr::null(), |t| {
                set!(t, ID3D12PipelineLibrary_Vtbl.LoadGraphicsPipeline = load_graphics);
                set!(t, ID3D12PipelineLibrary_Vtbl.LoadComputePipeline = load_compute);
                set!(t, ID3D12PipelineLibrary1_Vtbl.LoadPipeline = load_stream);
            });
        }
        hr
    }
}

unsafe extern "system" fn load_graphics(
    this: Ptr,
    name: windows::core::PCWSTR,
    desc: *const D3D12_GRAPHICS_PIPELINE_STATE_DESC,
    iid: *const GUID,
    out: Out,
) -> HRESULT {
    // SAFETY: as above.
    let hr = unsafe { (orig::<ID3D12PipelineLibrary_Vtbl>(this).LoadGraphicsPipeline)(this, name, desc, iid, out) };
    LOADED.fetch_add(u64::from(hr.is_ok()), Ordering::Relaxed);
    hr
}

unsafe extern "system" fn load_compute(
    this: Ptr,
    name: windows::core::PCWSTR,
    desc: *const D3D12_COMPUTE_PIPELINE_STATE_DESC,
    iid: *const GUID,
    out: Out,
) -> HRESULT {
    // SAFETY: as above.
    let hr = unsafe { (orig::<ID3D12PipelineLibrary_Vtbl>(this).LoadComputePipeline)(this, name, desc, iid, out) };
    LOADED.fetch_add(u64::from(hr.is_ok()), Ordering::Relaxed);
    hr
}

unsafe extern "system" fn load_stream(
    this: Ptr,
    name: windows::core::PCWSTR,
    desc: *const D3D12_PIPELINE_STATE_STREAM_DESC,
    iid: *const GUID,
    out: Out,
) -> HRESULT {
    // SAFETY: as above.
    let hr = unsafe { (orig::<ID3D12PipelineLibrary1_Vtbl>(this).LoadPipeline)(this, name, desc, iid, out) };
    LOADED.fetch_add(u64::from(hr.is_ok()), Ordering::Relaxed);
    hr
}

/// `VICTORY_CARD_CENSUS_MS=n`: a line every `n` ms of the driver's part and what may move it.
fn sample() {
    let Some(ms) = std::env::var("VICTORY_CARD_CENSUS_MS").ok().and_then(|v| v.parse::<u64>().ok()).filter(|&n| n > 0) else {
        return;
    };
    let _ = std::thread::Builder::new().name("victory-card-census".into()).spawn(move || {
        loop {
            std::thread::sleep(std::time::Duration::from_millis(ms));
            let Some([own, _]) = crate::host::made_host().and_then(|h| h.video_memory_groups()) else { continue };
            let card: u64 = ALIVE
                .lock()
                .unwrap_or_else(|e| e.into_inner())
                .iter()
                .filter(|((k, _), _)| k.starts_with("card"))
                .map(|(_, v)| v.1)
                .sum();
            tracing::info!(
                "sample: driver {} MB, asked {} MB, pipelines made {} loaded {}, lists {}",
                own[1].saturating_sub(card) >> 20,
                card >> 20,
                PIPELINES.load(Ordering::Relaxed),
                LOADED.load(Ordering::Relaxed),
                crate::host::ALIVE[0].load(Ordering::Relaxed),
            );
        }
    });
}


/// Counts what `device` makes from here on, with `VICTORY_CARD_CENSUS=1`
/// and no frame recorder on it (which has the table then).
pub(crate) fn from_env(device: &ID3D12Device) {
    if !on() || super::record::on() {
        return;
    }
    // SAFETY: a live device nobody else uses yet; the entries are of their
    // methods' types (the compiler checks them).
    let hooked = unsafe {
        hook::install(device.as_raw(), std::ptr::null(), |t| {
            set!(t, ID3D12Device_Vtbl.CreateCommittedResource = committed);
            set!(t, ID3D12Device_Vtbl.CreateHeap = heap);
            set!(t, ID3D12Device_Vtbl.CreateDescriptorHeap = descriptors);
            set!(t, ID3D12Device_Vtbl.CreateGraphicsPipelineState = graphics);
            set!(t, ID3D12Device_Vtbl.CreateComputePipelineState = compute);
            set!(t, ID3D12Device1_Vtbl.CreatePipelineLibrary = library);
            set!(t, ID3D12Device2_Vtbl.CreatePipelineState = stream);
        })
    };
    sample();
    tracing::info!(hooked, "the card's memory is counted by kind (VICTORY_CARD_CENSUS=1)");
}

/// The line of what is alive, for `used` bytes of the card in use as the system counts them.
pub(crate) fn log(used: u64) {
    if !on() {
        return;
    }
    let alive = ALIVE.lock().unwrap_or_else(|e| e.into_inner()).clone();
    let mut kinds: BTreeMap<&str, (u64, u64, Vec<(u64, u64, u64)>)> = BTreeMap::new();
    for ((kind, class), (n, bytes)) in alive {
        if n > 0 {
            let e = kinds.entry(kind).or_default();
            e.0 += n;
            e.1 += bytes;
            e.2.push((bytes, n, class));
        }
    }
    let card: u64 = kinds.iter().filter(|(k, _)| k.starts_with("card")).map(|(_, v)| v.1).sum();
    let mut text = String::new();
    for (kind, (n, bytes, mut classes)) in kinds {
        classes.sort_unstable_by(|a, b| b.cmp(a));
        let _ = write!(text, "\n  {kind}: {n} alive {} MB (", bytes >> 20);
        for (i, (bytes, n, class)) in classes.iter().take(6).enumerate() {
            let _ = write!(text, "{}{n} to {} KiB: {} MB", if i == 0 { "" } else { "; " }, class >> 10, bytes >> 20);
        }
        text.push(')');
    }
    tracing::info!(
        "the card's memory by kind: {} MB in use, {} MB of it asked for through the device and alive, {} MB the driver's own; {} pipelines made, {} from the library{text}",
        used >> 20,
        card >> 20,
        used.saturating_sub(card) as i64 >> 20,
        PIPELINES.load(Ordering::Relaxed),
        LOADED.load(Ordering::Relaxed),
    );
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn what_is_made_is_counted_until_it_goes() {
        let key = ("a test's", class(70_000));
        assert_eq!(key.1, 1 << 17);
        assert_eq!(class(1), 1 << 16);
        count(key, 70_000, true);
        count(key, 80_000, true);
        count(key, 70_000, false);
        assert_eq!(ALIVE.lock().unwrap()[&key], (1, 80_000));
    }

    /// What the driver takes of the card for command lists: `cargo test ... -- --ignored --nocapture card_memory_of`.
    #[test]
    #[ignore = "a measurement on the card"]
    fn card_memory_of_command_lists() {
        use windows::Win32::Graphics::Dxgi::*;
        // SAFETY: plain creations and queries on a device of this test's.
        unsafe {
            let (adapter, name, _) = victory_shader::emit::host::hardware_adapter().expect("a card");
            let mut device: Option<ID3D12Device> = None;
            D3D12CreateDevice(&adapter, windows::Win32::Graphics::Direct3D::D3D_FEATURE_LEVEL_12_0, &mut device).unwrap();
            let device = device.unwrap();
            let adapter: IDXGIAdapter3 = adapter.cast().unwrap();
            let used = || {
                let mut own = DXGI_QUERY_VIDEO_MEMORY_INFO::default();
                let mut pc = DXGI_QUERY_VIDEO_MEMORY_INFO::default();
                adapter.QueryVideoMemoryInfo(0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, &mut own).unwrap();
                adapter.QueryVideoMemoryInfo(0, DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL, &mut pc).unwrap();
                (own.CurrentUsage as f64 / 1048576.0, pc.CurrentUsage as f64 / 1048576.0)
            };
            let buffer = |size: u64, flags| {
                let heap = D3D12_HEAP_PROPERTIES { Type: D3D12_HEAP_TYPE_DEFAULT, ..Default::default() };
                let mut out: Option<ID3D12Resource> = None;
                let d = D3D12_RESOURCE_DESC {
                    Dimension: D3D12_RESOURCE_DIMENSION_BUFFER,
                    Width: size,
                    Height: 1,
                    DepthOrArraySize: 1,
                    MipLevels: 1,
                    SampleDesc: windows::Win32::Graphics::Dxgi::Common::DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
                    Layout: D3D12_TEXTURE_LAYOUT_ROW_MAJOR,
                    Flags: flags,
                    ..Default::default()
                };
                device.CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &d, D3D12_RESOURCE_STATE_COMMON, None, &mut out).unwrap();
                out.unwrap()
            };
            let (a, b) = (buffer(1 << 20, D3D12_RESOURCE_FLAG_NONE), buffer(1 << 20, D3D12_RESOURCE_FLAG_NONE));
            let signature: ID3D12CommandSignature = {
                let args = [D3D12_INDIRECT_ARGUMENT_DESC { Type: D3D12_INDIRECT_ARGUMENT_TYPE_DRAW_INDEXED, ..Default::default() }];
                let mut out = None;
                device
                    .CreateCommandSignature(&D3D12_COMMAND_SIGNATURE_DESC { ByteStride: 20, NumArgumentDescs: 1, pArgumentDescs: args.as_ptr(), NodeMask: 0 }, None, &mut out)
                    .unwrap();
                out.unwrap()
            };
            println!("{name}: at first {:?}", used());
            for (kind, n) in [(D3D12_COMMAND_LIST_TYPE_DIRECT, 500), (D3D12_COMMAND_LIST_TYPE_COMPUTE, 500)] {
                let mut kept = Vec::new();
                let before = used();
                let more = |before: (f64, f64)| {
                    let now = used();
                    format!("{:.3} MB of the card and {:.3} of the PC each", (now.0 - before.0) / n as f64, (now.1 - before.1) / n as f64)
                };
                for _ in 0..n {
                    let allocator: ID3D12CommandAllocator = device.CreateCommandAllocator(kind).unwrap();
                    let list: ID3D12GraphicsCommandList = device.CreateCommandList(0, kind, &allocator, None).unwrap();
                    kept.push((allocator, list));
                }
                println!("type {}: {n} made, open: {}", kind.0, more(before));
                for (_, l) in &kept {
                    l.Close().unwrap();
                }
                println!("  closed: {}", more(before));
                for (al, l) in &kept {
                    al.Reset().unwrap();
                    l.Reset(al, None).unwrap();
                    for i in 0..300u64 {
                        l.CopyBufferRegion(&b, i * 256, &a, i * 256, 256);
                    }
                    l.Close().unwrap();
                }
                println!("  with 300 copies: {}", more(before));
                if kind == D3D12_COMMAND_LIST_TYPE_DIRECT {
                    for (al, l) in &kept {
                        al.Reset().unwrap();
                        l.Reset(al, None).unwrap();
                        for i in 0..20u64 {
                            l.ExecuteIndirect(&signature, 1024, &a, i * 20480, None, 0);
                        }
                        l.Close().unwrap();
                    }
                    println!("  with 20 indirect executions of 1024: {}", more(before));
                }
            }
        }
    }

    /// Where the driver puts buffers the CPU writes, by size and heap: `-- --ignored --nocapture card_memory_of_upload`.
    #[test]
    #[ignore = "a measurement on the card"]
    fn card_memory_of_upload_buffers() {
        use windows::Win32::Graphics::Dxgi::*;
        // SAFETY: plain creations and queries on a device of this test's.
        unsafe {
            let (adapter, name, _) = victory_shader::emit::host::hardware_adapter().expect("a card");
            let mut device: Option<ID3D12Device> = None;
            D3D12CreateDevice(&adapter, windows::Win32::Graphics::Direct3D::D3D_FEATURE_LEVEL_12_0, &mut device).unwrap();
            let device = device.unwrap();
            let adapter: IDXGIAdapter3 = adapter.cast().unwrap();
            let used = |group| {
                let mut own = DXGI_QUERY_VIDEO_MEMORY_INFO::default();
                adapter.QueryVideoMemoryInfo(0, group, &mut own).unwrap();
                own.CurrentUsage as f64 / 1048576.0
            };
            println!("{name}");
            let upload = D3D12_HEAP_PROPERTIES { Type: D3D12_HEAP_TYPE_UPLOAD, ..Default::default() };
            let custom = |page| D3D12_HEAP_PROPERTIES {
                Type: D3D12_HEAP_TYPE_CUSTOM,
                CPUPageProperty: page,
                MemoryPoolPreference: D3D12_MEMORY_POOL_L0,
                ..Default::default()
            };
            let kinds = [
                ("upload", upload, D3D12_RESOURCE_STATE_GENERIC_READ),
                ("custom, write-combined, the PC's pool", custom(D3D12_CPU_PAGE_PROPERTY_WRITE_COMBINE), D3D12_RESOURCE_STATE_COMMON),
                ("custom, write-back, the PC's pool", custom(D3D12_CPU_PAGE_PROPERTY_WRITE_BACK), D3D12_RESOURCE_STATE_COMMON),
            ];
            let later: ID3D12Device3 = device.cast().unwrap();
            let fence: ID3D12Fence = device.CreateFence(0, D3D12_FENCE_FLAG_NONE).unwrap();
            for (what, heap, state, late) in kinds.iter().flat_map(|&(w, h, s)| [(w, h, s, false), (w, h, s, true)]) {
                for (kib, n) in [(64u64, 1000usize), (1024, 200), (4096, 100), (16384, 30), (65536, 10), (262144, 2)] {
                    let before = (used(DXGI_MEMORY_SEGMENT_GROUP_LOCAL), used(DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL));
                    let mut kept = Vec::new();
                    for _ in 0..n {
                        let d = D3D12_RESOURCE_DESC {
                            Dimension: D3D12_RESOURCE_DIMENSION_BUFFER,
                            Width: kib << 10,
                            Height: 1,
                            DepthOrArraySize: 1,
                            MipLevels: 1,
                            SampleDesc: windows::Win32::Graphics::Dxgi::Common::DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
                            Layout: D3D12_TEXTURE_LAYOUT_ROW_MAJOR,
                            ..Default::default()
                        };
                        let mut out: Option<ID3D12Resource> = None;
                        let flags = if late { D3D12_HEAP_FLAG_CREATE_NOT_RESIDENT } else { D3D12_HEAP_FLAG_NONE };
                        device.CreateCommittedResource(&heap, flags, &d, state, None, &mut out).unwrap();
                        let out = out.unwrap();
                        if late {
                            let object: ID3D12Pageable = out.cast().unwrap();
                            let value = fence.GetCompletedValue() + 1;
                            later.EnqueueMakeResident(D3D12_RESIDENCY_FLAG_NONE, &[Some(object)], &fence, value).unwrap();
                            while fence.GetCompletedValue() < value {
                                std::thread::yield_now();
                            }
                        }
                        // As the run's: mapped for good and written.
                        let mut at = std::ptr::null_mut();
                        out.Map(0, None, Some(&mut at)).unwrap();
                        std::ptr::write_bytes(at.cast::<u8>(), 1, (kib as usize) << 10);
                        kept.push(out);
                    }
                    println!(
                        "{what}{}: {n} of {kib} KiB ({} MB): {:.0} MB on the card, {:.0} MB of the PC's",
                        if late { ", made resident after" } else { "" },
                        (kib * n as u64) >> 10,
                        used(DXGI_MEMORY_SEGMENT_GROUP_LOCAL) - before.0,
                        used(DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL) - before.1
                    );
                }
            }
        }
    }

    /// What things on the card take beside what the runtime says they take: `-- --ignored --nocapture card_memory_beside`.
    #[test]
    #[ignore = "a measurement on the card"]
    fn card_memory_beside_what_was_asked() {
        use windows::Win32::Graphics::Dxgi::Common::*;
        use windows::Win32::Graphics::Dxgi::*;
        // SAFETY: plain creations and queries on a device of this test's.
        unsafe {
            let (adapter, name, _) = victory_shader::emit::host::hardware_adapter().expect("a card");
            let mut device: Option<ID3D12Device> = None;
            D3D12CreateDevice(&adapter, windows::Win32::Graphics::Direct3D::D3D_FEATURE_LEVEL_12_0, &mut device).unwrap();
            let device = device.unwrap();
            let adapter: IDXGIAdapter3 = adapter.cast().unwrap();
            let used = |group| {
                let mut own = DXGI_QUERY_VIDEO_MEMORY_INFO::default();
                adapter.QueryVideoMemoryInfo(0, group, &mut own).unwrap();
                own.CurrentUsage as f64 / 1048576.0
            };
            println!("{name}");
            let card = D3D12_HEAP_PROPERTIES { Type: D3D12_HEAP_TYPE_DEFAULT, ..Default::default() };
            let show = |what: &str, n: usize, asked: f64, before: (f64, f64)| {
                println!(
                    "{what}: {n}, {asked:.0} MB asked: {:.0} MB on the card, {:.0} MB of the PC's",
                    used(DXGI_MEMORY_SEGMENT_GROUP_LOCAL) - before.0,
                    used(DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL) - before.1
                );
            };
            let now = || (used(DXGI_MEMORY_SEGMENT_GROUP_LOCAL), used(DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL));
            for (what, flags) in [
                ("heaps of 64 MB, textures", D3D12_HEAP_FLAG_ALLOW_ONLY_NON_RT_DS_TEXTURES),
                ("heaps of 64 MB, textures, not zeroed", D3D12_HEAP_FLAG_ALLOW_ONLY_NON_RT_DS_TEXTURES | D3D12_HEAP_FLAG_CREATE_NOT_ZEROED),
                ("heaps of 64 MB, everything", D3D12_HEAP_FLAG_NONE),
                ("heaps of 64 MB, buffers", D3D12_HEAP_FLAG_ALLOW_ONLY_BUFFERS),
            ] {
                let before = now();
                let kept: Vec<ID3D12Heap> = (0..10)
                    .map(|_| {
                        let mut out = None;
                        device
                            .CreateHeap(&D3D12_HEAP_DESC { SizeInBytes: 64 << 20, Properties: card, Alignment: 0, Flags: flags }, &mut out)
                            .unwrap();
                        out.unwrap()
                    })
                    .collect();
                show(what, kept.len(), 640.0, before);
            }
            let texture = |w: u32, h: u32, levels: u16, format, flags| D3D12_RESOURCE_DESC {
                Dimension: D3D12_RESOURCE_DIMENSION_TEXTURE2D,
                Width: w.into(),
                Height: h,
                DepthOrArraySize: 1,
                MipLevels: levels,
                Format: format,
                SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
                Flags: flags,
                ..Default::default()
            };
            let buffer = |size| D3D12_RESOURCE_DESC {
                Dimension: D3D12_RESOURCE_DIMENSION_BUFFER,
                Width: size,
                Height: 1,
                DepthOrArraySize: 1,
                MipLevels: 1,
                SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 },
                Layout: D3D12_TEXTURE_LAYOUT_ROW_MAJOR,
                Flags: D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS,
                ..Default::default()
            };
            let (rt, ds, ua) = (
                D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET,
                D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL,
                D3D12_RESOURCE_FLAG_ALLOW_UNORDERED_ACCESS,
            );
            for (what, n, d) in [
                ("buffers of 64 KiB", 4000, buffer(64 << 10)),
                ("buffers of 300 KiB", 400, buffer(300 << 10)),
                ("buffers of 4 MiB", 60, buffer(4 << 20)),
                ("textures 64x64 RGBA8 written", 400, texture(64, 64, 1, DXGI_FORMAT_R8G8B8A8_UNORM, ua)),
                ("textures 960x540 RGBA16F written", 40, texture(960, 540, 1, DXGI_FORMAT_R16G16B16A16_FLOAT, ua)),
                ("targets 64x64 RGBA8", 400, texture(64, 64, 1, DXGI_FORMAT_R8G8B8A8_UNORM, rt)),
                ("targets 960x540 RGBA16F", 40, texture(960, 540, 1, DXGI_FORMAT_R16G16B16A16_FLOAT, rt)),
                ("targets 960x540 RGBA16F, also written", 40, texture(960, 540, 1, DXGI_FORMAT_R16G16B16A16_FLOAT, rt | ua)),
                ("targets 1920x1080 RGBA16F, also written", 20, texture(1920, 1080, 1, DXGI_FORMAT_R16G16B16A16_FLOAT, rt | ua)),
                ("depth 960x540", 40, texture(960, 540, 1, DXGI_FORMAT_D32_FLOAT, ds)),
                ("depth 2048x2048", 20, texture(2048, 2048, 1, DXGI_FORMAT_D32_FLOAT, ds)),
                ("depth 256x256", 400, texture(256, 256, 1, DXGI_FORMAT_D32_FLOAT, ds)),
            ] {
                let asked = device.GetResourceAllocationInfo(0, &[d]).SizeInBytes as f64 * n as f64 / 1048576.0;
                let state = if d.Flags.0 & 3 == 0 { D3D12_RESOURCE_STATE_COMMON } else if d.Flags == ds { D3D12_RESOURCE_STATE_DEPTH_WRITE } else { D3D12_RESOURCE_STATE_RENDER_TARGET };
                let before = now();
                let kept: Vec<ID3D12Resource> = (0..n)
                    .map(|_| {
                        let mut out = None;
                        device.CreateCommittedResource(&card, D3D12_HEAP_FLAG_NONE, &d, state, None, &mut out).unwrap();
                        out.unwrap()
                    })
                    .collect();
                show(what, kept.len(), asked, before);
            }
        }
    }
}
