# Layer Herder Guide (Format)

The window shows these pages offline, as its F1 Help. They use the format of SDB's Help topics, as Hatch Manager's guide does.

- One topic is one file, with `id`, `title`, `commands`, `keywords`, and `related` at the top. An id never changes: links use it.
- Files sort by name. A new file also needs a line in `rust/crates/acad_layer_ui/src/help.rs`; a test finds a page that is missing there.
- Markdown in use: `##` and `###` headings, paragraphs, `**bold**`, `` `code` ``, numbered lists, bullets, tables, and links such as `[Undo](topic:herd.undo)`. A link to an `https:` or `mailto:` address opens outside the app. No pictures, no HTML, and no lists inside lists.
- Describe only what the app does today. Title Case headings, plain short words, Oxford commas, and no em dashes.
