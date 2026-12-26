//! The one-line build identity on the title row, so a capture of the window says which binary
//! produced it. Same wording as SpatialDrawingBoard: `branch@commit · built <local time>`.

use spatial_ui_kit::regional_time::{CivilDateTime, RegionalFormat, format_date_time};
use windows_sys::Win32::Foundation::{FILETIME, SYSTEMTIME};
use windows_sys::Win32::System::Time::{FileTimeToSystemTime, SystemTimeToTzSpecificLocalTime};

fn build_line(branch: &str, commit: &str, local_build_time: &str) -> String {
    format!("{branch}@{commit} · built {local_build_time}")
}

/// The line for this binary, with the build time on the person's own clock and in their own
/// date and time style.
pub fn current() -> String {
    let built = env!("BUILD_UNIX_SECS")
        .parse()
        .ok()
        .and_then(local_time)
        .map_or_else(String::new, |at| format_date_time(&at, &RegionalFormat::os()));
    build_line(env!("GIT_BRANCH"), env!("GIT_COMMIT"), &built)
}

/// A UTC Unix time on the local clock, with the daylight saving rule of that moment.
fn local_time(secs: u64) -> Option<CivilDateTime> {
    // Windows counts 100 ns ticks from 1601.
    let ticks = secs.checked_add(11_644_473_600)?.checked_mul(10_000_000)?;
    let file = FILETIME {
        dwLowDateTime: ticks as u32,
        dwHighDateTime: (ticks >> 32) as u32,
    };
    let mut utc = SYSTEMTIME::default();
    let mut local = SYSTEMTIME::default();
    // SAFETY: every pointer is to a live value of the type Windows declares; a null zone means
    // the current one.
    let converted = unsafe {
        FileTimeToSystemTime(&file, &mut utc) != 0
            && SystemTimeToTzSpecificLocalTime(std::ptr::null(), &utc, &mut local) != 0
    };
    converted.then(|| CivilDateTime {
        year: local.wYear.into(),
        month: local.wMonth.into(),
        day: local.wDay.into(),
        hour: local.wHour.into(),
        minute: local.wMinute.into(),
        second: local.wSecond.into(),
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_line_shows_branch_commit_and_build_time() {
        assert_eq!(
            build_line("main", "abc1234", "11/23/2026 5:46 PM"),
            "main@abc1234 · built 11/23/2026 5:46 PM"
        );
    }

    #[test]
    fn a_unix_time_becomes_a_local_date() {
        // 2026-06-15 12:00 UTC: the same day in every zone but the far east of the date line.
        let at = local_time(1_781_524_800).unwrap();
        assert_eq!((at.year, at.month), (2026, 6));
        assert!((15..=16).contains(&at.day), "{at:?}");
    }
}
