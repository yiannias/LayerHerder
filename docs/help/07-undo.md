---
id: herd.undo
title: Undo
commands: [U, UNDO, UNDOSTANDARDIZATION]
keywords: [redo, revert, rollback, mistake, go back]
related: [herd.apply, herd.purge]
---

## Before You Apply

Press **Ctrl+Z** to undo a match you made or removed, and **Ctrl+Y** to redo it. Each drawing has its own history. The history is lost when the window closes.

## Right After You Apply

In AutoCAD, type `U`. One Apply is one undo step, and so is one Purge.

## Later: Roll Back the Last Apply

`UNDOSTANDARDIZATION` puts back the layers as they were before the last Apply in this drawing.

1. In AutoCAD, type `UNDOSTANDARDIZATION`.
2. Read the summary.
3. Answer **Yes** to revert. The answer is **No** unless you say otherwise.

Keep these limits in mind:

- Layer colors and settings go back, even if you changed them after the Apply.
- A layer that was merged away comes back without its viewport freezes and overrides, its place in layer states and filters, its material, or other extra data.
- The current layer is not changed back.
- Objects you have since moved to another layer stay there.
- It does not bring back purged layers.
- The record is kept on the computer that did the Apply. On another computer it is not found.

One `U` reverses the rollback.

Neither kind of undo changes the memory.
