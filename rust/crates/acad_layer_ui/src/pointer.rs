//! Keeps the first click after the mouse was away.
//!
//! When the mouse leaves, egui forgets where it is, and drops every click until it hears a new
//! spot. winit tells it only of a spot that differs from the last one. So after a menu closes, or
//! another window goes, a click with a still hand did nothing (seen December 26, 2026, with winit
//! 0.30.13). This makes a move of one pixel, and back, before the first message of a mouse that
//! returned.

use std::cell::Cell;
use std::sync::OnceLock;

const GWLP_WNDPROC: i32 = -4;
const WM_MOUSEMOVE: u32 = 0x200;
const WM_NCCALCSIZE: u32 = 0x83;
/// From the first to the last of the presses, releases, and double-clicks.
const WM_LBUTTONDOWN: u32 = 0x201;
const WM_MBUTTONDBLCLK: u32 = 0x209;
const WM_MOUSELEAVE: u32 = 0x2A3;

#[link(name = "user32")]
unsafe extern "system" {
    fn GetWindowLongPtrW(window: isize, index: i32) -> isize;
    fn SetWindowLongPtrW(window: isize, index: i32, value: isize) -> isize;
    fn SetWindowPos(
        window: isize,
        after: isize,
        x: i32,
        y: i32,
        width: i32,
        height: i32,
        flags: u32,
    ) -> i32;
    fn CallWindowProcW(
        procedure: isize,
        window: isize,
        message: u32,
        wparam: usize,
        lparam: isize,
    ) -> isize;
}

/// The window's own procedure, which gets every message.
static NEXT: OnceLock<isize> = OnceLock::new();

thread_local! {
    static AWAY: Cell<bool> = const { Cell::new(false) };
}

/// Starts it for this program's one window. Call it on the window's own thread. Only the first
/// call does something.
pub fn keep_first_click(window: isize) {
    if NEXT.get().is_some() {
        return;
    }
    // SAFETY: `window` is this thread's own window, so no message can come between these calls.
    // `procedure` has the form Windows asks for, and lives as long as the program.
    unsafe {
        let next = GetWindowLongPtrW(window, GWLP_WNDPROC);
        if next != 0 && NEXT.set(next).is_ok() {
            SetWindowLongPtrW(window, GWLP_WNDPROC, procedure as *const () as isize);
            // A window that started maximized was sized before this: size its frame again.
            // No move, size, order or activation; only the frame.
            SetWindowPos(window, 0, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020);
        }
    }
}

unsafe extern "system" fn procedure(
    window: isize,
    message: u32,
    wparam: usize,
    lparam: isize,
) -> isize {
    let Some(next) = NEXT.get() else {
        return 0;
    };
    // SAFETY: `next` is the procedure this window had, and gets what Windows sent, or a mouse
    // move, which holds no pointers.
    unsafe {
        if let Some(moves) = AWAY.with(|away| moves_first(away, message, lparam)) {
            for spot in moves {
                CallWindowProcW(*next, window, WM_MOUSEMOVE, wparam, spot);
            }
        }
        let result = CallWindowProcW(*next, window, message, wparam, lparam);
        if message == WM_NCCALCSIZE && wparam != 0 {
            crate::window_frame::keep_hidden_taskbar_reachable(window, lparam);
        }
        result
    }
}

/// The spots to move to before this message: one beside it, then its own. Only for the first
/// message of a mouse that was away.
fn moves_first(away: &Cell<bool>, message: u32, spot: isize) -> Option<[isize; 2]> {
    match message {
        WM_MOUSELEAVE => {
            away.set(true);
            None
        }
        WM_MOUSEMOVE | WM_LBUTTONDOWN..=WM_MBUTTONDBLCLK if away.replace(false) => {
            Some([beside(spot), spot])
        }
        _ => None,
    }
}

/// The spot one pixel to the left, or to the right at the window's left edge. The low half is x.
fn beside(spot: isize) -> isize {
    let x = spot as u16 as i16;
    let x = if x > 0 { x - 1 } else { x + 1 };
    (spot & !0xFFFF) | x as u16 as isize
}

#[cfg(test)]
mod tests {
    use super::*;

    const RIGHT_DOWN: u32 = 0x204;

    fn spot(x: i16, y: i16) -> isize {
        (y as isize) << 16 | x as u16 as isize
    }

    #[test]
    fn a_mouse_that_was_away_moves_before_its_first_click() {
        let away = Cell::new(false);
        let at = spot(40, 7);
        assert_eq!(moves_first(&away, RIGHT_DOWN, at), None);
        for first in [RIGHT_DOWN, WM_LBUTTONDOWN, WM_MOUSEMOVE] {
            assert_eq!(moves_first(&away, WM_MOUSELEAVE, 0), None);
            // A key or a redraw in between changes nothing.
            assert_eq!(moves_first(&away, 0x100, 0), None);
            assert_eq!(moves_first(&away, first, at), Some([spot(39, 7), at]));
            assert_eq!(moves_first(&away, RIGHT_DOWN, at), None);
        }
    }

    #[test]
    fn the_spot_beside_stays_in_the_window_and_on_its_line() {
        assert_eq!(beside(spot(0, 0)), spot(1, 0));
        assert_eq!(beside(spot(300, 0)), spot(299, 0));
        assert_eq!(beside(spot(-5, -3)), spot(-4, -3));
    }
}
