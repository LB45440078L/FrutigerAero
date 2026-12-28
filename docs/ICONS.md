# How the icons are made

All 284 icons (187 for programs, 97 for folders, drives, files, settings and signs) are drawn by a small program of this project, `tools/AssetForge`. The code was written with Claude, an AI assistant, but no AI image generator was used: nothing was made by describing a picture. No icon was traced, and no file of Windows or of another company was taken over. Each icon is a few lines of code that say **which parts it has, what they are made of and where they lie**. The light is worked out by the computer.

That is why they look like one family: they stand under the same lamp.

![Icons of the theme](images/icons.png)

## The idea in one minute

An icon painted by hand needs shine, shadow and edges on every shape, and every icon ends up a little different. Here nobody paints shine. An icon is a small stage:

1. **Shape.** A part is a flat outline in a field of 256 × 256, such as a circle, a rounded rectangle or a path.
2. **Body.** The outline becomes a cushion. The program measures how far every point is from the edge and raises it along a quarter circle, up to the *rounding* of the part. A small rounding gives a flat plate with a soft rim, a large one a ball.
3. **Direction.** The slope of the cushion says where every point faces.
4. **Light.** For every point the program works out what the eye sees there: the window in the upper left, the sky, the pale ground, and the light that went through.
5. **Material.** Five numbers say how strongly a part mirrors, lets light through, shades, darkens at its edge, or behaves like metal.
6. **Stacking.** Parts lie on each other from back to front. A lifted part throws a soft shadow on what is below, and only there.
7. **Sizes.** Every icon is worked out twice at 768 × 768: once in full, and once as a simpler drawing for 16, 20 and 24 pixels. The nine sizes in the file (16 to 256) are taken from these two.

| File | Holds |
|---|---|
| `Relief.cs` | Materials (`Mat`), the stage (`Scene`) and the light |
| `Kit.cs` | Ready-made objects: folder, page, globe, screen, leaf, photo, film, cloud |
| `Icons.cs` | Icons for the system, folders, drives, files and settings |
| `AppArt.cs` | Icons for programs |
| `Trial.cs` | Sheets for looking at icons |

## Materials

| Material | Take it for | Do not take it for |
|---|---|---|
| `Glass` | Balls, bubbles, marks, letters that shine | Large flat areas |
| `Lacquer` | Fronts of folders (`FolderFront`: `#FFFBC4` in the light, `#F0BE2E` in the depth, with a white sheen), handles, cases, leaves | Paper |
| `Porcelain` | White signs on coloured glass | The main body |
| `Satin` | Drives, plastic, backs of folders | Anything that should gleam |
| `Paper` | Pages, photos, envelopes | Round bodies |
| `Chrome` | Rings, gears, stands | More than a third of an icon |
| `Flat` | Print: lines of text, pictures on a screen | Bodies |
| `Cover` | Clear glass over something: lens, dial, globe | On its own |

Every part gets **two colours**: the one in the light and the one where it is thick or turned away. Choose the second darker and a little more saturated, shifted towards blue for cool colours and towards red for warm ones. Never take black or grey for it. That shift is most of what makes glass look like glass.

## Making an icon

**1. Find the one idea.** Say it in three words: "leaf in water", "envelope, half open". If it takes a sentence, it is too much.

**2. Choose the outline.** A free outline first: the object itself, not an object on a tile. Squint at it. If the outline alone does not say what it is, choose another object.

**3. Build it from back to front.** A part has a shape, a material, two colours, a rounding and a lift:

```csharp
["bell"] = s =>
{
    s.Ground(128, 236, 70, 1, "#FFE08A");                          // where it stands, how wide, and the colour that falls through
    s.Lacquer(El(128, 204, 26, 22), "#FFD25A", "#B9760F", 20);     // clapper, behind
    s.Glass(G("M128,20 C178,20 196,60 198,112 C200,160 214,176 228,190 L28,190 C42,176 56,160 58,112 C60,60 78,20 128,20 Z"),
            "#FFE680", "#E08A0A", 60);                             // body: light colour, deep colour, rounding
    if (!s.Small) s.Chrome(RR(24, 184, 208, 14, 7), 6, .6);        // a rim, left out when small
},
```

Useful calls: `El` ellipse, `RR` rounded rectangle, `G` path, `Tube` a line with thickness, `Or`, `And`, `Minus` to combine shapes, `s.At(x, y, size, object, turn)` to place a finished object, `s.Print` for a picture on a surface, `s.Cover` for glass above it.

**4. Draw the small one.** `s.Small` is true up to 24 pixels. Leave out what is thinner than 12 units, make the rest larger, and keep at most three parts.

**5. Look at it.** Build and draw a sheet with all sizes on white, on glass and on dark:

```
dotnet build tools/AssetForge -c Release
tools/AssetForge/bin/Release/net48/AssetForge.exe try C:\Temp\sheet bell mail folder
```

Always draw two finished icons beside the new one. An icon is right when nobody can tell which one is new.

**6. Write the files.** `build.ps1 -Assets` writes every icon again. The result is the same on every run.

**7. Run the tests.** `tests/DesignTests.cs` looks at every icon in every size.

## Rules

The rules with their numbers are in the [design system](DESIGN-SYSTEM.md#icons). In short:

- Never paint shine, shadow or a dark outline. If an icon seems to need it, the material or the rounding is wrong.
- At most three materials and two strong colours.
- No pure black, and nothing cut off at the edge of the field.
- The object stands on its small shadow. Only things that fly float.
- 16 pixels must work on white and on dark.
- Letters only where the mark of a program is letters.

## What makes an icon look cheap

| Seen | Cause | Remedy |
|---|---|---|
| Every icon is a coloured square with a white half-moon | Shine as decoration | Free outline, and let the light do it |
| Looks inflated, like a balloon | Rounding too large for the shape | Rounding of 8 to 14 for plates, 40 and more only for balls |
| Milky glass | Both colours equally light | Make the second colour much deeper |
| Dirty edges | Black or grey as the deep colour | A deep shade of the same colour |
| Mush at 16 pixels | The large drawing was only made smaller | A drawing of its own under `s.Small` |
| Does not belong to the others | A colour or light of its own | Compare on one sheet, take colours that are already used |

## Icons for programs of other companies

Which programs have one is listed in [The 150 programs](PROGRAMS.md).

They follow the idea of a logo, so that people find the program, and are drawn anew with the materials above. Do not trace or import a logo, and do not measure one. For programs of Microsoft show the *kind* of program instead, such as an envelope for mail. Add the program and its owner to `src/Core/Credits.cs` and to [TRADEMARKS](../TRADEMARKS.md).

## Before an icon is accepted

- [ ] The idea fits in three words
- [ ] The outline alone can be recognised
- [ ] No shine, shadow or outline in the code
- [ ] Two colours for each part, the deep one neither black nor grey
- [ ] A drawing of its own up to 24 pixels
- [ ] Looked at on white, glass and dark, beside two finished icons
- [ ] Owner credited, if it stands for the program of somebody else
- [ ] Tests pass
