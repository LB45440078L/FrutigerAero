# Design system

This document defines what Frutiger Aero means in this project. The rules are numbered. Those marked **[test]** are checked by `tests/DesignTests.cs` or the test named, and a build that breaks one fails. The others are checked by eye before a release.

## What makes it Frutiger Aero

The style was common from about 2004 to 2013. We take five things from it and leave the rest:

1. **Things look like things.** A folder is a folder with paper in it. A control looks as if it can be pressed.
2. **Glass, water, air and leaves.** Materials let light through. Colours come from sky, sea and grass.
3. **One light.** It falls from above, slightly from the left, through a large window. Everything on the screen stands in the same room.
4. **Depth with a reason.** What lies on top is closer, so it throws a shadow. What is only decoration has no depth.
5. **Clear, humanist type.** Text stays plain, dark on light or light on dark, and never shines.

It is **not**: bubbles on every surface, lens flares, neon edges, rainbow gradients, a white half-moon on top of everything, or a coloured square with a white symbol for every program.

## Colour

| Palette | Accent | | Palette | Accent |
|---|---|---|---|---|
| Sky | `#3A8EDB` | | Emerald | `#1D9A5B` |
| Ocean | `#1667B0` | | Meadow | `#5FA022` |
| Aqua (default) | `#1E9BD7` | | Lavender | `#7F78C8` |
| Lagoon | `#0E8C97` | | Sunlight | `#C98A10` |
| Turquoise | `#12A5A0` | | Graphite | `#4C6070` |

- **C1 [test]** Windows and controls take their colours from the palette (`Tokens` in `src/Ui/GlassWindow.cs`, `Tint` in `src/Core/Settings.cs`). Only files that draw pictures or hold colours as data may name colours, and the test limits how many.
- **C2 [test: `ModelAndAssetTests`]** White text on a selection has a contrast of at least 4.5 : 1 in every palette.
- **C3** One accent per window. Red means close, delete or danger; green means go, done or healthy; amber means attention. Colour is never the only sign.
- **C4** A shadow or a dark edge is a dark blue, never black.

## Materials of windows

| Level | Use | Made of |
|---|---|---|
| A. Glass | Title bars, outer frames, taskbar, its panels, Aero Start | What is behind, tinted; a bright inner edge and a dark outer edge |
| B. Gloss | Buttons, tabs, headers | Light upper half, a step in the middle, light again at the bottom |
| C. Frost | Navigation, cards, footers | Translucent white or navy with a fine edge |
| D. Paper | Text, lists, tables | Nearly solid, so that text is always readable |

- **G1** Text longer than a label stands on frost or paper, never on glass.
- **G2** Glass holds paper; paper does not hold glass. No glass on glass.
- **G3** When transparency is off or not available, every level has a solid colour.

## Shape

- **S1 [test]** Corners follow one scale: 3 for controls, 5 for cards and menus, 8 for windows and panels. A shape one unit inside another uses 2, 4 or 7, so that the edges stay parallel.
- **S2** Every window has the same title bar: icon and title on a soft glow, and three glass buttons that hang from the top edge.
- **S3** Tabs, tables, menus and scroll bars are defined once, in `src/Ui/Theme.xaml`. Folder windows and the Control Panel share one strip in `src/Ui/Chrome`.
- **S4** Menus have a column for icons and checks on the left, set off by a fine double line, and every entry with a shortcut shows it on the right.
- **S5** A program asks or reports through one pale yellow bar below its commands, not through a window in front of the work. It has a sign, one sentence, at most two buttons and a cross. This yellow is used for nothing else.

## Type

- **T1 [test]** Segoe UI for everything, Consolas for code and the terminal, the symbol fonts of Windows, and Segoe Print on the paper of the notes gadget. No font is shipped.
- **T2** At most three sizes in one window: title, text, note. Emphasis by weight, not by colour.

## Movement

- **M1 [test]** All movement goes through `src/Ui/Motion.cs`, which knows the times below.
- **M2** Nothing moves when Windows is set to show no animations.

| What | Time |
|---|---|
| Answer to the pointer (highlight on) | 100 ms |
| Highlight off | 320 ms |
| New page, panel or menu: fades in and slides 8 to 14 pixels | 200 ms |
| Leaving | 110 ms |

Things arrive fast and settle gently, and leave faster than they came. The times follow the research summarised by the [Nielsen Norman Group](https://www.nngroup.com/articles/animation-duration/) and Microsoft's [guidelines for animations](https://learn.microsoft.com/en-us/windows/win32/uxguide/vis-animations).

## Patterns

| Situation | Use | Not |
|---|---|---|
| On or off | Check box with a blue tick, or a lit tile in a taskbar panel | A sliding switch |
| Go somewhere | Blue link, underlined under the pointer | A button |
| Do something | Glossy button; the main one of a window is tinted | Two tinted buttons side by side |
| Choose one of few | Radio buttons | A list that must be opened |
| Set an amount | Slider with a glass thumb and the number beside it | A slider without a number |
| Taskbar panel | One glass frame, paper inside, one link to more settings at the bottom | Several floating cards |

- **P1** Every control works. A switch that does nothing is not shown; a function that this computer lacks is left out or explained.
- **P2** A panel opens above its button, closes with the same button, with Esc and with a click elsewhere, and never covers the taskbar.
- **P3** An action that loses something asks first and says what is lost.

## Icons

Icons are not painted. `tools/AssetForge/Relief.cs` gives every part a rounded body and a material and lights it, so all icons share the same light because they are made by the same lamp.

- **I1 [test]** An icon is described by parts and materials only. It never paints its own shine or shadow.
- **I2 [test]** Free outline first. A program is shown as an object or as its mark standing free. A pane of glass behind it is allowed only where the mark is letters or a symbol in a frame. Nothing is cut off at the edge.
- **I3 [test]** Light comes from above. A window is reflected in the upper part of glass, light that went through gathers at the bottom, and that light has the colour of the glass.
- **I4 [test]** Every object stands on a small, soft, dark blue shadow. It floats only if the thing itself flies.
- **I5 [test]** No pure black. Edges are a darker tone of the object's own colour.
- **I6 [test]** At 16 pixels the icon is still seen on white and on dark. For 24 pixels and below there is a drawing of its own with fewer and larger parts.
- **I7** One idea per icon, at most three materials and two strong colours, unless the mark itself has more.
- **I8** Nothing is copied. Icons for Microsoft programs show the kind of program, not a logo. Marks of other companies are drawn anew and credited in [TRADEMARKS](../TRADEMARKS.md).

| Material | For | Behaviour |
|---|---|---|
| Glass | Balls, bubbles, marks | Clear reflection, light gathers at the bottom |
| Lacquer | Folders, handles, cases | Softer reflection, strong shading |
| Porcelain | White signs on glass | Weak reflection, cool shading |
| Satin | Drives, plastic | Almost no reflection |
| Paper | Pages, photos | No reflection, thin edge |
| Chrome | Gears, rings, stands | Reflects a bright sky above a dark ground |

Step by step: [How the icons are made](ICONS.md). `AssetForge.exe try <folder> <names…>` draws a sheet with every size on light and dark. Look at it before an icon is accepted.

## Accessibility

`src/Ui/Access.cs` holds what all windows share.

- **A1 [test: `AccessTests`]** Contrast themes: the palette is replaced by the system colours, and glass and gloss are turned off.
- **A2** Text and controls grow with the text size of Windows.
- **A3** Headings, names for every control, and announcements for results, errors and progress reach a screen reader.
- **A4** Everything works from the keyboard. F6 moves between the parts of a window.
- **A5** Progress bars move a light inside the bar with a mask, so that nothing can leave its edges at any size.

## Pointers

![Pointers of the theme on white, blue and dark](images/pointers.png)

- **P1** A pointer is lit by the lamp of the icons and made of pale glass. Unlike an icon it has a dark line around it, because it must be seen on every ground.
- **P2** Red is only for "not allowed" and for a place on a map.
- **P3** Waiting is a ring in which light runs round once a second. The ring itself stands still, so that the eye is not pulled.
- **P4** Text and precision pointers stay thin and flat. Glass would hide what they point at.

## Artwork

187 program icons and 91 other icons in 9 sizes, 17 pointers, 16 sounds, 8 wallpapers at 3840×2400 and one screen saver. All are drawn or synthesised by `tools/AssetForge`, so they can be regenerated with `build.ps1 -Assets`, and none is copied from Windows.
