---
id: herd.standard
title: Choosing a Standard
commands: []
keywords: [template, dwg, dxf, dws, target, standards file, filter, category]
related: [herd.mapping, herd.settings]
---

The standard is a drawing that holds your office layers. It can be a DWG, DXF, or DWS file. Layer Herder only reads it.

## Choose or Change It

Do any of these, then pick the file:

- Click **Choose Standard** in the panel on the right.
- Click the file name under the **Target** heading.
- Open **Settings** and click **Change...** under Standards File.

Layer Herder remembers your choice for next time. If the file cannot be reached then, for example when a network drive is off, the window opens with no targets. Choose the standard again.

If you change the standard, matches you made to layers that the new standard does not have are removed.

## Showing Fewer Target Layers

The **Target Filter** panel has a button for each group of layers, such as a discipline. Click a button to hide or show its group. **All On/Off** switches all of them. You can also type in the box under the Target heading.

Hiding a target layer only changes what you see. A match to it is still applied.

The groups come from `layer_dictionary.json` in `%APPDATA%\AcLayerStandardizer`. Your office can edit that file to suit its own names.
