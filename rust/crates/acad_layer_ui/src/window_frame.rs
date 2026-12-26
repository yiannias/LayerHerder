//! The frame the window draws itself, in place of Windows' title bar: the kit's title row with
//! its Help button, the edges that resize, and room for a taskbar that hides itself.

use spatial_ui_kit::title_bar::{TitleAlign, TitleBar, TitleBarStyle, title_bar_with_help};
use spatial_ui_kit::window_edges::{WindowEdgeStyle, resize_edges};

/// How high the title row is. Nothing else in the window may cover it.
pub const TITLE_HEIGHT: f32 = 32.0;
const BUTTON_WIDTH: f32 = 44.0;
const ICON_SIZE: f32 = 18.0;

/// The title bar's outline sheep, square RGBA, from scripts/generate-brand-assets.py.
const ICON_MASTER: &[u8] = include_bytes!("../assets/title_icon_144.rgba");
const ICON_MASTER_SIDE: usize = 144;

/// How many screen pixels the title bar's icon covers on a side.
pub fn icon_pixels(pixels_per_point: f32) -> usize {
    ((ICON_SIZE * pixels_per_point).round() as usize).clamp(1, ICON_MASTER_SIDE)
}

/// The icon at exactly `side` pixels, so the screen never has to scale it. Each pixel is the
/// average of the part of the master it covers. The master is one color, so only its alpha
/// differs from pixel to pixel.
pub fn icon_image(side: usize) -> egui::ColorImage {
    let [red, green, blue] = [ICON_MASTER[0], ICON_MASTER[1], ICON_MASTER[2]];
    let step = ICON_MASTER_SIDE as f32 / side as f32;
    // How much of master pixel `at` lies under pixel `of`.
    let cover = |at: usize, of: usize| {
        let (from, to) = (of as f32 * step, (of + 1) as f32 * step);
        (to.min(at as f32 + 1.0) - from.max(at as f32)).max(0.0)
    };
    let under = |of: usize| {
        let end = (((of + 1) as f32 * step).ceil() as usize).min(ICON_MASTER_SIDE);
        (of as f32 * step) as usize..end
    };
    let mut rgba = Vec::with_capacity(side * side * 4);
    for y in 0..side {
        for x in 0..side {
            let mut alpha = 0.0;
            for row in under(y) {
                for column in under(x) {
                    let value = ICON_MASTER[(row * ICON_MASTER_SIDE + column) * 4 + 3];
                    alpha += f32::from(value) * cover(row, y) * cover(column, x);
                }
            }
            let alpha = (alpha / (step * step)).round() as u8;
            rgba.extend([red, green, blue, alpha]);
        }
    }
    egui::ColorImage::from_rgba_unmultiplied([side, side], &rgba)
}

/// What was asked for on the title row.
#[derive(Default)]
pub struct Asked {
    /// The circled "i".
    pub help: bool,
    /// A right click on the row: where Windows' own window menu belongs.
    pub window_menu: Option<egui::Pos2>,
}

/// Draws the title row. Call it before anything else takes room in the window. The row's
/// buttons minimize, maximize and close by themselves; closing asks the window as Windows does.
pub fn title_row(
    ui: &mut egui::Ui,
    icon: Option<&egui::TextureHandle>,
    build_line: &str,
) -> Asked {
    let bar = TitleBar {
        id_salt: "layer_herder",
        style: TitleBarStyle {
            height: TITLE_HEIGHT,
            icon_size: ICON_SIZE,
            icon_gap_before: 6.0,
            button_width: BUTTON_WIDTH,
            ..Default::default()
        },
        icon,
        title: "Layer Herder",
        unsaved: false,
        secondary: build_line,
        auto_hide: false,
        switches: None,
    };
    // No menus: they end where they would have started.
    let drawn = title_bar_with_help(ui, bar, TitleAlign::Center, |ui, _| ui.cursor().left());
    let window_menu = drawn.title_bar.row.and_then(|row| {
        let at = ui.input(|input| {
            (input.pointer.secondary_clicked())
                .then(|| input.pointer.interact_pos())
                .flatten()
        })?;
        // Not on the four buttons.
        (row.contains(at) && at.x < row.right() - 4.0 * BUTTON_WIDTH).then_some(at)
    });
    Asked {
        help: drawn.help_clicked,
        window_menu,
    }
}

/// The edges and corners that resize the window, all eight. Call it after everything else, so
/// that the resize pointer wins at the edge. Does nothing while the window is maximized.
pub fn resize_borders(ctx: &egui::Context) {
    resize_edges(ctx, &WindowEdgeStyle::sketch_pad());
}

#[repr(C)]
#[derive(Clone, Copy)]
struct Rect {
    left: i32,
    top: i32,
    right: i32,
    bottom: i32,
}

/// How much of the screen's edge a maximized window leaves to a hidden taskbar, so that the
/// mouse can still reach it.
const HIDDEN_TASKBAR_ROOM: i32 = 2;

/// Takes the room off each side that has a hidden taskbar. The sides are in Windows' order:
/// left, top, right, bottom.
fn leave_room(rect: &mut Rect, hidden: [bool; 4]) {
    let room = |side: bool| if side { HIDDEN_TASKBAR_ROOM } else { 0 };
    rect.left += room(hidden[0]);
    rect.top += room(hidden[1]);
    rect.right -= room(hidden[2]);
    rect.bottom -= room(hidden[3]);
}

/// For `WM_NCCALCSIZE`, after winit has answered it. winit keeps a maximized window without a
/// title bar inside the work area, which is the whole screen when the taskbar hides itself; the
/// window would then cover the edge that brings the taskbar back. Windows' own frame does not.
///
/// # Safety
/// `window` is a window of this thread, and `lparam` is that message's, with `wparam` not zero.
pub unsafe fn keep_hidden_taskbar_reachable(window: isize, lparam: isize) {
    #[repr(C)]
    struct MonitorInfo {
        size: u32,
        monitor: Rect,
        work: Rect,
        flags: u32,
    }
    #[repr(C)]
    struct AppBarData {
        size: u32,
        window: isize,
        message: u32,
        edge: u32,
        rect: Rect,
        lparam: isize,
    }
    #[link(name = "user32")]
    unsafe extern "system" {
        fn IsZoomed(window: isize) -> i32;
        fn MonitorFromRect(rect: *const Rect, flags: u32) -> isize;
        fn GetMonitorInfoW(monitor: isize, info: *mut MonitorInfo) -> i32;
    }
    #[link(name = "shell32")]
    unsafe extern "system" {
        fn SHAppBarMessage(message: u32, data: *mut AppBarData) -> usize;
    }
    const MONITOR_DEFAULTTONEAREST: u32 = 2;
    const ABM_GETAUTOHIDEBAREX: u32 = 0x0B;

    // SAFETY: with `wparam` not zero, `lparam` points to parameters that start with the
    // window's rectangle. The structures are as Windows declares them, with their sizes set.
    unsafe {
        if IsZoomed(window) == 0 {
            return;
        }
        let rect = &mut *(lparam as *mut Rect);
        let mut info: MonitorInfo = std::mem::zeroed();
        info.size = size_of::<MonitorInfo>() as u32;
        if GetMonitorInfoW(MonitorFromRect(rect, MONITOR_DEFAULTTONEAREST), &mut info) == 0 {
            return;
        }
        let hidden = [0, 1, 2, 3].map(|edge| {
            let mut data: AppBarData = std::mem::zeroed();
            data.size = size_of::<AppBarData>() as u32;
            data.edge = edge;
            data.rect = info.monitor;
            SHAppBarMessage(ABM_GETAUTOHIDEBAREX, &mut data) != 0
        });
        leave_room(rect, hidden);
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use egui::{Event, PointerButton, Pos2, Vec2, ViewportCommand, pos2};

    const WIDTH: f32 = 800.0;

    fn frame(ctx: &egui::Context, events: Vec<Event>) -> (Asked, Vec<ViewportCommand>, f32) {
        let input = egui::RawInput {
            screen_rect: Some(egui::Rect::from_min_size(Pos2::ZERO, Vec2::new(WIDTH, 600.0))),
            events,
            ..Default::default()
        };
        let mut asked = Asked::default();
        let mut below = 0.0;
        let mut output = ctx.run_ui(input, |ui| {
            asked = title_row(ui, None, "");
            below = ui.available_rect_before_wrap().top();
        });
        output.textures_delta.clear();
        let commands = output
            .viewport_output
            .remove(&egui::ViewportId::ROOT)
            .map_or_else(Vec::new, |viewport| viewport.commands);
        (asked, commands, below)
    }

    fn button(at: Pos2, button: PointerButton, pressed: bool) -> Event {
        Event::PointerButton {
            pos: at,
            button,
            pressed,
            modifiers: Default::default(),
        }
    }

    /// Clicks, and gives what the release asked for and sent.
    fn click(at: Pos2, with: PointerButton) -> (Asked, Vec<ViewportCommand>) {
        let ctx = egui::Context::default();
        frame(&ctx, vec![]);
        frame(&ctx, vec![Event::PointerMoved(at), button(at, with, true)]);
        let (asked, commands, _) = frame(&ctx, vec![button(at, with, false)]);
        (asked, commands)
    }

    /// The middle of a button, counted from the right: close is 0.
    fn at_button(from_right: f32) -> Pos2 {
        pos2(WIDTH - (from_right + 0.5) * BUTTON_WIDTH, TITLE_HEIGHT / 2.0)
    }

    #[test]
    fn the_row_takes_its_height_from_the_window() {
        let ctx = egui::Context::default();
        let below = frame(&ctx, vec![]).2;
        assert!((TITLE_HEIGHT..TITLE_HEIGHT + 2.0).contains(&below), "{below}");
    }

    #[test]
    fn the_buttons_are_help_minimize_maximize_and_close() {
        let left = PointerButton::Primary;
        let (asked, commands) = click(at_button(3.0), left);
        assert!(asked.help && commands.is_empty(), "{commands:?}");
        let (asked, commands) = click(at_button(2.0), left);
        assert!(!asked.help);
        assert!(commands.contains(&ViewportCommand::Minimized(true)), "{commands:?}");
        let commands = click(at_button(1.0), left).1;
        assert!(commands.contains(&ViewportCommand::Maximized(true)), "{commands:?}");
        // The same request as Windows' own close button, so the window can still refuse it.
        let commands = click(at_button(0.0), left).1;
        assert!(commands.contains(&ViewportCommand::Close), "{commands:?}");
    }

    #[test]
    fn the_empty_row_drags_and_double_clicks() {
        let ctx = egui::Context::default();
        let from = pos2(100.0, 16.0);
        let left = PointerButton::Primary;
        frame(&ctx, vec![]);
        frame(&ctx, vec![Event::PointerMoved(from), button(from, left, true)]);
        let to = from + egui::vec2(40.0, 0.0);
        let commands = frame(&ctx, vec![Event::PointerMoved(to)]).1;
        assert!(commands.contains(&ViewportCommand::StartDrag), "{commands:?}");

        let ctx = egui::Context::default();
        frame(&ctx, vec![]);
        frame(&ctx, vec![Event::PointerMoved(from), button(from, left, true)]);
        frame(&ctx, vec![button(from, left, false)]);
        frame(&ctx, vec![button(from, left, true)]);
        let commands = frame(&ctx, vec![button(from, left, false)]).1;
        assert!(commands.contains(&ViewportCommand::Maximized(true)), "{commands:?}");
    }

    #[test]
    fn a_right_click_on_the_row_asks_for_the_window_menu() {
        let right = PointerButton::Secondary;
        let at = pos2(100.0, 16.0);
        assert_eq!(click(at, right).0.window_menu, Some(at));
        assert_eq!(click(at_button(0.0), right).0.window_menu, None);
        assert_eq!(click(pos2(100.0, 200.0), right).0.window_menu, None);
    }

    #[test]
    fn the_icon_is_made_at_the_screens_own_pixels() {
        assert_eq!(ICON_MASTER.len(), ICON_MASTER_SIDE * ICON_MASTER_SIDE * 4);
        for (scale, side) in [(1.0, 18), (1.5, 27), (2.0, 36)] {
            assert_eq!(icon_pixels(scale), side);
            let image = icon_image(side);
            assert_eq!(image.size, [side, side]);
            // Transparent around the sheep, solid in it.
            assert_eq!(image.pixels[0].a(), 0);
            assert!(image.pixels.iter().any(|pixel| pixel.a() == 255));
        }
    }

    #[test]
    fn a_hidden_taskbar_keeps_its_edge() {
        let mut rect = Rect {
            left: 0,
            top: 0,
            right: 1920,
            bottom: 1080,
        };
        leave_room(&mut rect, [false; 4]);
        assert_eq!((rect.left, rect.top, rect.right, rect.bottom), (0, 0, 1920, 1080));
        leave_room(&mut rect, [false, false, false, true]);
        assert_eq!((rect.left, rect.top, rect.right, rect.bottom), (0, 0, 1920, 1078));
        leave_room(&mut rect, [true, true, true, false]);
        assert_eq!((rect.left, rect.top, rect.right, rect.bottom), (2, 2, 1918, 1078));
    }
}
