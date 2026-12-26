---
id: herd.apply
title: Apply and Remember
commands: []
keywords: [merge, rename, color, linetype, lineweight, bylayer, close, discard, save]
related: [herd.undo, herd.memory]
---

## The Two Buttons

- **Apply** changes the drawing.
- **Apply & Remember** changes the drawing and saves your matches to memory.

Both send every match, including ones that are hidden by a filter. The drawing is changed, but not saved. Save it in AutoCAD when you are happy.

## What Happens to a Layer

| Match | What Happens |
|---|---|
| The target layer is not in your drawing yet | The source layer is renamed to it |
| The target layer is already in your drawing | The objects move to it, and the empty source layer is removed |
| The two names are the same | Nothing changes, not even the color |

If AutoCAD says an old layer is still in use, it is kept and you are told. If the current layer is one being changed, layer `0` becomes current.

## Layer Property Matching

The switches in the left panel say what else happens to a changed layer:

| Switch | What It Does |
|---|---|
| Match Color | Gives the layer the standard's color |
| Match Linetype | Gives the layer the standard's linetype |
| Match Lineweight | Gives the layer the standard's lineweight |
| Make Elements ByLayer | Sets the color, linetype, lineweight, and transparency of the objects it moves or renames to ByLayer |

The first three are on when the window opens. **Make Elements ByLayer** is off. The plot setting always follows the standard, and so does the description if the standard has one.

## Visibility

If a merge would show hidden objects, or hide objects that now show, AutoCAD asks **Apply anyway?** before anything changes.

## After Apply

The window closes. If other drawings still have changes you have not applied, it stays open and tells you.

If you close the window, a drawing, or AutoCAD while matches you changed are not applied, you are asked to **Apply**, **Discard**, or **Cancel**. **Apply** is offered only for the drawing the window is showing.
