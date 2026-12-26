---
id: herd.troubleshooting
title: When Something Goes Wrong
commands: []
keywords: [error, locked, busy, layer 0, missing, connection lost, linetype, install, log]
related: [herd.undo, herd.start]
---

## HERD Is an Unknown Command

The plug-in did not load. It needs AutoCAD 2021 or newer. In AutoCAD, check that `APPAUTOLOAD` is not `0`, then restart AutoCAD.

## There Are No Target Layers

The standard was not chosen, or its file cannot be reached. Click **Choose Standard**.

## Apply Is Greyed Out

There are no matches to apply, no drawing is open, or AutoCAD is still working on the last request.

## Layers Are Locked

Apply stops if a locked layer holds objects that would change, and names the layers. Unlock them in AutoCAD and try again. Nothing was changed.

## AutoCAD Is Busy

Finish or cancel the command in AutoCAD, close any dialog there, and try again.

## Layer 0 Cannot Be Re-Assigned

AutoCAD does not let layer `0` be renamed or merged. Remove its match and apply again.

## The Drawing Is No Longer Active

Click into that drawing in AutoCAD, then try again.

## A Linetype Came Out as Continuous

The drawing did not have the standard's linetype loaded. Load it with `LINETYPE` in AutoCAD before you apply.

## Some Objects Refused the Change

They were left as they were, and their old layer is kept. Check them in AutoCAD.

## AutoCAD Connection Lost

Check that AutoCAD is still running and responding. If the window does not recover, close it and type `HERD` again.

## A Settings or Memory File Cannot Be Read

The message names the problem. Layer Herder carries on with defaults or an empty memory, and leaves the damaged file as it is so that you can repair it. Earlier copies of the memory have `.bak-` in their names.

## Reporting a Problem

A log is kept in `%TEMP%\AcLayerStandardizer-ipc.log`. Send it with your report through the GitHub link in **Settings**. Read it first and remove anything you do not want to share.
