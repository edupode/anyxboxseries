//! The F8 page for VIctory builds that cannot draw it (no mod API version 2): a window of the DLL's own,
//! over the game's, that never takes the focus and lets clicks through. While it is open the keys it uses
//! are taken from the game (a low-level keyboard hook) and handed to the page, as the engine does for its box.
//!
//! Julia's Trainer Mod Loader by edupode: https://github.com/edupode/Xbox-game-trainer

use std::ffi::c_void;
use std::sync::atomic::{AtomicBool, AtomicIsize, Ordering};
use std::sync::Mutex;

use windows_sys::Win32::Foundation::{COLORREF, HWND, LPARAM, LRESULT, POINT, RECT, SIZE, WPARAM};
use windows_sys::Win32::Graphics::Gdi::{
    BeginPaint, BitBlt, CLEARTYPE_QUALITY, CLIP_DEFAULT_PRECIS, ClientToScreen, CreateCompatibleBitmap, CreateCompatibleDC,
    CreateFontW, CreateSolidBrush, DEFAULT_CHARSET, DeleteDC, DeleteObject, EndPaint, FF_MODERN, FIXED_PITCH, FW_BOLD, FW_NORMAL,
    FillRect, GetTextExtentPoint32W, InvalidateRect, OUT_DEFAULT_PRECIS, PAINTSTRUCT, SRCCOPY, SelectObject, SetBkMode,
    SetTextColor, TRANSPARENT, TextOutW,
};
use windows_sys::Win32::System::LibraryLoader::{
    GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, GetModuleHandleExW,
};
use windows_sys::Win32::UI::Input::KeyboardAndMouse::VK_F8;
use windows_sys::Win32::UI::WindowsAndMessaging::{
    CallNextHookEx, CreateWindowExW, DefWindowProcW, DispatchMessageW, EnumWindows, GetClientRect, GetForegroundWindow, GetMessageW,
    GetWindowThreadProcessId, HC_ACTION, HWND_TOPMOST, IsWindowVisible, KBDLLHOOKSTRUCT, LWA_ALPHA, MSG, PostMessageW,
    RegisterClassW, SW_HIDE, SW_SHOWNOACTIVATE, SWP_NOACTIVATE, SetLayeredWindowAttributes, SetTimer, SetWindowPos,
    SetWindowsHookExW, ShowWindow, TranslateMessage, WH_KEYBOARD_LL, WM_APP, WM_ERASEBKGND, WM_KEYDOWN, WM_PAINT, WM_SYSKEYDOWN,
    WM_TIMER, WNDCLASSW, WS_EX_LAYERED, WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW, WS_EX_TOPMOST, WS_EX_TRANSPARENT, WS_POPUP,
};

use crate::ui::{COLUMNS, Line, Tone};

/// The window is up and its hook takes the page's keys (the key poller then leaves them).
pub static HOOKING: AtomicBool = AtomicBool::new(false);

static OPEN: AtomicBool = AtomicBool::new(false);
static WINDOW: AtomicIsize = AtomicIsize::new(0);
static LINES: Mutex<Vec<Line>> = Mutex::new(Vec::new());

const REDRAW: u32 = WM_APP + 1;

fn lock<T>(m: &Mutex<T>) -> std::sync::MutexGuard<'_, T> {
    m.lock().unwrap_or_else(|e| e.into_inner())
}

fn wide(s: &str) -> Vec<u16> {
    s.encode_utf16().chain(Some(0)).collect()
}

fn poke() {
    let w = WINDOW.load(Ordering::Relaxed);
    if w != 0 {
        // SAFETY: our own window; a message with no pointers.
        unsafe { PostMessageW(w as HWND, REDRAW, 0, 0) };
    }
}

/// The page is shown or hidden.
pub fn set_open(open: bool) {
    OPEN.store(open, Ordering::Relaxed);
    poke();
}

/// The page's lines, drawn at once when it is open.
pub fn show(lines: &[Line]) {
    *lock(&LINES) = lines.to_vec();
    poke();
}

fn rgb(t: Tone) -> COLORREF {
    let [r, g, b]: [u32; 3] = match t {
        Tone::Back => [11, 16, 29],
        Tone::Black => [0, 0, 0],
        Tone::White | Tone::Title | Tone::Picked => [255, 255, 255],
        Tone::Border => [91, 87, 148],
        Tone::TitleBar => [54, 35, 101],
        Tone::Muted => [159, 173, 198],
        Tone::Section | Tone::Cursor => [214, 150, 240],
        Tone::Rule => [29, 37, 61],
        Tone::Label => [226, 229, 240],
        Tone::Value => [125, 205, 255],
        Tone::Bar => [52, 65, 110],
        Tone::Live => [92, 238, 191],
        Tone::Changed => [255, 196, 90],
        Tone::Locked => [112, 116, 138],
        Tone::Note => [255, 214, 120],
        Tone::Link => [100, 104, 130],
    };
    r | g << 8 | b << 16
}

/// Whether the window in front is one of this process's (the game's): the page shows only over the game.
fn game_in_front() -> bool {
    let mut pid = 0;
    // SAFETY: plain queries; room for the answer.
    unsafe { GetWindowThreadProcessId(GetForegroundWindow(), &mut pid) };
    pid == std::process::id()
}

/// The game's window: the biggest visible window of this process that is not ours.
fn game_window() -> Option<HWND> {
    struct Find {
        best: HWND,
        area: i64,
    }
    unsafe extern "system" fn each(w: HWND, l: LPARAM) -> windows_sys::core::BOOL {
        // SAFETY: `l` is the `Find` below, alive during EnumWindows.
        let find = unsafe { &mut *(l as *mut Find) };
        let mut pid = 0;
        // SAFETY: plain queries on a window handle Windows gave us.
        unsafe {
            GetWindowThreadProcessId(w, &mut pid);
            if pid != std::process::id() || IsWindowVisible(w) == 0 || w as isize == WINDOW.load(Ordering::Relaxed) {
                return 1;
            }
            let mut r = RECT { left: 0, top: 0, right: 0, bottom: 0 };
            GetClientRect(w, &mut r);
            let area = i64::from(r.right - r.left) * i64::from(r.bottom - r.top);
            if area > find.area {
                find.area = area;
                find.best = w;
            }
        }
        1
    }
    let mut find = Find { best: std::ptr::null_mut(), area: 0 };
    // SAFETY: the callback only reads windows and writes `find`.
    unsafe { EnumWindows(Some(each), &mut find as *mut Find as LPARAM) };
    (!find.best.is_null()).then_some(find.best)
}

/// Font height and the box's size for a game window `h` pixels high and `rows` lines.
fn cell_height(h: i32, rows: usize) -> i32 {
    (h * 7 / 10 / (rows as i32 + 3)).clamp(12, 30)
}

/// Shows, hides and places the window over the game.
fn place(w: HWND) {
    let open = OPEN.load(Ordering::Relaxed) && game_in_front();
    if !open {
        // SAFETY: our own window.
        unsafe { ShowWindow(w, SW_HIDE) };
        return;
    }
    let rows = lock(&LINES).len().max(10) + 1;
    let (mut x, mut y, mut gw, mut gh) = (0, 0, 1280, 720);
    if let Some(g) = game_window() {
        let mut r = RECT { left: 0, top: 0, right: 0, bottom: 0 };
        let mut p = POINT { x: 0, y: 0 };
        // SAFETY: plain queries on the game's window.
        unsafe {
            GetClientRect(g, &mut r);
            ClientToScreen(g, &mut p);
        }
        (x, y, gw, gh) = (p.x, p.y, r.right - r.left, r.bottom - r.top);
    }
    let ch = cell_height(gh, rows);
    let cw = ch * 11 / 20 + 1;
    let bw = (COLUMNS as i32 + 2) * cw + 4;
    let bh = rows as i32 * ch + ch + 4;
    // SAFETY: our own window.
    unsafe {
        SetWindowPos(w, HWND_TOPMOST, x + (gw - bw) / 2, y + (gh - bh) / 2, bw, bh, SWP_NOACTIVATE);
        ShowWindow(w, SW_SHOWNOACTIVATE);
        InvalidateRect(w, std::ptr::null(), 0);
    }
}

/// Draws the page: its lines with their tones, a border, and the credits under them.
fn paint(w: HWND) {
    let mut ps: PAINTSTRUCT = unsafe { std::mem::zeroed() };
    // SAFETY: GDI on our own window, every object made here deleted here.
    unsafe {
        let dc = BeginPaint(w, &mut ps);
        let mut r = RECT { left: 0, top: 0, right: 0, bottom: 0 };
        GetClientRect(w, &mut r);
        let (bw, bh) = (r.right, r.bottom);
        let mem = CreateCompatibleDC(dc);
        let bmp = CreateCompatibleBitmap(dc, bw.max(1), bh.max(1));
        let old_bmp = SelectObject(mem, bmp);
        let lines = lock(&LINES).clone();
        let rows = lines.len().max(10) + 1;
        let ch = (bh - 4) / (rows as i32 + 1);
        let face = wide("Consolas");
        let font = CreateFontW(ch, 0, 0, 0, FW_NORMAL as i32, 0, 0, 0, DEFAULT_CHARSET as u32, OUT_DEFAULT_PRECIS as u32, CLIP_DEFAULT_PRECIS as u32, CLEARTYPE_QUALITY as u32, (FIXED_PITCH | FF_MODERN) as u32, face.as_ptr());
        let bold = CreateFontW(ch, 0, 0, 0, FW_BOLD as i32, 0, 0, 0, DEFAULT_CHARSET as u32, OUT_DEFAULT_PRECIS as u32, CLIP_DEFAULT_PRECIS as u32, CLEARTYPE_QUALITY as u32, (FIXED_PITCH | FF_MODERN) as u32, face.as_ptr());
        let old_font = SelectObject(mem, font);
        let m = wide("M");
        let mut size = SIZE { cx: 0, cy: 0 };
        GetTextExtentPoint32W(mem, m.as_ptr(), 1, &mut size);
        let cw = size.cx.max(1);
        let fill = |rect: RECT, t: Tone| {
            let b = CreateSolidBrush(rgb(t));
            FillRect(mem, &rect, b);
            DeleteObject(b);
        };
        fill(RECT { left: 0, top: 0, right: bw, bottom: bh }, Tone::Border);
        fill(RECT { left: 2, top: 2, right: bw - 2, bottom: bh - 2 }, Tone::Back);
        SetBkMode(mem, TRANSPARENT as i32);
        let x0 = ((bw - cw * crate::ui::COLUMNS as i32) / 2).max(4);
        let mut y = 2;
        let draw = |line: &Line, y: i32| {
            fill(RECT { left: 2, top: y, right: bw - 2, bottom: y + ch }, line.bg);
            if line.bg == Tone::Bar {
                fill(RECT { left: 2, top: y, right: 2 + (cw / 3).max(2), bottom: y + ch }, Tone::Live);
            }
            let text: Vec<u16> = line.text.encode_utf16().collect();
            let mut i = 0;
            while i < text.len() {
                let tone = line.fg.get(i).copied().unwrap_or(Tone::Label);
                let mut j = i + 1;
                while j < text.len() && line.fg.get(j).copied().unwrap_or(Tone::Label) == tone {
                    j += 1;
                }
                SelectObject(mem, if matches!(tone, Tone::Title | Tone::Picked | Tone::Section) { bold } else { font });
                SetTextColor(mem, rgb(tone));
                TextOutW(mem, x0 + i as i32 * cw, y, text[i..].as_ptr(), (j - i) as i32);
                i = j;
            }
        };
        for line in &lines {
            draw(line, y);
            y += ch;
        }
        // Always there, whatever the page shows: whose work this is.
        let credits = Line::plain(crate::CREDITS_LINE, Tone::Section, Tone::TitleBar);
        draw(&credits, bh - 2 - ch);
        BitBlt(dc, 0, 0, bw, bh, mem, 0, 0, SRCCOPY);
        SelectObject(mem, old_font);
        SelectObject(mem, old_bmp);
        DeleteObject(font);
        DeleteObject(bold);
        DeleteObject(bmp);
        DeleteDC(mem);
        EndPaint(w, &ps);
    }
}

unsafe extern "system" fn proc(w: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    match msg {
        WM_PAINT => {
            paint(w);
            0
        }
        WM_ERASEBKGND => 1,
        REDRAW | WM_TIMER => {
            place(w);
            0
        }
        // SAFETY: Windows' default for everything else.
        _ => unsafe { DefWindowProcW(w, msg, wp, lp) },
    }
}

/// While the page is open over the game, its keys go to the page and not to the game (F8 is left to the
/// poller, which opens and closes the page).
unsafe extern "system" fn keyboard(code: i32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    if code == HC_ACTION as i32 && OPEN.load(Ordering::Relaxed) && game_in_front() {
        // SAFETY: for WH_KEYBOARD_LL, `lp` is a KBDLLHOOKSTRUCT.
        let k = unsafe { &*(lp as *const KBDLLHOOKSTRUCT) };
        let vk = k.vkCode as u16;
        if vk != VK_F8 && crate::page::watched(vk) {
            if wp == WM_KEYDOWN as WPARAM || wp == WM_SYSKEYDOWN as WPARAM {
                crate::page::push_key(vk);
            }
            return 1;
        }
    }
    // SAFETY: the next hook in the chain.
    unsafe { CallNextHookEx(std::ptr::null_mut(), code, wp, lp) }
}

/// Starts the window and its hook, on a thread of their own (they need its message loop).
pub fn start() {
    let _ = std::thread::Builder::new().name("xbox game trainer window".into()).spawn(|| {
        let class = wide("XboxGameTrainerPage");
        let title = wide("Julia's Trainer Mod Loader by edupode");
        let mut module = std::ptr::null_mut();
        // SAFETY: our own DLL, found from one of its functions; the handle is not counted.
        unsafe {
            GetModuleHandleExW(
                GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                start as *const c_void as *const u16,
                &mut module,
            )
        };
        let wc = WNDCLASSW {
            style: 0,
            lpfnWndProc: Some(proc),
            cbClsExtra: 0,
            cbWndExtra: 0,
            hInstance: module,
            hIcon: std::ptr::null_mut(),
            hCursor: std::ptr::null_mut(),
            hbrBackground: std::ptr::null_mut(),
            lpszMenuName: std::ptr::null(),
            lpszClassName: class.as_ptr(),
        };
        // SAFETY: a class and a window of our own, a hook with the signature Windows calls.
        unsafe {
            RegisterClassW(&wc);
            let w = CreateWindowExW(
                WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT,
                class.as_ptr(),
                title.as_ptr(),
                WS_POPUP,
                0,
                0,
                100,
                100,
                std::ptr::null_mut(),
                std::ptr::null_mut(),
                module,
                std::ptr::null(),
            );
            if w.is_null() {
                tracing::warn!(error = %std::io::Error::last_os_error(), "overlay: no window, F8 cannot show the cheats");
                return;
            }
            SetLayeredWindowAttributes(w, 0, 238, LWA_ALPHA);
            WINDOW.store(w as isize, Ordering::Relaxed);
            SetTimer(w, 1, 100, None);
            if SetWindowsHookExW(WH_KEYBOARD_LL, Some(keyboard), module, 0).is_null() {
                tracing::warn!(error = %std::io::Error::last_os_error(), "overlay: no keyboard hook, the game also gets the keys while the page is open");
            } else {
                HOOKING.store(true, Ordering::Relaxed);
            }
            tracing::warn!("overlay: F8 opens the cheats over the game");
            let mut msg: MSG = std::mem::zeroed();
            while GetMessageW(&mut msg, std::ptr::null_mut(), 0, 0) > 0 {
                TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }
        }
    });
}
