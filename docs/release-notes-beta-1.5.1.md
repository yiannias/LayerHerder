# Layer Herder Beta 1.5.1

Changes since Beta 1.4.2.

## One Toolkit Menu

- Layer Herder is now under the **Toolkit** menu, as **Layer Herder...**. The old Layer Herder and Layer Standardizer menus are removed when AutoCAD starts.
- The ribbon button is now in the **Toolkit** panel on the Add-ins tab, in place of the old Layer Herder panel.
- The menu and panel are shared with other plug-ins made the same way, so they take up less room.
- Setup no longer asks about the menu. It is always installed, even if you turned it off before. You can still choose whether to have the ribbon button.
- If another add-in already has its own Toolkit menu, look for **Toolkit Plug-ins** instead.

## Fixed

- The icons no longer sit on a white box. The ribbon button now shows the same sheep as the program, which reads on both the light and the dark AutoCAD theme.
- The window failed to open ("Index was outside the bounds of the array") when every layer in the drawing had something on it, which is usual right after applying mappings. This affected Beta 1.4.2.
- A damaged settings file is no longer overwritten when AutoCAD starts.
- A right-click on a connection line now keeps its menu open long enough to use it.
- Setup now keeps your ribbon button choice.

## Other Changes

- A built-in guide: press **F1**, click the **Help** button, or click the circled **i** on the title bar.
- A new dark title bar matches the window. It moves, snaps, maximizes, and closes as before. The Windows 11 layout menu that appears over the Maximize button is not on it: press **Win+Z** instead.
- The title bar shows which build you are running, which helps when you report a problem. The bottom of the window shows only the version.
- The title bar has a bold sheep outline that is easy to make out at its small size.
- **Esc**, **Enter**, and **Delete** keys work in the mapping window.
- Right-click menus look and behave like Windows' own.
- In the Target Filter panel, each selected category is solid blue, and **All On/Off** is filled only when every category is on.
- Text in the column filter boxes is centered.
- A new **About** page in the guide links to the project website and to GitHub.
- The project's main link is now [layerherd.com](https://layerherd.com), and the shared library it is built with, [AcadBridgeKit](https://github.com/yiannias/AcadBridgeKit), is now public.
- Setup always installs to the folder AutoCAD loads from, so it no longer asks where.
