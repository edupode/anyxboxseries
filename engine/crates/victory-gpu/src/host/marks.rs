//! Problem marks and the game's worst moments, in the session log, in every build.
//!
//! **Marks.** A player who sees a problem presses Numpad 1-9 (or Alt+1-9, for keyboards without a numpad; the
//! number row alone also moves the title's D-pad) while our window has the focus: a `MARK` line goes into the log
//! with what kind of problem it is and the moment's numbers (frame rate, longest frame, video memory, RAM, minutes
//! played), a short beep says it was taken, and the line under the frame rate in the top corner (which otherwise
//! says how to mark) turns green with "RECORDED" for a few seconds, as the numbers panel (F3) does. The launcher's
//! summary and `scripts/report-stats.py` count them by kind, so the worst places of the game show from the players'
//! own reports.
//!
//! The keys are read by a thread of their own every 15 ms, not once per frame: at 5 fps a frame lasts 200 ms, longer
//! than a quick press, and a press read only at presents would be missed.
//!
//! **Hitches and drops**, found without anyone pressing anything: a `HITCH` line when frames take far longer than
//! the ones before them (at most one line every 30 s, summing what happened in it), and an `FPS DROP` line when the
//! frame rate of the last 5 s falls under 60 % of the half minute before. Not in the first minute and a half (loading).

use std::collections::VecDeque;
use std::sync::Mutex;
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::{Duration, Instant};

use windows_sys::Win32::UI::Input::KeyboardAndMouse::{GetAsyncKeyState, VK_MENU, VK_NUMPAD1};
use windows_sys::Win32::UI::WindowsAndMessaging::{GetForegroundWindow, GetWindowThreadProcessId};

/// The kinds of problem, by key 1-9: a short name for the log and the panel.
pub(super) const KINDS: [&str; 9] = [
    "VISUAL",       // 1: stretched bodies, wrong colours, flickering, things drawn wrong
    "TEXTURES",     // 2: black, missing or blurry textures
    "CROWD FPS",    // 3: low frame rate near people, crowds, fights
    "STUTTER",      // 4: hitches, short freezes, lag
    "FAST FPS",     // 5: low frame rate driving, flying or moving fast
    "AUDIO",        // 6: sound cut, missing or crackling
    "INPUT",        // 7: keys, mouse or pad not answering
    "GAMEPLAY",     // 8: stuck, odd physics, a mission that fails
    "OTHER",        // 9: anything else, or the game seems about to close
];

/// How long the panel shows that a mark was taken.
const BANNER_FOR: Duration = Duration::from_secs(4);
/// How long the line under the frame rate says it was recorded, in green, before it shows how to mark again.
const RECORDED_FOR: Duration = Duration::from_secs(3);
/// No hitch or drop lines before this much of the run (the start loads).
const QUIET_START: Duration = Duration::from_secs(90);
/// At most one hitch line in this time.
const HITCH_EVERY: Duration = Duration::from_secs(30);
/// A hitch: a frame this many times the median of the ones before it, and at least `HITCH_MIN_MS`.
const HITCH_TIMES: f32 = 4.0;
const HITCH_MIN_MS: f32 = 150.0;
/// How often the key thread looks at the keys.
const KEYS_EVERY: Duration = Duration::from_millis(15);
/// At most one drop line in this time.
const DROP_EVERY: Duration = Duration::from_secs(10);
/// Frame times kept (about 10 s at 30 fps).
const KEPT: usize = 300;

struct State {
    started: Instant,
    last: Option<Instant>,
    /// Recent frame times (ms), newest last.
    times: VecDeque<f32>,
    banner: Option<(String, Instant)>,
    /// The last mark: its key (0-8) and when.
    recorded: Option<(usize, Instant)>,
    /// Hitches since the last hitch line: how many, the longest, and the median of the frames before that one.
    hitches: (u32, f32, f32),
    hitch_said: Instant,
    /// Frames and time in the current 5 s, and the frame rate of the half minute before (0: none yet).
    window: (u32, Instant),
    before: f64,
    drop_said: Instant,
    marks: [u32; 9],
}

static STATE: Mutex<Option<State>> = Mutex::new(None);
static KEYS_STARTED: AtomicBool = AtomicBool::new(false);
/// What the top right corner lists in place of the marks: 0 the marks, else the list of F2 ([`CONTROLS`]),
/// F5 ([`HELP`]) or F6 ([`FAQ`]); the same key again, back to the marks. One at a time.
pub(super) static CORNER: std::sync::atomic::AtomicU8 = std::sync::atomic::AtomicU8::new(0);
pub(super) const CORNER_CONTROLS: u8 = 1;
pub(super) const CORNER_HELP: u8 = 2;
pub(super) const CORNER_FAQ: u8 = 3;
/// F7: nothing in that corner (F7 again: the marks).
pub(super) const CORNER_HIDDEN: u8 = 4;

/// Under the marks: what the function keys do, and how to hide the list (asked for, 29/11/2026: players saw the
/// list and not how to put it away, nor the free mouse).
pub(super) const KEYS_FOOTER: [&str; 3] = ["F1 MENU  F2 CONTROLS  F3 STATS", "F4 FREE MOUSE  F5 HELP  F6 FAQ", "F7 HIDES THIS LIST, F7 AGAIN SHOWS IT"];

/// F5: when the controls do not work, what to do (the commonest questions on Discord: W that does not
/// drive, a stuck mouse, keys that do nothing). edupode, 29/11/2026: "carregar no capslock e tentar dnv".
pub(super) const HELP: [&str; 15] = [
    "CONTROLS HELP (F5 TO CLOSE)",
    "W DOES NOT DRIVE: CAPS LOCK ON,",
    "  THEN PRESS W AGAIN",
    "ON FOOT AND W DRIVES: CAPS LOCK OFF",
    "KEYS DO NOTHING: CLICK IN THE GAME",
    "  WINDOW, THEN TRY AGAIN",
    "MOUSE STUCK OR HIDDEN: F4",
    "CAMERA WILL NOT TURN: F4, THEN CLICK",
    "  IN THE GAME TO TAKE THE MOUSE",
    "WRONG LETTERS (AZERTY): F1, ENGLISH",
    "  KEYBOARD ON, SAVE AND RESTART",
    "PAD NOT SEEN: PLUG IT IN, THEN PLAY",
    "A PLANE WILL NOT CLIMB: K NOSE UP",
    "STILL STUCK: PRESS 7, IT GOES IN",
    "  THE LOG FOR US. ALL KEYS: F2",
];

/// F6: questions and tips (FAQ), the rest of what players ask.
pub(super) const FAQ: [&str; 16] = [
    "FAQ AND TIPS (F6 TO CLOSE)",
    "LOW FPS: A LIGHTER PRESET IN THE",
    "  LAUNCHER, CLOSE OTHER APPS",
    "MORE FPS SHOWN: FRAME GENERATION",
    "  (PLAY PAGE OR F1)",
    "SLOW FIRST MINUTES: SHADERS ARE",
    "  BEING MADE, IT GETS SMOOTHER",
    "BLACK OR BLURRY: WAIT A FEW SECONDS",
    "SEE SOMETHING WRONG: PRESS 1-9",
    "SETTINGS: F1, SAVE AND RESTART NOW",
    "FPS, MEMORY, WHAT LIMITS: F3",
    "FROZEN: WAIT 30 S, THEN ALT+F4",
    "CRASHED: THE LAUNCHER SENDS THE",
    "  LOG, TELL US ON DISCORD",
    "SAVES: LAUNCHER, HARDWARE AND ID,",
    "  EXPORT OR IMPORT A SAVE",
];

/// The keyboard and mouse controls, as the input module lays them out (`victory-hle` gameinput.rs).
pub(super) const CONTROLS: [&str; 13] = [
    "CONTROLS (F2 TO CLOSE)",
    "W A S D MOVE   MOUSE LOOK",
    "SHIFT RUN  SPACE JUMP  C CROUCH",
    "LEFT CLICK SHOOT  RIGHT CLICK AIM",
    "R HIT  Q COVER  F ENTER, USE",
    "E TALK  TAB WEAPONS  M MAP",
    "V LOOK BACK  ESC PAUSE",
    "ENTER OK  BACKSPACE BACK",
    "ARROWS OR 1-4: D-PAD",
    "CAPS LOCK: DRIVING KEYS",
    "DRIVING: W GAS  S BRAKE  A D STEER",
    "DRIVING: LEFT CLICK SHOOTS",
    "PLANES: I K NOSE DOWN, UP",
];

fn ours_in_front() -> bool {
    let mut process = 0;
    // SAFETY: plain queries; room for the answer.
    unsafe { GetWindowThreadProcessId(GetForegroundWindow(), &mut process) };
    process == std::process::id()
}

fn down(vk: u16) -> bool {
    // SAFETY: a plain query.
    unsafe { GetAsyncKeyState(i32::from(vk)) < 0 }
}

/// The median and the longest of the last `ms` milliseconds of frames, and their frame rate.
fn recent(times: &VecDeque<f32>, ms: f32) -> (f32, f32, f64) {
    let mut sum = 0.0;
    let mut taken = Vec::new();
    for &t in times.iter().rev() {
        if sum >= ms {
            break;
        }
        sum += t;
        taken.push(t);
    }
    if taken.is_empty() {
        return (0.0, 0.0, 0.0);
    }
    let longest = taken.iter().copied().fold(0.0, f32::max);
    taken.sort_by(f32::total_cmp);
    let median = taken[taken.len() / 2];
    (median, longest, taken.len() as f64 * 1000.0 / f64::from(sum.max(1.0)))
}

fn memory() -> String {
    let gb = |b: u64| b as f64 / (1u64 << 30) as f64;
    let (_, private) = super::panel::process_memory();
    match super::host().and_then(|h| h.video_memory()) {
        Some([budget, used, _, _]) => format!("VRAM {:.1}/{:.1} GB, RAM {:.1} GB", gb(used), gb(budget), gb(private)),
        None => format!("RAM {:.1} GB", gb(private)),
    }
}

/// The hitch test: a frame `HITCH_TIMES` times the median of the ones before it, and at least `HITCH_MIN_MS`.
fn hitch_over(median: f32) -> f32 {
    (HITCH_TIMES * median).max(HITCH_MIN_MS)
}

/// Writes a player's mark: what kind, and the numbers of the moment.
fn mark(s: &mut State, i: usize, now: Instant) {
    let kind = KINDS[i];
    s.marks[i] += 1;
    let minutes = (now - s.started).as_secs_f64() / 60.0;
    let (median, longest, fps) = recent(&s.times, 2000.0);
    tracing::warn!(
        "MARK {} {kind} at {minutes:.1} min: {fps:.1} fps, frame {median:.0} ms, longest {longest:.0} ms in the last 2 s; {} (a player's mark, Numpad/Alt+{})",
        i + 1,
        memory(),
        i + 1
    );
    s.banner = Some((format!("MARKED {}: {kind}  (IN THE LOG)", i + 1), now));
    // A picture of the moment for the report (the next frame), named by the mark and the time.
    #[cfg(all(windows, feature = "diagnostics"))]
    {
        let secs = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        crate::capture::snap(format!("mark-{}-{}-{secs}", i + 1, kind.replace(' ', "_").to_ascii_lowercase()));
    }
    s.recorded = Some((i, now));
    // (Off this thread: Beep waits for the sound to end.)
    std::thread::spawn(|| {
        // SAFETY: a plain call.
        unsafe { windows_sys::Win32::System::Diagnostics::Debug::Beep(1200, 90) };
    });
}

/// The key thread: Numpad 1-9, or Alt with 1-9, with our window in front, every `KEYS_EVERY`.
fn watch_keys() {
    let mut keys = [false; 9];
    let mut said_not_in_front = false;
    // F2 the controls, F5 their help, F6 the FAQ: each shown and hidden, one at a time in the corner.
    let mut held = [false; 4];
    loop {
        std::thread::sleep(KEYS_EVERY);
        for (i, (vk, list)) in [(0x71u16, CORNER_CONTROLS), (0x74, CORNER_HELP), (0x75, CORNER_FAQ), (0x76, CORNER_HIDDEN)].into_iter().enumerate() {
            let now = down(vk) && ours_in_front();
            if now && !held[i] {
                let shown = CORNER.load(Ordering::Relaxed);
                let next = if shown == list { 0 } else { list };
                CORNER.store(next, Ordering::Relaxed);
                // The F3 panel has the corner, and with it open no list showed: "F6 does nothing" (Silvaa,
                // 29/11/2026, with the launcher's Diagnostics Overlay on). A list asked for closes it.
                if next != 0 && next != CORNER_HIDDEN {
                    super::panel::shown().store(false, Ordering::Relaxed);
                }
            }
            held[i] = now;
        }
        let alt = down(VK_MENU);
        for i in 0..9u16 {
            let pressed = down(VK_NUMPAD1 + i) || (alt && down(u16::from(b'1') + i));
            let was = std::mem::replace(&mut keys[i as usize], pressed);
            if !pressed || was {
                continue;
            }
            if !ours_in_front() {
                if !std::mem::replace(&mut said_not_in_front, true) {
                    tracing::info!("a mark key ({}) was pressed with another window in front: not marked", i + 1);
                }
                continue;
            }
            let mut state = STATE.lock().unwrap_or_else(|e| e.into_inner());
            if let Some(s) = state.as_mut() {
                mark(s, i as usize, Instant::now());
            }
        }
    }
}

/// A frame was presented: the frame times, and the hitch and drop watch.
pub(super) fn frame() {
    if !KEYS_STARTED.swap(true, Ordering::Relaxed) {
        let _ = std::thread::Builder::new().name("victory-marks".into()).spawn(watch_keys);
    }
    let now = Instant::now();
    let mut state = STATE.lock().unwrap_or_else(|e| e.into_inner());
    let s = state.get_or_insert_with(|| State {
        started: now,
        last: None,
        times: VecDeque::with_capacity(KEPT),
        banner: None,
        recorded: None,
        hitches: (0, 0.0, 0.0),
        hitch_said: now,
        window: (0, now),
        before: 0.0,
        drop_said: now,
        marks: [0; 9],
    });
    let minutes = (now - s.started).as_secs_f64() / 60.0;
    let ms = s.last.map_or(0.0, |l| (now - l).as_secs_f64() as f32 * 1000.0);
    s.last = Some(now);
    // The frames before this one, for the hitch test.
    let (median, _, _) = recent(&s.times, 4000.0);
    if ms > 0.0 {
        if s.times.len() == KEPT {
            s.times.pop_front();
        }
        s.times.push_back(ms);
    }

    if now - s.started < QUIET_START || ms <= 0.0 {
        s.window = (0, now);
        s.hitch_said = now;
        return;
    }
    // Hitches: a frame far longer than the ones before it.
    if median > 0.0 && ms > hitch_over(median) {
        s.hitches.0 += 1;
        if ms > s.hitches.1 {
            s.hitches.1 = ms;
            s.hitches.2 = median;
        }
    }
    if s.hitches.0 > 0 && now - s.hitch_said >= HITCH_EVERY {
        tracing::warn!(
            "HITCH at {minutes:.1} min: {} frames over {HITCH_TIMES:.0}x the ones before them (and {HITCH_MIN_MS:.0} ms) in the last {:.0} s, the longest {:.0} ms (frames before it {:.0} ms); {}",
            s.hitches.0,
            (now - s.hitch_said).as_secs_f64(),
            s.hitches.1,
            s.hitches.2,
            memory()
        );
        s.hitches = (0, 0.0, 0.0);
        s.hitch_said = now;
    }    // Drops: the last 5 s against the half minute before.
    s.window.0 += 1;
    let span = now - s.window.1;
    if span >= Duration::from_secs(5) {
        let fps = f64::from(s.window.0) / span.as_secs_f64();
        if s.before > 5.0 && fps < 0.6 * s.before && now - s.drop_said >= DROP_EVERY {
            tracing::warn!(
                "FPS DROP at {minutes:.1} min: {fps:.1} fps in the last 5 s, {:.1} in the half minute before; {}",
                s.before,
                memory()
            );
            s.drop_said = now;
        }
        s.before = if s.before == 0.0 { fps } else { s.before + (fps - s.before) / 6.0 };
        s.window = (0, now);
    }
}

/// The panel's line about marks: the last one taken for a few seconds, else how to take one.
pub(super) fn banner() -> String {
    let state = STATE.lock().unwrap_or_else(|e| e.into_inner());
    match state.as_ref().and_then(|s| s.banner.as_ref()) {
        Some((text, at)) if at.elapsed() < BANNER_FOR => text.clone(),
        _ => "MARK A PROBLEM: NUMPAD 1-9 / ALT+1-9".to_owned(),
    }
}

/// What each key marks, short enough for the corner's list and the F3 panel.
pub(super) const LABELS: [&str; 9] = [
    "DRAWN WRONG, STRETCHED",
    "BLACK OR MISSING TEXTURES",
    "LOW FPS NEAR PEOPLE",
    "STUTTER, FREEZE, LAG",
    "LOW FPS DRIVING, FLYING",
    "SOUND",
    "KEYS, MOUSE OR PAD",
    "STUCK, MISSION FAILS",
    "ANYTHING ELSE",
];

/// The list of the marks: a title, then a line per key, each with whether it was just taken (shown in green).
pub(super) fn list() -> Vec<(String, bool)> {
    let just = {
        let state = STATE.lock().unwrap_or_else(|e| e.into_inner());
        state.as_ref().and_then(|s| s.recorded).filter(|&(_, at)| at.elapsed() < RECORDED_FOR).map(|(i, _)| i)
    };
    let mut lines = vec![("SAW A PROBLEM? PRESS ITS NUMBER".to_owned(), false), ("(NUMPAD, OR ALT + NUMBER)".to_owned(), false)];
    lines.extend(LABELS.iter().enumerate().map(|(i, label)| (format!("{} {label}", i + 1), just == Some(i))));
    lines
}

/// The line under the frame rate in the top corner: how to mark a problem, or for a few seconds after a mark
/// that it was recorded (`true`: shown in green).
pub(super) fn corner() -> (String, bool) {
    let state = STATE.lock().unwrap_or_else(|e| e.into_inner());
    match state.as_ref().and_then(|s| s.recorded) {
        Some((i, at)) if at.elapsed() < RECORDED_FOR => (format!("RECORDED: {} {}", i + 1, KINDS[i]), true),
        _ => ("MARK A PROBLEM: NUMPAD 1-9 / ALT+1-9".to_owned(), false),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn recent_takes_the_last_milliseconds_only() {
        let times: VecDeque<f32> = [100.0, 100.0, 20.0, 20.0, 20.0, 400.0].into_iter().collect();
        let (median, longest, fps) = recent(&times, 450.0);
        assert_eq!(longest, 400.0);
        assert_eq!(median, 20.0);
        assert!((fps - 4.0 * 1000.0 / 460.0).abs() < 1e-6);
        assert_eq!(recent(&VecDeque::new(), 1000.0), (0.0, 0.0, 0.0));
    }

    #[test]
    fn a_hitch_is_four_times_and_at_least_150_ms() {
        assert_eq!(hitch_over(26.0), 150.0);
        assert_eq!(hitch_over(100.0), 400.0);
    }

    #[test]
    fn the_controls_fit_the_corner() {
        for line in CONTROLS.iter().chain(&HELP).chain(&FAQ).chain(&KEYS_FOOTER) {
            assert!(line.len() <= 40, "{line}");
        }
    }

    #[test]
    fn the_list_fits_the_panel() {
        for (line, _) in list() {
            assert!(line.len() <= 40, "{line}");
        }
    }

    #[test]
    fn nine_kinds_fit_the_panel() {
        assert_eq!(KINDS.len(), 9);
        for k in KINDS {
            assert!(format!("MARKED 9: {k}  (IN THE LOG)").len() <= 40, "{k}");
        }
    }
}
