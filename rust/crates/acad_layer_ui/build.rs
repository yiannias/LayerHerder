use std::time::{SystemTime, UNIX_EPOCH};

fn main() {
    println!("cargo:rerun-if-env-changed=ACAD_LAYER_UI_BUILD_ID");
    let build_id = std::env::var("ACAD_LAYER_UI_BUILD_ID").unwrap_or_else(|_| {
        SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .expect("system time must be after the Unix epoch")
            .as_millis()
            .to_string()
    });

    println!("cargo:rustc-env=ACAD_LAYER_UI_BUILD_ID={build_id}");

    stamp_build();

    embed_exe_icon();
}

/// Bakes in the branch, commit and build time shown on the title row.
fn stamp_build() {
    let secs = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .expect("system time must be after the Unix epoch")
        .as_secs();
    println!("cargo:rustc-env=BUILD_UNIX_SECS={secs}");

    let commit = git(&["rev-parse", "--short", "HEAD"]);
    println!(
        "cargo:rustc-env=GIT_COMMIT={}",
        commit.as_deref().unwrap_or("unknown")
    );
    // A detached HEAD reports "HEAD", which says nothing, so label it.
    let branch = git(&["rev-parse", "--abbrev-ref", "HEAD"]);
    let branch = match branch.as_deref() {
        Some("HEAD") => "detached",
        Some(name) => name,
        None => "unknown",
    };
    println!("cargo:rustc-env=GIT_BRANCH={branch}");

    // A commit moves the branch's ref and a checkout moves HEAD; either must refresh the stamp.
    // Only paths that exist: Cargo reruns every time for one that does not.
    let branch_ref = git(&["symbolic-ref", "-q", "HEAD"]);
    // "refs" covers a packed branch ref, whose next commit writes a new loose file.
    for name in ["HEAD", "packed-refs", "refs"]
        .into_iter()
        .chain(branch_ref.as_deref())
    {
        if let Some(path) = git(&["rev-parse", "--git-path", name]) {
            if std::path::Path::new(&path).exists() {
                println!("cargo:rerun-if-changed={path}");
            }
        }
    }
}

/// What git answers, or `None` without git or outside a checkout.
fn git(args: &[&str]) -> Option<String> {
    let output = std::process::Command::new("git").args(args).output().ok()?;
    let text = String::from_utf8(output.stdout).ok()?.trim().to_string();
    (output.status.success() && !text.is_empty()).then_some(text)
}

/// Embeds the Layer Herder icon in acad_layer_ui.exe so Explorer and Task
/// Manager show it. Needs the Windows SDK resource compiler; when that is
/// missing the build carries on with a warning and the exe has no icon.
fn embed_exe_icon() {
    println!("cargo:rerun-if-changed=assets/app_icon.ico");
    if std::env::var("CARGO_CFG_TARGET_OS").as_deref() != Ok("windows") {
        return;
    }
    let mut resource = winresource::WindowsResource::new();
    resource.set_icon("assets/app_icon.ico");
    if let Err(error) = resource.compile() {
        println!("cargo:warning=exe icon not embedded: {error}");
    }
}
