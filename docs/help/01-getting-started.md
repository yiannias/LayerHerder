---
id: herd.start
title: Getting Started
commands: [HERD, LSTDR]
keywords: [open, ribbon, menu, first time, begin, beta]
related: [herd.standard, herd.mapping, herd.apply]
---

Try Layer Herder on a copy of your drawing first, and keep a backup before you apply changes.

## Open the Window

Open a drawing in AutoCAD, then do one of these:

- Type `HERD` at the command line.
- Click **Layer Herder** in the **Toolkit** panel on the Add-ins ribbon tab.
- Choose **Layer Herder...** from the **Toolkit** menu.

The menu item is always there. The ribbon button is there only if you chose it when you installed. Other plug-ins can share the **Toolkit** menu and panel. If another add-in already has a menu named Toolkit, look for **Toolkit Plug-ins** instead. If the window is already open, it comes to the front.

For this guide at any time, press **F1**, click **Help**, or click the circled **i** on the title bar, left of the Minimize button.

## Your First Drawing

1. Click **Choose Standard** and pick your standard file.
2. Check the suggested matches. Each line joins a layer in your drawing (Source) to a standard layer (Target).
3. Correct the ones that are wrong, and match the ones that are missing.
4. Click **Apply & Remember**.

## It Follows Your Drawing

When you switch to another drawing in AutoCAD, the window shows that drawing. Changes you have not applied are kept for each drawing while the window stays open.

## What Is Not Listed

Layer Herder leaves these out, and never changes them:

- Layers from external references.
- `Defpoints` and `AsBuilt`.
- Layers whose names start with `_` or `*`.
