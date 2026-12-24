# What changed in Relay 2.4

- **Size:** Settings has a size from 80% to 150%. `Ctrl` + mouse wheel and `Ctrl` with `+`, `-` or `0` do the same.
- **Settings cog:** the open panel has a cog. It replaces the three dots. The tray menu has the same name.

# What changed in Relay 2.3

- **Look:** two standard themes, Light and Dark. Relay follows the Windows setting. The Path of Exile look is a mod in the branch `mod/poe-style`.
- **Place:** Relay opens above the clock and grows up from the taskbar. Near an edge it goes to the edge. Your saved position is reset one time.
- **Size:** both tabs and all pages have the same height, so the tabs do not move.
- **Tray:** a click shows or hides Relay. A right-click opens a normal menu.
- **Appearance** moved from the header to Options.
- **Apps and tools:** every open AI app and command-line tool has a row: Claude, ChatGPT, Codex, Antigravity, Gemini and Grok. Without a session to show, the row says `Open`.
- Antigravity, Gemini CLI and Grok CLI sessions show their state.
- A session of the Claude app opens the Claude app, not a terminal.

# What changed in Relay 2.2

2.2 starts from the 2.1 that Codex made. The state and click code from 2.0 is still there.

## What you see

- **Two tabs at the top: Now and Previous.** They do not move. The old "Previous" was a link at the bottom that moved when you clicked it.
- **Previous** keeps closed Claude and Codex sessions for seven days: what happened, what you asked, demo links, files and pull requests.
- **Pins** keep a link or a file at the top of Previous.
- **The arrow on a row** opens the same summary for a session that is open.
- **Names** are `Project · Objective`. Your own name always wins, and it stays with the session.
- **The second line of a row** says what matters now: the question, or the result.
- **Options** are On/Off rows. Each page has a way back to the page before it.
- **Testing and tickets:** the words fit any ticket system. There is no ticket key in a menu when the session has none.

## Themes

Click the palette. The four themes are inside the program, so `Relay.exe` works alone.
For your own look, put `themes.json` next to `Relay.exe`. Relay reads it when it changes. A broken file keeps the last good look.

## Progress bars

A bar shows only when a session has a real step list, or when you set the steps. Nothing moves when nothing changes.

## Removed

The moving stripes, the empty bars, and the footer link.
