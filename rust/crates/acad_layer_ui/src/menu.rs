//! The right-click menus, as Windows draws them. The mapping editor says what is in one, and
//! hears what was chosen. Ported from Hatch Manager.

const MF_GRAYED: u32 = 0x1;
const MF_CHECKED: u32 = 0x8;
const MF_SEPARATOR: u32 = 0x800;
const TPM_RIGHTBUTTON: u32 = 0x2;
const TPM_NONOTIFY: u32 = 0x80;
const TPM_RETURNCMD: u32 = 0x100;
const ERROR_POPUP_ALREADY_ACTIVE: i32 = 1446;

#[repr(C)]
struct Point {
    x: i32,
    y: i32,
}

#[link(name = "kernel32")]
unsafe extern "system" {
    fn SetLastError(code: u32);
}

#[link(name = "user32")]
unsafe extern "system" {
    fn CreatePopupMenu() -> isize;
    fn AppendMenuW(menu: isize, flags: u32, id: usize, text: *const u16) -> i32;
    fn DestroyMenu(menu: isize) -> i32;
    fn ClientToScreen(window: isize, point: *mut Point) -> i32;
    fn TrackPopupMenuEx(
        menu: isize,
        flags: u32,
        x: i32,
        y: i32,
        window: isize,
        params: *const core::ffi::c_void,
    ) -> i32;
}

/// One line of a menu.
#[derive(Debug, Clone, PartialEq)]
pub enum Item<A> {
    Action {
        action: A,
        label: String,
        checked: bool,
        enabled: bool,
    },
    Separator,
}

/// A menu to show, at `position` in the window's points.
#[derive(Debug, Clone)]
pub struct Request<A> {
    pub position: egui::Pos2,
    pub items: Vec<Item<A>>,
}

/// Shows the menu and waits for the choice, as every Windows menu does. `None` when nothing was
/// chosen. Call it on the window's own thread, between two frames.
pub fn show<A: Clone>(
    window: isize,
    pixels_per_point: f32,
    request: &Request<A>,
) -> Result<Option<A>, String> {
    let menu = Menu::new()?;
    let actions = menu.fill(&request.items)?;
    let mut at = Point {
        x: (request.position.x * pixels_per_point).round() as i32,
        y: (request.position.y * pixels_per_point).round() as i32,
    };
    // SAFETY: `window` is this thread's own window, `at` outlives the call, and `menu` lives
    // until the end of this function.
    let id = unsafe {
        if ClientToScreen(window, &mut at) == 0 {
            return Err(failure("placed"));
        }
        SetLastError(0);
        TrackPopupMenuEx(
            menu.0,
            TPM_RETURNCMD | TPM_NONOTIFY | TPM_RIGHTBUTTON,
            at.x,
            at.y,
            window,
            std::ptr::null(),
        )
    };
    // Zero is no choice, or a menu that never opened. Other errors may be left from what the
    // window did while the menu was open, so only this one counts.
    if id == 0 && std::io::Error::last_os_error().raw_os_error() == Some(ERROR_POPUP_ALREADY_ACTIVE)
    {
        return Err(failure("shown"));
    }
    Ok(chosen(&actions, id))
}

/// The action with this number. Zero is no choice, so the first action is number one.
fn chosen<A: Clone>(actions: &[A], id: i32) -> Option<A> {
    let index = usize::try_from(id).ok()?.checked_sub(1)?;
    actions.get(index).cloned()
}

fn failure(what: &str) -> String {
    let error = std::io::Error::last_os_error();
    format!("The menu could not be {what}. {error}")
}

/// A menu that is gone when this is. Windows takes the menus inside it along.
struct Menu(isize);

impl Drop for Menu {
    fn drop(&mut self) {
        // SAFETY: this is the only owner of the menu.
        unsafe { DestroyMenu(self.0) };
    }
}

impl Menu {
    fn new() -> Result<Self, String> {
        // SAFETY: it takes nothing, and answers zero when it fails.
        match unsafe { CreatePopupMenu() } {
            0 => Err(failure("made")),
            menu => Ok(Self(menu)),
        }
    }

    /// Adds the items, and answers with their actions in the order of their numbers.
    fn fill<A: Clone>(&self, items: &[Item<A>]) -> Result<Vec<A>, String> {
        let mut actions = Vec::new();
        for item in items {
            match item {
                Item::Action {
                    action,
                    label,
                    checked,
                    enabled,
                } => {
                    actions.push(action.clone());
                    let flags = if *checked { MF_CHECKED } else { 0 }
                        | if *enabled { 0 } else { MF_GRAYED };
                    self.append(flags, actions.len(), &plain(label))?;
                }
                Item::Separator => self.append(MF_SEPARATOR, 0, "")?,
            }
        }
        Ok(actions)
    }

    fn append(&self, flags: u32, id: usize, label: &str) -> Result<(), String> {
        let wide: Vec<u16> = label.encode_utf16().chain([0]).collect();
        // SAFETY: `wide` ends in a zero and outlives the call, which copies it.
        match unsafe { AppendMenuW(self.0, flags, id, wide.as_ptr()) } {
            0 => Err(failure("filled")),
            _ => Ok(()),
        }
    }
}

/// Windows underlines the letter after a single `&`.
fn plain(label: &str) -> String {
    label.replace('&', "&&")
}

#[cfg(test)]
mod tests {
    use super::*;

    // These read a menu that was made. None of them shows one.
    #[link(name = "user32")]
    unsafe extern "system" {
        fn GetMenuItemCount(menu: isize) -> i32;
        fn GetMenuItemID(menu: isize, position: i32) -> u32;
        fn GetMenuState(menu: isize, item: u32, flags: u32) -> u32;
        fn GetMenuStringW(menu: isize, item: u32, text: *mut u16, max: i32, flags: u32) -> i32;
    }
    const MF_BYPOSITION: u32 = 0x400;

    #[test]
    fn a_menu_has_its_items_marks_and_a_choice_finds_its_action() {
        let item = |action, label: &str, checked, enabled| Item::Action {
            action,
            label: label.to_string(),
            checked,
            enabled,
        };
        let items = [
            item(7, "Un-match", false, false),
            Item::Separator,
            item(8, "Walls & Doors", true, true),
        ];
        let menu = Menu::new().unwrap();
        let actions = menu.fill(&items).unwrap();
        let mut text = [0u16; 64];
        // SAFETY: the menu is alive to the end of the test, and `text` is as long as it says.
        unsafe {
            assert_eq!(GetMenuItemCount(menu.0), 3);
            assert_eq!(
                GetMenuState(menu.0, 0, MF_BYPOSITION) & MF_GRAYED,
                MF_GRAYED
            );
            assert_eq!(GetMenuState(menu.0, 2, MF_BYPOSITION) & MF_GRAYED, 0);
            assert_eq!(GetMenuState(menu.0, 0, MF_BYPOSITION) & MF_CHECKED, 0);
            assert_eq!(
                GetMenuState(menu.0, 2, MF_BYPOSITION) & MF_CHECKED,
                MF_CHECKED
            );
            let length = GetMenuStringW(menu.0, 2, text.as_mut_ptr(), 64, MF_BYPOSITION);
            assert_eq!(
                String::from_utf16_lossy(&text[..length as usize]),
                "Walls && Doors"
            );
            for (position, action) in [(0, 7), (2, 8)] {
                let id = GetMenuItemID(menu.0, position) as i32;
                assert_eq!(chosen(&actions, id), Some(action));
            }
        }
        assert_eq!(chosen(&actions, 0), None);
        assert_eq!(chosen(&actions, 99), None);
    }
}
