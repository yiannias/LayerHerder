# Kit Refresh

Built and tested as a debug build on branch `herd/kit-refresh`. Not yet run in AutoCAD.

## What Changed

- SpatialUiKit moved from `70d5d3b` to `2ad93e8`, the version SDB uses.
- Three controls now use the kit's standard parts:
  - The Node / Column switch.
  - The match confidence slider (under Heuristic Match).
  - The node columns slider (bottom bar).
- Nothing changed in the single window workflow, the features, or the link to AutoCAD.

## Before and After

| | Old Pin | New Pin |
|---|---|---|
| Libraries | 58 passed, 1 ignored | 58 passed, 1 ignored |
| Editor | Did not compile (egui 0.35 in the kit, 0.37 in the editor) | 115 passed |

Clippy finishes with no errors. Its warnings are style notes in code this change did not write.

## What Will Look Different

- Node / Column is a smaller, squared segmented switch instead of the large pill with a blue thumb.
- Both sliders are a thin line with a round handle.
- The node columns slider has no pill frame and no tick dots. Its name ("Auto", "3 columns") sits to its left, and arrow keys now move it.

## Check in AutoCAD

Build from this worktree. A build inside the SpatialStudio folder uses whatever kit is checked out in the `SpatialUiKit` folder next to it, not the version pinned here.

Work on a copy of a drawing.

1. Type `HERD`. The window opens on top of AutoCAD and lists the layers.
2. Switch between Node and Column.
3. In Node, drag the columns slider through Auto and 1 to 8.
4. Drag the confidence slider. The percent and the heuristic matches follow.
5. Make one connection, Apply, and check the layer in AutoCAD.
6. With an unapplied connection, close the window. Apply, Discard, and Cancel still appear.
