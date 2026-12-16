# Relay

**A desktop widget for people who run five AI coding agents at once and keep losing track of them.**

Relay sits on the edge of your Windows desktop like a little Path of Exile inventory panel.
It watches your Claude Code terminals and Codex chats, and tells you at a glance which one needs you,
which one is still working, and which one just finished. Click a row and you land in that exact terminal tab and pane.

![Relay in the Ember theme](previews/ember-now-details-previous.png)

- **No new harness.** Keep working in Claude Code, Codex and ChatGPT exactly as you do now. Relay only reads the logs they already write.
- **No account, no API key, no server.** It sends nothing anywhere. No AI call is made.
- **One 170 KB `.exe`.** Built with the C# compiler that ships with Windows. No Electron, no installer, no admin rights.
- **Game-y on purpose.** Gems for states, segmented progress bars when a session has a real step list, a carved metal frame.
  Four themes built in, and your own in a JSON file. See the [UI guide](UI-GUIDE.md).

## Quick start

Needs Windows 10 or 11 (the .NET Framework 4.x that Windows already has).

**Fastest:** download `Relay.exe` from the [latest release](https://github.com/ChinmayGit8765/relay/releases/latest) and run it.
Windows SmartScreen may warn you because the file is not signed: click **More info**, then **Run anyway**.

**From source:**

```cmd
git clone https://github.com/ChinmayGit8765/relay
cd relay
source\Build.cmd
Relay.exe
```

Relay opens on the right side of your screen. Drag it anywhere. **Ctrl+Alt+R** brings it back.
To start it with Windows, put a shortcut to `Relay.exe` in `shell:startup`.

## How it came to be

Relay was built in one day, as an experiment in agents reviewing agents:

1. **Codex** built the first version from a rough brief ("I run 5 Claude terminals plus Codex and I can't see what any of them are doing").
2. **Claude Code** took it apart, wrote regression cases that failed on the received build, and rebuilt state detection and tab switching
   (correct clicks went from 4 of 12 to 12 of 12, CPU at rest from 3.6% to 0.3%). See [FINDINGS.md](FINDINGS.md).
3. **Codex** added the Path of Exile look, themes and progress bars (2.1).
4. **Claude Code** added Now and Previous tabs, summaries, names and pins (2.2). See [Changes.md](Changes.md).

The tests in `tests\` still carry those before and after results.

---

# Relay 2.2 manual

[What changed in 2.2](Changes.md). [What was wrong, with the proof](FINDINGS.md). [Change the look](UI-GUIDE.md).

Start `Relay.exe`. If an older Relay is running, quit it first: right-click it, then **Quit Relay**.

## Use it

| You want to | Do this |
|---|---|
| Go to the session that waits | Click the big line at the top, or press **Ctrl+Alt+N** from any app |
| Go to the one after that | Press **Ctrl+Alt+N** again |
| Go to any session | Click its row |
| Use the keyboard | **Ctrl+Alt+R**, then the number on the row. Arrow keys and Enter also work |
| Rename, hide, pick a tab, set steps, draft a ticket update or test the work | Right-click the row (keyboard: Shift+F10) |
| See what happened in a session | Click the arrow on its row: what it waits for, what happened, what it made |
| Find a closed session, a demo link or a file | Click **Previous** at the top |
| Keep a link or a file | Click the pin next to it. It stays at the top of Previous |
| Start a closed Claude session again | Previous, open the row, **Continue in a terminal** |
| Change the look | Click the palette. More in the [UI guide](UI-GUIDE.md) |
| Move Relay | Drag it from any place |
| Make it small | Click the arrow at the top right |

## What a row says

| Sign | Words | Meaning |
|---|---|---|
| Amber diamond | Needs you, Needs permission | Claude reports that it waits for you |
| Red cross | Failed | The session reported a failure |
| Green check | Reply ready | A turn ended and you have not looked yet. It does not mean the work is right |
| Amber question mark | Quiet, check it. Tool open, check it | Codex wrote nothing for 6 minutes. It can be a long job or an approval prompt |
| Blue bars | Working | A turn is in progress. A progress bar shows only when the session has a real step list |
| Grey dash | Idle, Stopped | Nothing to do |

The time is how long the session has been in that state. A reply counts as read when you open it from
Relay, or when its Claude tab is in front and you use the PC. A Codex chat counts as read only when you open it from Relay.

## What it reads and writes

- Reads: the Claude session records, the Codex title index, and the end of the Claude and Codex logs on this PC.
  The summaries come from text that is already in those logs. No AI call is made. Contents stay in memory.
- For one click it can add invisible characters to a terminal title for about 0.1 second. It puts the title back.
- For a split pane or a renamed tab it compares the text on the screen, in memory only.
- Writes: `%LOCALAPPDATA%\RelayWidget\view.txt` (position), `names.txt` (your labels) and `seen.txt` (ids of replies you have read). It also writes `appearance.txt` (look), `checklists.txt` (steps you set) and `pins.txt` (links and files you pin).
- Sends nothing to any server. Needs no admin rights.

## Limits that remain

Codex approvals can be invisible. A frontmost Codex window does not confirm the intended conversation opened. Elevated terminals and two monitors with different scale are not tested. A summary is only as good as the last text in the log. Provider file formats can change.

## Build and test

- `source\Build.cmd` builds `Relay.exe` with the compiler that Windows already has.
- `tests\Run-Tests.ps1` runs the rules. The optional `-Before` mode requires the original Git repository and tag.
- `tests\Run-Lab.ps1` is the real desktop test. It moves your mouse for about two minutes. `-Ui` runs the window checks, about one minute.

## Licence

MIT. See [LICENSE](LICENSE).
