---
id: herd.mapping
title: Mapping Layers
commands: []
keywords: [match, connect, drag, unmatch, delete connection, select, node, column, colors]
related: [herd.memory, herd.apply, herd.keys]
---

Your drawing's layers are on the Source side. Your standard's layers are on the Target side. A line between two layers is a match.

## Make a Match

Drag a source layer onto a target layer.

To match several layers at once, hold Ctrl or Shift and click each source layer, then drag one of them. Only the selected layers that are showing are matched.

## Remove a Match

- Select the source layers and press **Delete**.
- Right-click a source layer and choose **Un-match** (Node view).
- Click the line (Node view).

To change a match, drag the source layer onto a different target.

## The Colors

| Color | What It Means |
|---|---|
| Green | The names are the same |
| Blue | Remembered from an earlier Apply |
| Yellow | A suggestion based on similar names |
| Purple | A match you made yourself |
| Grey | No match |

## Node View and Column View

The **Node** and **Column** switch is at the bottom of the window.

- **Node** shows the layers as boxes joined by lines. Scroll to zoom, and drag with the middle button to move around. The slider beside the switch sets how many columns of boxes there are, or **Auto**.
- **Column** shows two lists. Scroll each list to move through it.

Click a target layer to highlight the source layers matched to it.

## Finding Layers

Type in the box under the Source or Target heading to show only the names that contain what you typed.

The **Exact Match**, **Memory Match**, **Heuristic Match**, **Manual Match**, and **Unmatched** buttons hide or show source layers by the kind of match.

Hiding a layer only changes what you see. Its match is still applied.
