# Changing the look of Relay

Relay ships with a Path of Exile–style look: engraved metal frame, gem icons, segmented progress bars.
You can restyle it at three levels. Start at level 1 and only go deeper when you need to.

| Level | What you change | Rebuild? | Time |
|---|---|---|---|
| 1. Palette menu | Pick a theme, row size, text size, bar thickness | No | Seconds |
| 2. `themes.json` | Colours, heading font, ornate or flat frame, your own themes | No | Minutes |
| 3. Source | Frame shape, gems, bars, layout, sizes | Yes (`source\Build.cmd`) | An hour |

![The four built-in themes](previews/themes.png)

---

## Level 1: the palette menu

Open the settings cog in the header. **Size** changes all of Relay from 80% to 150%.
Then open **Appearance**.

- **Ember, Frost, Dusk, Graphite**: the four built-in themes. Ember is the default.
- **Smaller rows**: shorter rows, so more sessions fit.
- **Larger text**: bigger titles and labels.
- **Thicker progress bars**: 14 px bars instead of 10 px.

Your choice is saved in `%LOCALAPPDATA%\RelayWidget\appearance.txt`.

---

## Level 2: `themes.json`

Put a `themes.json` file **next to `Relay.exe`**. When that file exists, it **replaces** the built-in themes.
Relay checks the file about every 2 seconds and reloads it when it changes. You do not need to restart.

If the file has an error, Relay keeps the last good themes and the Appearance page shows
`themes.json has an error. The last good themes stay.`

The `themes.json` in this repo is the same as the built-in set, so copy it and edit it.
Keep the themes you still want in the file, because the file replaces all of them.

### One theme

```json
{
  "Name": "Ember",
  "Background": "#171415",
  "Panel": "#2A211C",
  "Border": "#825D38",
  "Metal": "#DCAB68",
  "Text": "#FFF0D3",
  "Muted": "#C5B49E",
  "Waiting": "#FFB64D",
  "Working": "#76C9FF",
  "Ready": "#80DDBC",
  "Failed": "#FF7967",
  "Heading": "Palatino Linotype",
  "Ornate": true
}
```

### What each field paints

| Field | Paints |
|---|---|
| `Name` | The name in the palette menu. Letters, digits, spaces and `-`, up to 22 characters. Each name must be unique. |
| `Background` | The window body, behind everything. |
| `Panel` | Menus, buttons and the raised parts of the frame. |
| `Border` | The frame edge, dividers and the empty part of a progress bar. |
| `Metal` | The gold (or silver) trim, the selected tab underline and the check marks. |
| `Text` | Titles and main text. |
| `Muted` | Second lines, times and labels. |
| `Waiting` | "Needs you" and "Needs permission": the amber diamond and its text. |
| `Working` | "Working": the blue gem and its progress bar. |
| `Ready` | "Reply ready": the green gem. |
| `Failed` | "Failed": the red gem. |
| `Heading` | Font for the big headline ("1 needs you"). Use a font installed on Windows, for example `Palatino Linotype`, `Georgia`, `Segoe UI`, `Cambria`, `Constantia`. |
| `Ornate` | `true`: the carved metal frame, gem cut highlights and capped bars. `false`: a flat, rounded, modern frame. |

### Rules the file must follow

- Every colour is `#RRGGBB` (six hex digits). No names, no alpha.
- 1 to 12 themes. The file is at most 64 KB.
- Keep text readable. The test suite (`T02`) checks a contrast of at least 4.5 : 1 for text on the built-in themes.
  Run `tests\Run-Tests.ps1` after you change the built-in set.

### Three recipes

**Darker, bloodier Path of Exile look.** Keep `Ornate: true`, push the metal towards bronze:
`Background #120D0C`, `Panel #241612`, `Border #6B3A26`, `Metal #C98A4B`, `Failed #FF5A4A`.

**Flat, quiet look for work screens.** Start from `Graphite`, set `Ornate: false`, `Heading: "Segoe UI"`.

**One accent only.** Set `Metal` and `Waiting` to the same colour. Then the trim and "needs you" read as one signal.

### Make your theme the built-in set

The program embeds the repo-root `themes.json` when you build. To ship your themes inside `Relay.exe`,
edit the root `themes.json`, then run `source\Build.cmd`.

---

## Level 3: the source

Read [ARCHITECTURE.md](ARCHITECTURE.md) first. The look lives in four files:

| File | What it draws | Where to look |
|---|---|---|
| `source\Artwork.cs` | The frame, divider, gems and progress bars, all drawn in code (no image files) | `Frame`, `Divider`, `Jewel`, `Meter`. The `Ornate` branches are the Path of Exile parts. `Grain` is the noise texture on the background. |
| `source\Face.cs` | The rows and the header | Row heights (`54`, or `44` with smaller rows), font sizes, the headline font |
| `source\Look.cs` | Buttons, scroll bar and tooltips, as WPF XAML templates | The `@panel`, `@border`, `@metal` placeholders are filled from the theme |
| `source\Appearance.cs` | Theme loading, the palette page and the saved choices | `Skin` has the theme fields. `Skin.Default()` is the fallback if all else fails |

To add a new theme **field** (for example a separate colour for the tab underline):

1. Add the property to `Skin` in `Appearance.cs`.
2. Add it to the colour check in `Skin.Parse`, or old files will load with an empty value.
3. Add it to every theme in `themes.json`.
4. Use `skin.YourField` where you draw.
5. Run `source\Build.cmd`, then `tests\Run-Tests.ps1`.

Two limits of the build:

- `Build.cmd` uses the C# 5 compiler that is part of Windows. Newer C# syntax (`$"..."`, `?.`, `=>` members) does not compile.
- No external fonts, images or web views. Everything is drawn with WPF primitives, so it stays one small `.exe`.

### Check your change

1. `source\Build.cmd`
2. `tests\Run-Tests.ps1` must end with `ALL PASS`.
3. Start `Relay.exe` and look at it in each theme, in the full view and in the small strip.
4. Optional: `tests\Run-Lab.ps1 -Ui` runs the window checks. It moves your mouse for about one minute.
