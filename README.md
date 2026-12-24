<div align="center">

<img src="previews/hero-banner.png" alt="Relay — Path of Exile-style Windows desktop HUD for Claude Code and Codex" width="100%" />

<br />
<br />

<a href="https://github.com/ChinmayGit8765/relay/releases/latest">
  <img src="https://img.shields.io/badge/Download-Relay.exe_(v2.2)-DCAB68?style=for-the-badge&logo=windows&logoColor=171415&labelColor=2A211C" alt="Download Relay.exe v2.2" />
</a>
<a href="https://github.com/ChinmayGit8765/relay/releases/latest">
  <img src="https://img.shields.io/badge/Size-170_KB_single_.exe-76C9FF?style=for-the-badge&labelColor=171415" alt="170 KB single exe" />
</a>
<a href="FINDINGS.md">
  <img src="https://img.shields.io/badge/Idle_CPU-0.3%25-80DDBC?style=for-the-badge&labelColor=171415" alt="0.3% Idle CPU" />
</a>
<a href="LICENSE">
  <img src="https://img.shields.io/badge/License-MIT-C5B49E?style=for-the-badge&labelColor=171415" alt="MIT License" />
</a>

<br />
<br />

[Download](https://github.com/ChinmayGit8765/relay/releases/latest) &nbsp;·&nbsp; [Reels Workflow](#scroll-reels-let-relay-hold-the-watch) &nbsp;·&nbsp; [Multi-Terminal Teleport](#drowning-in-16-terminals-teleport-in-one-click) &nbsp;·&nbsp; [Themes](#four-themes-and-a-compact-edge-strip) &nbsp;·&nbsp; [Quick Start](#quick-start) &nbsp;·&nbsp; [Manual](#controls-and-state-guide)

</div>

---

> This branch is the **Path of Exile mod** for Relay. The standard version is on [`main`](https://github.com/ChinmayGit8765/relay). To use the mod, run `source\Build.cmd` on this branch.

## Scroll Reels. Let Relay Hold the Watch.

You spin up Claude Code on a Minecraft lava shader bug, a late-night ramen scraper, a VST stereo chorus fix, and a porch raccoon detector—then go scroll Reels or watch YouTube while they cook.

Without Relay, you nervously `Alt+Tab` every 20 seconds to see if an agent finished or froze on a permission prompt. **With Relay**, a carved-metal HUD sits quietly on the edge of your Windows screen. The second an agent needs permission or finishes a reply, its gem lights up—**and one click brings up that session's terminal tab and split pane.**

<div align="center">
  <img src="previews/demo-reels-sidebar.gif" alt="Scrolling Reels on desktop while Relay tracks Claude Code and Codex tasks on the side and teleports to the waiting terminal in one click" width="100%" />
  <sub><em>Illustration (mock-up), not a screen recording. Keep watching Reels or YouTube. When an agent hits a prompt or finishes, click its row in Relay to jump straight into the focused split pane.</em></sub>
</div>

---

## Drowning in 16 Terminals? Teleport in One Click.

Running a dozen identical Windows Terminal windows, renamed tabs, moving spinner icons (`◐ ◑`), and split panes? Relay turns terminal chaos into a calm, ordered list—and tries to **prove** which pane owns each session instead of guessing from titles. When it cannot prove it, it asks you to choose the tab.

<div align="center">
  <img src="previews/demo-terminal-chaos.gif" alt="Jumping directly from Relay into buried Windows Terminal windows, renamed tabs, and split panes via mouse click and Ctrl+Alt+N" width="100%" />
  <sub><em>Illustration (mock-up), not a screen recording. Click any row—or hit <code>Ctrl+Alt+N</code> from any app—to cycle straight through waiting sessions in 0.2 seconds with keyboard focus already inside the pane.</em></sub>
</div>

### How clicks find the right pane (`12 / 12` in the desktop lab)

- **Process-proven tab matching:** For ~0.1 seconds, Relay adds invisible markers to that exact process's console title, finds the tab carrying them, and restores the title ([`source/Locate.cs`](source/Locate.cs)). In the lab, duplicate titles and moving spinners did not fool it.
- **Split panes & renamed tabs:** When a title is renamed or split, Relay compares 8-character screen shingles in memory against each pane and picks only a clear winner (`>= 60%` match, `20-point` lead). With no clear winner, Relay asks you to choose the tab.
- **Keyboard-ready focus:** Windows leaves focus stuck on the tab strip if an already-open tab is re-selected. [`source/Switch.cs`](source/Switch.cs) ensures the target pane—not the tab bar—receives your next keystroke.
- **Hover freeze (`Order.Hold`):** While your cursor is over Relay, rows hold still so a finishing agent never shifts underneath you right before you click.

---

## What Makes Relay Different

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>Zero New Harness</h3>
      Keep using <b>Claude Code</b> and <b>Codex</b> exactly as you do today. Relay only reads the local session records and logs they already write on disk.
    </td>
    <td width="50%" valign="top">
      <h3>Global Hotkey Jump</h3>
      Press <code>Ctrl+Alt+N</code> from YouTube, Reels, or your browser to snap straight to the next waiting agent. Press again to cycle through the queue.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>Now, Previous &amp; Pins</h3>
      Expand any row for a zero-AI recap: <i>What happened</i>, <i>You asked</i>, and clickable links to localhost demos, PRs, and edited files. Closed sessions stay in <b>Previous</b> for 7 days—pin anything to the top or click <b>Continue in a terminal</b> to resume.
    </td>
    <td width="50%" valign="top">
      <h3>Honest Progress Bars</h3>
      Segmented RPG bars appear <i>only</i> when a session has an actual step list—or custom steps you set via right-click → <b>Track steps</b>. No fake loading spinners burning CPU.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>170 KB · Zero Electron</h3>
      One standalone <code>Relay.exe</code> built with the C# compiler already shipped inside Windows (.NET Framework 4.x). No installer, no admin rights, <b>0.3% idle CPU</b>.
    </td>
    <td width="50%" valign="top">
      <h3>100% Local &amp; Private</h3>
      No account, no API key, no telemetry, no background server. Relay itself makes <b>no AI calls</b>, and log contents stay in memory on your PC. Two right-click items, <b>Test this work</b> and <b>Draft a ticket update</b>, open a new Claude Code or Codex session with a ready-made prompt, only when you click them.
    </td>
  </tr>
</table>

---

## Four Themes and a Compact Edge Strip

Open the settings cog, then **Appearance**, to switch between **Ember**, **Frost**, **Dusk**, and flat **Graphite**, toggle compact row density, larger text, or thicker progress bars, or collapse Relay into a slim edge strip while watching full-screen video.

<div align="center">
  <img src="previews/themes-showcase.png" alt="Relay built-in themes Ember, Frost, Dusk, and Graphite shown in compact strip and full panel modes" width="100%" />
  <sub><em>Illustration (mock-up) with the real theme colours. The screenshots below come from Relay itself.</em></sub>
</div>

Want your own colors? Drop a [`themes.json`](themes.json) next to `Relay.exe`—Relay watches the file and **hot-reloads changes every ~2 seconds** without restarting. See the [UI customization guide](UI-GUIDE.md).

<details>
<summary><b>View screenshots drawn by Relay's own window code, with sample sessions</b></summary>
<br />

| Now, Expanded Details & Previous | Menus, Options & Appearance |
| :---: | :---: |
| <img src="previews/ember-now-details-previous.png" alt="Relay Ember theme Now, Details, and Previous tabs" width="100%" /> | <img src="previews/menu-options-appearance-small-rows.png" alt="Relay right-click menu, options, and appearance picker" width="100%" /> |

| Compact Edge Strips (4 Built-in Themes) |
| :---: |
| <img src="previews/strips.png" alt="Relay compact strip across Ember, Frost, Dusk, and Graphite" width="100%" /> |

| High Session Count (16 Open), Pinned Outputs & Waiting View |
| :---: |
| <img src="previews/many-pinned-empty-waiting.png" alt="Relay handling 16 open sessions and pinned links" width="100%" /> |

</details>

---

## Quick Start

Requires **Windows 10 or 11** (uses the .NET Framework 4.x already built into Windows).

### Fastest (10 seconds)

1. Download **`Relay.exe`** (170 KB) from the [**latest release**](https://github.com/ChinmayGit8765/relay/releases/latest).
2. Double-click `Relay.exe`. *(Windows SmartScreen may prompt because the binary is unsigned: click **More info** → **Run anyway**.)*
3. Drag Relay anywhere on your screen. Press **`Ctrl+Alt+R`** anytime to bring it back.

> **Start with Windows:** Press `Win+R`, run `shell:startup`, and drop a shortcut to `Relay.exe` inside.

### Build from source (zero external dependencies)

```cmd
git clone https://github.com/ChinmayGit8765/relay.git
cd relay
source\Build.cmd
Relay.exe
```

If an older Relay is already running, right-click it and choose **Quit Relay** first.

---

## Built in One Day: Agents Reviewing Agents

Relay started as a one-day experiment where **Codex** and **Claude Code** built, attacked, benchmarked, and rebuilt each other's work:

1. **Codex (v1):** Built the initial prototype from a rough brief (*"I run 5 Claude terminals plus Codex and I can't see what any of them are doing"*).
2. **Claude Code (v2.0):** Wrote failing regression tests and a real mouse-driven Windows Terminal desktop lab, then rebuilt state detection and tab switching from scratch.
3. **Codex (v2.1):** Crafted the Path of Exile–style vector frames, cut gems, themes, and segmented progress bars—drawn 100% in WPF primitives with zero image assets.
4. **Claude Code (v2.2):** Added **Now** and **Previous** tabs, zero-AI session recaps, pinned links/files, stable window positioning, and embedded themes.

| Benchmark (verified in [`FINDINGS.md`](FINDINGS.md)) | Initial Build | Relay 2.2 |
| :--- | :---: | :---: |
| Real clicks landing on the exact tab &amp; split pane, desktop lab with stand-in sessions (`L01`–`L12`) | `4 / 12` | **`12 / 12`** |
| 10 rapid switches between two busy tabs (`L08`) | `1–2 / 10` | **`10 / 10` (0.2 s median)** |
| Automated state &amp; log regression rules (`R01`–`R21`) | `6 / 21` | **`21 / 21`** |
| CPU at rest with real active sessions | `3.6%` | **`0.3%`** |
| Window drift when toggling compact strip near screen edge (`U01`) | `+384 px` | **`0 px`** |

Full proof and raw test logs live in [`FINDINGS.md`](FINDINGS.md), [`Changes.md`](Changes.md), and [`ARCHITECTURE.md`](ARCHITECTURE.md).

---

## Controls and State Guide

### Everyday Controls

| Goal | Action |
| :--- | :--- |
| Jump to the next waiting session from any app | Press **`Ctrl+Alt+N`** (press again to cycle), or click the headline |
| Jump to any specific session | Click its row |
| Keyboard-only switching | Press **`Ctrl+Alt+R`**, then the row number (`1`–`9`), or arrow keys + `Enter` |
| Rename, hide, track steps, pick a tab, draft a ticket update, or test the work | Right-click the row (or `Shift+F10`) |
| Read what happened &amp; grab links/files | Click the chevron (`⌄`) on any row |
| Browse closed sessions (last 7 days) &amp; pinned links | Switch to the **Previous** tab; click the pin icon to keep any link/file at the top |
| Resume a closed Claude Code session | **Previous** → expand row → **Continue in a terminal** |
| Change to the small strip | Click the chevron at the top right |
| Switch themes or row sizing | Settings cog → **Appearance** ([`UI-GUIDE.md`](UI-GUIDE.md)) |
| Make Relay larger or smaller | Settings cog → **Size**, `Ctrl` + mouse wheel, or `Ctrl` with `+`, `-` or `0` (80% to 150%) |
| Move Relay | Drag it from anywhere on the widget |

### What Each Gem Means

| Gem | Status | Meaning |
| :--- | :--- | :--- |
| **Amber diamond** | `Needs you`, `Needs permission` | Claude Code is blocked waiting for your approval or reply |
| **Red cross** | `Failed` | The session reported an error or failed command |
| **Green check** | `Reply ready` | A turn finished and you have not read it yet |
| **Amber question mark** | `Quiet, check it`, `Tool open, check it` | Codex produced no output for 6+ minutes (long job or hidden approval prompt) |
| **Blue bars** | `Working` | A turn is actively running; segmented bar shows when a real step list exists |
| **Grey dash** | `Idle`, `Stopped` | Nothing waiting |

> The timestamp shows how long a session has stayed in its current state. Claude replies automatically mark as read when opened from Relay—or when you bring that tab to the front while active on your PC. Codex chats mark as read when opened from Relay.

---

<details>
<summary><b>Privacy: What Relay reads and writes on your PC</b></summary>
<br />

- **Reads:** Local Claude session records, the Codex title index, and the tail of Claude, Codex, Antigravity, Gemini CLI and Grok CLI logs on disk. It also reads the names of running processes and open windows, and the command lines of the AI tools, to see what is open. Summaries are extracted directly from text already in those logs—no AI call is made, and log contents stay strictly in memory.
- **Tab identification:** During a click, Relay may briefly add invisible characters to a target terminal title (~0.1 s) and immediately restore it, or compare console text against panes in memory only.
- **Writes:** Small local state files in `%LOCALAPPDATA%\RelayWidget\`:
  - `view.txt` (window position)
  - `names.txt` (your custom labels, preserved across `/clear` and closing)
  - `seen.txt` (IDs of replies you have read)
  - `appearance.txt` (theme and sizing)
  - `checklists.txt` (manual steps you track)
  - `pins.txt` (pinned links and files)
  - `trace.txt` (only under a test profile: row keys and timings, no text)
- **Network:** Relay itself sends nothing to any server. Needs no admin rights.
- **Hand-offs:** **Test this work** and **Draft a ticket update** open Claude Code or Codex with a prompt and the session folder. That session then runs as normal on your own account. Nothing starts until you click.

</details>

<details>
<summary><b>Known limits</b></summary>
<br />

- Tab and pane matching was proven in a desktop lab with stand-in sessions, not on every real setup. When Relay cannot prove the tab, it asks you.
- Codex approval prompts are not written to Codex logs, so `Tool open, check it` after 6 quiet minutes is the best available indicator.
- Bringing the ChatGPT (Codex), Claude or Antigravity app forward does not guarantee which individual chat inside it is active.
- What Relay can see of each product:

  | | App | Command-line tool |
  |---|---|---|
  | Claude | Code sessions with their state. Other chats: only that the app is open | State of each session |
  | GPT | Codex chats with their state. Other chats: only that the app is open | Codex sessions with their state |
  | Antigravity | Conversations with their state | Conversations with their state |
  | Gemini | Only that the app is open | State of each session |
  | Grok | Only that its window is open, also as an installed web app | State of each session |
- A closed Antigravity, Gemini or Grok session is not in **Previous**.
- Antigravity does not write an approval prompt to its log. After 6 quiet minutes the row says `Tool open, check it`.
- Elevated (Administrator) terminals and multi-monitor setups with mixed DPI scaling are not yet tested.
- Summaries reflect the latest text written to the local log; upstream provider log formats may change over time (parser lives cleanly in [`source/Sessions.cs`](source/Sessions.cs) and [`source/Recall.cs`](source/Recall.cs)).

</details>

<details>
<summary><b>Build &amp; test commands</b></summary>
<br />

- `source\Build.cmd` — compiles `Relay.exe` using the C# 5 compiler built into Windows.
- `tests\Run-Tests.ps1` — runs all automated regression, progress, theme-contrast, and recap tests (`-Before` needs the original `received` git tag, which is not in this public repository).
- `tests\Run-Lab.ps1` — real desktop verification that moves the mouse across live Windows Terminal windows (~2 minutes; `-Ui` runs window/theme checks for ~1 minute).

</details>

---

## License

MIT. See [LICENSE](LICENSE).
