# Changing the look of Relay

Relay has a standard Windows look, light and dark. The Path of Exile look (metal frame, gems) is a mod in the branch `mod/poe-style`.
You can restyle it at three levels. Start at level 1 and only go deeper when you need to.

| Level | What you change | Rebuild? | Time |
|---|---|---|---|
| 1. Appearance page | Pick a theme, row size, text size, bar thickness | No | Seconds |
| 2. `themes.json` | Colours, heading font, your own themes | No | Minutes |
| 3. Source | Card, badges, bars, layout, sizes | Yes (`source\Build.cmd`) | An hour |

![The light theme, the dark theme, and open details](previews/standard.png)

---

## Level 1: the Appearance page

Open the settings cog in the header. **Size** changes all of Relay from 80% to 150%.
Then open **Appearance**.

- **Same as Windows**: Light or Dark, as in the Windows settings. This is the default.
- **Light, Dark**: always this theme.
- **Smaller rows**: shorter rows, so more sessions fit.
- **Larger text**: bigger titles and labels.
- **Thicker progress bars**: 7 px bars instead of 4 px.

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
  "Name": "Dark",
  "Background": "#242424",
  "Panel": "#333333",
  "Border": "#454545",
  "Metal": "#60CDFF",
  "Text": "#FFFFFF",
  "Muted": "#C5C5C5",
  "Waiting": "#FFC83D",
  "Working": "#60CDFF",
  "Ready": "#6CCB5F",
  "Failed": "#FF99A4",
  "Heading": "Segoe UI Variable Display"
}
```

### What each field paints

| Field | Paints |
|---|---|
| `Name` | The name on the Appearance page. Letters, digits, spaces and `-`, up to 22 characters. Each name must be unique. `System` is not allowed. "Same as Windows" uses the themes named `Light` and `Dark`. |
| `Background` | The window body, behind everything. |
| `Panel` | A row or a button under the pointer. |
| `Border` | The card edge, dividers and the empty part of a progress bar. |
| `Metal` | The accent: the selected tab underline, check marks, switches and main links. |
| `Text` | Titles and main text. |
| `Muted` | Second lines, times and labels. |
| `Waiting` | "Needs you" and "Needs permission": the diamond badge and its text. |
| `Working` | "Working": the badge and its progress bar. |
| `Ready` | "Reply ready": the check badge. |
| `Failed` | "Failed": the cross badge. |
| `Heading` | Font for the big headline ("1 needs you"). Use a font installed on Windows, for example `Segoe UI`, `Georgia` or `Cambria`. |

### Rules the file must follow

- Every colour is `#RRGGBB` (six hex digits). No names, no alpha.
- 1 to 12 themes. The file is at most 64 KB.
- Keep text readable. The test suite (`T02`) checks a contrast of at least 4.5 : 1 for text on the built-in themes.
  Run `tests\Run-Tests.ps1` after you change the built-in set.

### A recipe

**One accent only.** Set `Metal` and `Waiting` to the same colour. Then the accent and "needs you" read as one signal.

### Make your theme the built-in set

The program embeds the repo-root `themes.json` when you build. To ship your themes inside `Relay.exe`,
edit the root `themes.json`, then run `source\Build.cmd`.

---

## Level 3: the source

Read [ARCHITECTURE.md](ARCHITECTURE.md) first. The look lives in four files:

| File | What it draws | Where to look |
|---|---|---|
| `source\Artwork.cs` | The card, badges, switches and progress bars, all drawn in code (no image files) | `Card`, `Badge`, `Switch`, `Meter` |
| `source\Face.cs` | The rows and the header | `RowHeight` (`52`, or `42` with smaller rows), font sizes, the headline font |
| `source\Look.cs` | Buttons, scroll bar and tooltips, as WPF XAML templates | The `@panel`, `@border`, `@metal` placeholders are filled from the theme |
| `source\Appearance.cs` | Theme loading, the Appearance page and the saved choices | `Skin` has the theme fields. `Skin.Default()` is the fallback if all else fails |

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
