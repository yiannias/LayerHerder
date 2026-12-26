//! The guide, in a window of its own, so that it can be read while drawing. Its pages are
//! `docs/help`, in the format of SDB's Help topics, and are built into the program.

use egui::{RichText, Ui};
use spatial_ui_kit::search::{SearchCount, SearchFieldOptions, render_field};

/// The title of the window, which is also how its handle is found.
const TITLE: &str = "Layer Herder Help";
const START: &str = "herd.index";
/// A line longer than this is hard to follow back to the next one.
const PAGE_WIDTH: f32 = 620.0;
const LIST_WIDTH: f32 = 270.0;

/// The pages, in the order of the list.
const PAGES: [&str; 12] = [
    include_str!("../../../../docs/help/index.md"),
    include_str!("../../../../docs/help/01-getting-started.md"),
    include_str!("../../../../docs/help/02-choosing-a-standard.md"),
    include_str!("../../../../docs/help/03-mapping-layers.md"),
    include_str!("../../../../docs/help/04-suggestions-and-memory.md"),
    include_str!("../../../../docs/help/05-apply-and-remember.md"),
    include_str!("../../../../docs/help/06-purging-empty-layers.md"),
    include_str!("../../../../docs/help/07-undo.md"),
    include_str!("../../../../docs/help/08-settings.md"),
    include_str!("../../../../docs/help/09-keyboard-and-mouse.md"),
    include_str!("../../../../docs/help/10-when-something-goes-wrong.md"),
    include_str!("../../../../docs/help/11-about.md"),
];

struct Topic {
    id: &'static str,
    title: &'static str,
    keywords: &'static str,
    related: Vec<&'static str>,
    body: Vec<Block>,
    /// All of the page in small letters, for the search.
    words: String,
}

#[derive(Debug, PartialEq)]
enum Block {
    Heading(&'static str),
    Small(&'static str),
    Text(Vec<Span>),
    /// A list item, with its number or none for a bullet.
    Item(Option<u32>, Vec<Span>),
    Table(Vec<Vec<Vec<Span>>>),
}

#[derive(Debug, PartialEq)]
enum Span {
    Plain(&'static str),
    Bold(&'static str),
    Code(&'static str),
    Link(&'static str, &'static str),
    /// Words, and the web or mail address they open.
    Web(&'static str, &'static str),
}

impl Topic {
    /// Reads one page. A page that is not in the format has no id, which a test finds.
    fn read(page: &'static str) -> Self {
        let mut parts = page.trim_start().splitn(3, "---");
        let (head, body) = (parts.nth(1).unwrap_or(""), parts.next().unwrap_or(""));
        let field = |name: &str| {
            head.lines()
                .find_map(|line| line.strip_prefix(name)?.strip_prefix(':'))
                .map_or("", str::trim)
        };
        let list = |name| field(name).trim_matches(['[', ']']);
        Self {
            id: field("id"),
            title: field("title"),
            keywords: list("keywords"),
            related: list("related")
                .split(',')
                .map(str::trim)
                .filter(|id| !id.is_empty())
                .collect(),
            body: blocks(body),
            words: page.to_lowercase(),
        }
    }

    /// How well it answers a search: 0 for its title, 1 for a keyword, 2 for its text. `None`
    /// when a word is nowhere on the page.
    fn rank(&self, search: &str) -> Option<u8> {
        let search = search.to_lowercase();
        let all = |text: &str| search.split_whitespace().all(|word| text.contains(word));
        if all(&self.title.to_lowercase()) {
            Some(0)
        } else if all(&self.keywords.to_lowercase()) {
            Some(1)
        } else {
            all(&self.words).then_some(2)
        }
    }
}

fn blocks(body: &'static str) -> Vec<Block> {
    let mut out: Vec<Block> = Vec::new();
    for line in body.lines().map(str::trim).filter(|line| !line.is_empty()) {
        if let Some(text) = line.strip_prefix("### ") {
            out.push(Block::Small(text));
        } else if let Some(text) = line.strip_prefix("## ") {
            out.push(Block::Heading(text));
        } else if let Some(text) = line.strip_prefix("- ") {
            out.push(Block::Item(None, spans(text)));
        } else if let Some((number, text)) = numbered(line) {
            out.push(Block::Item(Some(number), spans(text)));
        } else if let Some(row) = line.strip_prefix('|') {
            if row.chars().all(|c| matches!(c, '-' | '|' | ':' | ' ')) {
                continue;
            }
            let row = row.trim_end_matches('|').split('|');
            let row = row.map(|cell| spans(cell.trim())).collect();
            match out.last_mut() {
                Some(Block::Table(rows)) => rows.push(row),
                _ => out.push(Block::Table(vec![row])),
            }
        } else {
            out.push(Block::Text(spans(line)));
        }
    }
    out
}

fn numbered(line: &'static str) -> Option<(u32, &'static str)> {
    let (number, text) = line.split_once(". ")?;
    Some((number.parse().ok()?, text))
}

fn spans(mut text: &'static str) -> Vec<Span> {
    let mut out = Vec::new();
    while !text.is_empty() {
        let marked = ["**", "`", "["]
            .into_iter()
            .filter_map(|mark| Some((text.find(mark)?, mark)))
            .min()
            .and_then(|(at, mark)| Some((at, marked(&text[at..], mark)?)));
        let Some((at, (span, length))) = marked else {
            out.push(Span::Plain(text));
            break;
        };
        if at > 0 {
            out.push(Span::Plain(&text[..at]));
        }
        out.push(span);
        text = &text[at + length..];
    }
    out
}

/// The marked words that `text` starts with, and how long they are with their marks.
fn marked(text: &'static str, mark: &str) -> Option<(Span, usize)> {
    let inside = &text[mark.len()..];
    let close = if mark == "[" { "](" } else { mark };
    let end = inside.find(close)?;
    let words = &inside[..end];
    let length = mark.len() + end + close.len();
    Some(match mark {
        "**" => (Span::Bold(words), length),
        "`" => (Span::Code(words), length),
        _ => {
            let target = &text[length..];
            let target = &target[..target.find(')')?];
            let span = match target.strip_prefix("topic:") {
                Some(id) => Span::Link(words, id),
                None if target.starts_with("https://") || target.starts_with("mailto:") => {
                    Span::Web(words, target)
                }
                None => return None,
            };
            (span, length + target.len() + 1)
        }
    })
}

/// The Help window: which page it shows, and what is searched for.
pub struct Help {
    topics: Vec<Topic>,
    open: bool,
    page: &'static str,
    search: String,
    /// It opened in this frame, or was asked for again.
    to_front: bool,
    /// AutoCAD owns it, so that it stays above AutoCAD as the main window does.
    owned: bool,
    to_top: bool,
    /// Kept, so that the window is not given a new icon in every frame.
    icon: std::sync::Arc<egui::IconData>,
}

impl Default for Help {
    fn default() -> Self {
        Self {
            topics: PAGES.into_iter().map(Topic::read).collect(),
            open: false,
            page: START,
            search: String::new(),
            to_front: false,
            owned: false,
            to_top: false,
            icon: std::sync::Arc::new(crate::app_icon()),
        }
    }
}

impl Help {
    /// Opens it on the page it had, or brings it to the front.
    pub fn open(&mut self) {
        self.owned &= self.open;
        self.open = true;
        self.to_front = true;
    }

    /// Draws it, in a window of its own. Call it in every frame.
    pub fn show(&mut self, ctx: &egui::Context, owner: Option<isize>) {
        if !self.open {
            return;
        }
        let id = egui::ViewportId::from_hash_of("layer_herder_help");
        let builder = egui::ViewportBuilder::default()
            .with_title(TITLE)
            .with_icon(self.icon.clone())
            .with_inner_size([920.0, 680.0])
            .with_min_inner_size([560.0, 320.0]);
        ctx.show_viewport_immediate(id, builder, |ui, _| {
            let ctx = ui.ctx().clone();
            if !self.owned {
                self.owned = true;
                if let (Some(window), Some(owner)) = (own_window(TITLE), owner) {
                    // Without an owner it may go behind AutoCAD, and still works.
                    let _ = acad_bridge::owner::attach_to_owner(window, owner);
                }
            }
            if std::mem::take(&mut self.to_front) {
                // Windows does not bring a minimized window forward.
                ctx.send_viewport_cmd(egui::ViewportCommand::Minimized(false));
                ctx.send_viewport_cmd(egui::ViewportCommand::Focus);
            }
            if ctx.input(|input| input.key_pressed(egui::Key::Escape)) {
                self.escape();
            }
            if ctx.input(|input| input.viewport().close_requested()) {
                self.open = false;
            }
            if !self.open {
                // Else the keyboard would go to AutoCAD, which owns both windows.
                ctx.send_viewport_cmd_to(egui::ViewportId::ROOT, egui::ViewportCommand::Focus);
            }
            self.contents(ui);
        });
    }

    /// Clears the search first, and then closes the window.
    fn escape(&mut self) {
        if self.search.is_empty() {
            self.open = false;
        } else {
            self.search.clear();
        }
    }

    fn contents(&mut self, ui: &mut Ui) {
        let fill = ui.visuals().panel_fill;
        let frame = egui::Frame::NONE.fill(fill).inner_margin(16.0);
        egui::CentralPanel::default().frame(frame).show(ui, |ui| {
            let height = ui.available_height();
            ui.horizontal_top(|ui| {
                ui.allocate_ui_with_layout(
                    egui::vec2(LIST_WIDTH, height),
                    egui::Layout::top_down(egui::Align::Min),
                    |ui| self.list(ui),
                );
                ui.add_space(16.0);
                ui.allocate_ui_with_layout(
                    egui::vec2(ui.available_width(), height),
                    egui::Layout::top_down(egui::Align::Min),
                    |ui| self.page(ui),
                );
            });
        });
    }

    /// The pages, or while something is searched for, the ones that have it, best first.
    fn list(&mut self, ui: &mut Ui) {
        let field = render_field(
            ui,
            &mut self.search,
            SearchFieldOptions {
                hint: "Search the guide",
                count: SearchCount::Hidden,
                height: 26.0,
            },
        );
        ui.add_space(10.0);
        let found = self.found();
        if field.changed && !self.search.trim().is_empty() {
            if let Some(first) = found.first() {
                self.go(first);
            }
        }
        egui::ScrollArea::vertical()
            .id_salt("help_list")
            .auto_shrink(false)
            .show(ui, |ui| {
                if found.is_empty() {
                    ui.label(RichText::new("No page has those words.").weak());
                }
                ui.spacing_mut().item_spacing.y = 2.0;
                for id in found {
                    let title = self.topic(id).map_or("", |topic| topic.title);
                    let row = egui::Button::selectable(self.page == id, title)
                        .min_size(egui::vec2(ui.available_width(), 26.0))
                        .truncate()
                        .right_text("");
                    if ui.add(row).clicked() {
                        self.go(id);
                    }
                }
            });
    }

    fn found(&self) -> Vec<&'static str> {
        let mut found: Vec<_> = self
            .topics
            .iter()
            .filter_map(|topic| Some((topic.rank(&self.search)?, topic.id)))
            .collect();
        // The sort keeps the pages' own order where the rank is the same.
        found.sort_by_key(|(rank, _)| *rank);
        found.into_iter().map(|(_, id)| id).collect()
    }

    fn topic(&self, id: &str) -> Option<&Topic> {
        self.topics.iter().find(|topic| topic.id == id)
    }

    fn go(&mut self, id: &str) {
        if let Some(id) = self.topic(id).map(|topic| topic.id) {
            self.to_top = id != self.page;
            self.page = id;
        }
    }

    fn page(&mut self, ui: &mut Ui) {
        let mut scroll = egui::ScrollArea::vertical()
            .id_salt("help_page")
            .auto_shrink(false);
        if std::mem::take(&mut self.to_top) {
            scroll = scroll.vertical_scroll_offset(0.0);
        }
        let mut next = None;
        scroll.show(ui, |ui| {
            ui.set_max_width(PAGE_WIDTH.min(ui.available_width() - 12.0));
            ui.spacing_mut().item_spacing.y = 8.0;
            // Plain text is dim in the app's dark look, which tires the eye over a whole page.
            let text = ui.visuals().text_color();
            let strong = ui.visuals().strong_text_color();
            ui.visuals_mut().widgets.noninteractive.fg_stroke.color =
                text.lerp_to_gamma(strong, 0.5);
            let Some(topic) = self.topic(self.page) else {
                return;
            };
            ui.label(RichText::new(topic.title).size(22.0).strong());
            ui.add_space(4.0);
            for (at, block) in topic.body.iter().enumerate() {
                draw(ui, block, at, &mut next);
            }
            // The start page lists them all itself.
            if topic.id != START && !topic.related.is_empty() {
                ui.add_space(10.0);
                ui.label(RichText::new("See Also").size(17.0).strong());
                for id in &topic.related {
                    if let Some(topic) = self.topic(id) {
                        if ui.link(topic.title).clicked() {
                            next = Some(topic.id);
                        }
                    }
                }
            }
            ui.add_space(24.0);
        });
        if let Some(id) = next {
            self.go(id);
        }
    }
}

fn draw(ui: &mut Ui, block: &Block, at: usize, next: &mut Option<&'static str>) {
    match block {
        Block::Heading(text) => {
            ui.add_space(10.0);
            ui.label(RichText::new(*text).size(17.0).strong());
        }
        Block::Small(text) => {
            ui.add_space(4.0);
            ui.label(RichText::new(*text).size(15.0).strong());
        }
        Block::Text(spans) => words(ui, spans, next),
        Block::Item(number, spans) => {
            ui.horizontal_top(|ui| {
                ui.spacing_mut().item_spacing.x = 0.0;
                let mark = number.map_or_else(|| "•".to_owned(), |n| format!("{n}."));
                let size = egui::vec2(24.0, ui.text_style_height(&egui::TextStyle::Body));
                ui.allocate_ui_with_layout(
                    size,
                    egui::Layout::right_to_left(egui::Align::Min),
                    |ui| {
                        ui.add_space(8.0);
                        ui.label(RichText::new(mark).weak());
                    },
                );
                ui.vertical(|ui| words(ui, spans, next));
            });
        }
        Block::Table(rows) => {
            let columns = rows.first().map_or(1, Vec::len).max(1);
            let gap = 16.0;
            let width = (ui.available_width() - gap * (columns - 1) as f32) / columns as f32;
            egui::Grid::new(("help_table", at))
                .num_columns(columns)
                .striped(true)
                .min_col_width(width)
                .max_col_width(width)
                .spacing([gap, 8.0])
                .show(ui, |ui| {
                    for (at, row) in rows.iter().enumerate() {
                        for cell in row {
                            ui.vertical(|ui| {
                                if at == 0 {
                                    ui.visuals_mut().override_text_color =
                                        Some(ui.visuals().strong_text_color());
                                }
                                words(ui, cell, next);
                            });
                        }
                        ui.end_row();
                    }
                });
        }
    }
}

fn words(ui: &mut Ui, spans: &[Span], next: &mut Option<&'static str>) {
    ui.horizontal_wrapped(|ui| {
        ui.spacing_mut().item_spacing = egui::vec2(0.0, 4.0);
        // A row as high as its text, so that a list's number is level with it.
        ui.spacing_mut().interact_size.y = 0.0;
        for span in spans {
            match span {
                Span::Plain(text) => {
                    ui.label(*text);
                }
                Span::Bold(text) => {
                    ui.label(RichText::new(*text).strong());
                }
                Span::Code(text) => {
                    ui.label(RichText::new(*text).code());
                }
                Span::Link(text, id) => {
                    if ui.link(*text).clicked() {
                        *next = Some(id);
                    }
                }
                Span::Web(text, url) => {
                    ui.hyperlink_to(*text, *url);
                }
            }
        }
    });
}

/// This thread's own window with this title.
fn own_window(title: &str) -> Option<isize> {
    struct Search {
        title: Vec<u16>,
        found: Option<isize>,
    }
    #[link(name = "kernel32")]
    unsafe extern "system" {
        fn GetCurrentThreadId() -> u32;
    }
    #[link(name = "user32")]
    unsafe extern "system" {
        fn EnumThreadWindows(
            thread: u32,
            each: unsafe extern "system" fn(isize, isize) -> i32,
            search: isize,
        ) -> i32;
        fn GetWindowTextW(window: isize, text: *mut u16, max: i32) -> i32;
    }
    unsafe extern "system" fn each(window: isize, search: isize) -> i32 {
        let mut text = [0u16; 128];
        // SAFETY: `search` is the one below, which outlives the walk, and `text` is as long as
        // it says.
        unsafe {
            let search = &mut *(search as *mut Search);
            let length = GetWindowTextW(window, text.as_mut_ptr(), text.len() as i32);
            if text[..length.max(0) as usize] == search.title[..] {
                search.found = Some(window);
                return 0;
            }
        }
        1
    }
    let mut search = Search {
        title: title.encode_utf16().collect(),
        found: None,
    };
    // SAFETY: `each` has the form Windows asks for, and is done with `search` when this returns.
    unsafe { EnumThreadWindows(GetCurrentThreadId(), each, &raw mut search as isize) };
    search.found
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_page_is_here_and_every_link_leads_to_one() {
        let folder = concat!(env!("CARGO_MANIFEST_DIR"), "/../../../docs/help");
        let files = std::fs::read_dir(folder).unwrap();
        let files = files.filter(|file| file.as_ref().unwrap().file_name() != "README.md");
        assert_eq!(files.count(), PAGES.len(), "a page is missing in PAGES");

        let help = Help::default();
        fn links(spans: &[Span]) -> impl Iterator<Item = &'static str> + '_ {
            spans.iter().filter_map(|span| match span {
                Span::Link(_, id) => Some(*id),
                _ => None,
            })
        }
        for topic in &help.topics {
            assert!(!topic.id.is_empty() && !topic.title.is_empty() && !topic.body.is_empty());
            let same = help.topics.iter().filter(|other| other.id == topic.id);
            assert_eq!(same.count(), 1, "{} is there twice", topic.id);
            let mut ids = topic.related.clone();
            for block in &topic.body {
                match block {
                    Block::Text(spans) | Block::Item(_, spans) => ids.extend(links(spans)),
                    Block::Table(rows) => {
                        let columns = rows[0].len();
                        assert!(rows.iter().all(|row| row.len() == columns), "{}", topic.id);
                        ids.extend(rows.iter().flatten().flat_map(|cell| links(cell)));
                    }
                    Block::Heading(_) | Block::Small(_) => {}
                }
            }
            for id in ids {
                assert!(help.topic(id).is_some(), "{} links to {id}", topic.id);
            }
        }
    }

    #[test]
    fn marks_become_words() {
        assert_eq!(
            spans("Press **F1**, type `A-B`, or see [Undo](topic:herd.undo)."),
            [
                Span::Plain("Press "),
                Span::Bold("F1"),
                Span::Plain(", type "),
                Span::Code("A-B"),
                Span::Plain(", or see "),
                Span::Link("Undo", "herd.undo"),
                Span::Plain("."),
            ]
        );
        // A mark with no end is only a letter.
        assert_eq!(spans("2 ** 3"), [Span::Plain("2 ** 3")]);
        assert_eq!(
            blocks("## A\n\n1. b\n- c\n\n| d | e |\n|---|---|\n| f | |\n"),
            [
                Block::Heading("A"),
                Block::Item(Some(1), vec![Span::Plain("b")]),
                Block::Item(None, vec![Span::Plain("c")]),
                Block::Table(vec![
                    vec![vec![Span::Plain("d")], vec![Span::Plain("e")]],
                    vec![vec![Span::Plain("f")], vec![]],
                ]),
            ]
        );
    }

    #[test]
    fn a_web_link_opens_in_the_browser() {
        let url = "https://github.com/yiannias/LayerHerder";
        assert_eq!(spans("[GitHub](https://github.com/yiannias/LayerHerder)"), [
            Span::Web("GitHub", url),
        ]);
        let help = Help::default();
        let about = help.topic("herd.about").unwrap();
        let link = |block: &Block| matches!(block, Block::Text(spans) if spans.iter()
            .any(|span| matches!(span, Span::Web(_, to) if *to == url)));
        assert!(about.body.iter().any(link));
        // Without this feature egui only logs a warning when a link is clicked.
        let manifest = include_str!("../Cargo.toml");
        let eframe = manifest.lines().find(|line| line.starts_with("eframe")).unwrap();
        assert!(eframe.contains("\"links\""), "{eframe}");

        // A click on the link asks for the address.
        let ctx = egui::Context::default();
        let mut next = None;
        let mut frame = |events| {
            let input = egui::RawInput { events, ..Default::default() };
            let mut rect = egui::Rect::NOTHING;
            let mut output = ctx.run_ui(input, |ui| {
                words(ui, &spans("[GitHub](https://github.com/yiannias/LayerHerder)"), &mut next);
                rect = ui.min_rect();
            });
            output.textures_delta.clear();
            (rect, output.platform_output.commands)
        };
        let at = frame(vec![]).0.left_center() + egui::vec2(4.0, 0.0);
        let button = |pressed| egui::Event::PointerButton {
            pos: at,
            button: egui::PointerButton::Primary,
            pressed,
            modifiers: Default::default(),
        };
        frame(vec![egui::Event::PointerMoved(at), button(true)]);
        let commands = frame(vec![button(false)]).1;
        assert!(commands.iter().any(|command| matches!(
            command,
            egui::OutputCommand::OpenUrl(open) if open.url == url
        )), "{commands:?}");
    }

    #[test]
    fn a_search_puts_titles_first() {
        let mut help = Help::default();
        assert_eq!(help.found()[0], START);
        assert_eq!(help.found().len(), PAGES.len());
        help.search = "Purging".into();
        assert_eq!(help.found()[0], "herd.purge");
        // A keyword, and then words from the text.
        help.search = "locked".into();
        assert_eq!(help.found()[0], "herd.troubleshooting");
        help.search = "zebra".into();
        assert!(help.found().is_empty());
    }

    #[test]
    fn escape_clears_the_search_and_then_closes() {
        let mut help = Help::default();
        help.open();
        help.search = "memory".into();
        help.escape();
        assert!(help.open && help.search.is_empty());
        help.escape();
        assert!(!help.open);
    }

    #[test]
    fn every_page_draws() {
        let ctx = egui::Context::default();
        let mut help = Help::default();
        for id in help.found() {
            help.go(id);
            let mut output = ctx.run_ui(egui::RawInput::default(), |ui| help.contents(ui));
            output.textures_delta.clear();
            assert!(output.shapes.len() > 10, "{id}");
        }
    }
}
