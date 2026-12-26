---
id: herd.memory
title: Suggestions and Memory
commands: []
keywords: [heuristic, confidence, percent, slider, remember, import, export, team, share]
related: [herd.apply, herd.settings]
---

## How a Suggestion Is Made

For each layer in your drawing, Layer Herder tries these in order:

1. A standard layer with the same name. Upper and lower case do not matter.
2. A match it remembers for that name, if the current standard has that target layer.
3. A standard layer with a similar name. It compares the words between hyphens, underscores, and spaces.

## The Confidence Slider

The slider under **Heuristic Match** sets how similar a name must be before it is suggested, from 60% to 100%. Raise it for fewer and safer suggestions. Lower it for more.

A suggestion is a guess. Check it before you apply.

## Memory

**Apply & Remember** saves your matches, so the same layer names are matched for you next time, in any drawing.

Memory also forgets: if a layer in the drawing has no match when you click **Apply & Remember**, any match remembered for that name is removed.

**Apply** changes the drawing and leaves the memory as it was.

## Sharing and Keeping It

Open **Settings** to choose where the memory file is, to **Import...** another memory file, or to **Export...** a copy. Import adds only the names you do not have yet. Your own matches are kept.

Each time the memory file is saved, the earlier one is kept beside it with `.bak-` and the date in its name. The ten newest copies are kept.
