# Design system

**Idea:** clean air, clear water, polished glass. Light is the primary variant; dark uses the same shapes over deep blue.

## Colour

| Palette | Accent | | Palette | Accent |
|---|---|---|---|---|
| Sky | `#3A8EDB` | | Emerald | `#1D9A5B` |
| Ocean | `#1667B0` | | Meadow | `#5FA022` |
| Aqua (default) | `#1E9BD7` | | Lavender | `#7F78C8` |
| Lagoon | `#0E8C97` | | Sunlight | `#C98A10` |
| Turquoise | `#12A5A0` | | Graphite | `#4C6070` |

One accent produces the seven shades Windows needs, the taskbar tone, the frame tint and the app's own colours. Selection colours are darkened until white text reaches a contrast of 4.5:1. Exact values live in `src/Core/Settings.cs` (`Tint`) and `src/App/GlassWindow.cs` (`Tokens`).

## Materials

| Level | Use | Made of |
|---|---|---|
| A. Glass | Title bars, the app's outer frame, Aero Start | Windows acrylic, tinted |
| B. Gloss | Taskbar, hero banner, buttons | Upper highlight, thin bright edge, darker lower half |
| C. Frost | Navigation, cards | Translucent white or navy with a fine border |
| D. Paper | Text areas | Nearly solid, so text is always readable |

When transparency is off or unavailable, every level has a solid colour.

## Shape, type, motion

- Windows use the system corner setting. In the app, corners are small on controls and slightly larger on cards and panels.
- Text uses Segoe UI from Windows. No font is shipped.
- Every window has the same title bar: icon and title on a soft white glow, and three glass buttons that hang from the top edge. Close is red.
- Tabs, tables, menus and scroll bars are glossy and defined once, in `src/Ui/Theme.xaml`.
- On/off choices are check boxes with a blue tick, and places to go are blue links.
- Folder windows and the Control Panel share one glass strip: round buttons, breadcrumb, search (`src/Ui/Chrome`).

## Accessibility

`src/Ui/Access.cs` holds what all windows share.

- **Contrast themes:** the palette is replaced by the system colours, and glass and gloss are turned off.
- **Text size:** text and controls grow with the setting of Windows.
- **Screen readers:** headings, names for every control, and announcements for results, errors and progress.
- **Keyboard:** F6 moves between the parts of a window. Every step of an assistant sets the focus.
- **Progress bars** move a light inside the bar with a mask, so that nothing can leave its edges at any size.

## Motion

All movement goes through `src/Ui/Motion.cs`.

| What | Time |
|---|---|
| Answer to the pointer (highlight on) | 100 ms |
| Highlight off | 320 ms |
| New page, panel or menu: fades in and slides 8 to 14 pixels | 200 ms |
| Leaving | 110 ms |

Things arrive fast and settle gently, and leave faster than they came. Nothing moves when Windows is set to show no animations. The times follow the research summarised by the [Nielsen Norman Group](https://www.nngroup.com/articles/animation-duration/) and Microsoft's [guidelines for animations](https://learn.microsoft.com/en-us/windows/win32/uxguide/vis-animations).

## Artwork

96 program icons, 40 other icons in 9 sizes, 15 pointers, 16 sounds, 7 wallpapers at 3840×2400 and one screen saver. All are drawn or synthesised by `tools/AssetForge`, so they can be regenerated, and none is copied from Windows. Icons for Microsoft programs show the kind of program, not a logo. The icons of 17 programs by other companies resemble their marks, see [TRADEMARKS](../TRADEMARKS.md).
