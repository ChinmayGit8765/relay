# source

The whole widget. `Build.cmd` compiles it with the C# 5 compiler in Windows, so no newer C# syntax.

Entry: `Relay.cs`. Read `..\ARCHITECTURE.md` first.

Visual changes live in the following files.
- `Appearance.cs`: themes (inside the program, or themes.json next to it), the preview and saved preferences
- `Artwork.cs`: the card, badges, switches and progress bars
- `Look.cs`: buttons, scroll bar and tooltip in the theme
- `Progress.cs`: counts plan steps and handles manual tracking

The underlying Relay files remain alongside them.
- `Relay.cs`: window, polling, input, pages, the trip to a session
- `Face.cs`: draws the list and the strip
- `Place.cs`: where the window stands, how it grows, drag
- `Past.cs`: the Previous tab, details of a row, pins, continue
- `Recall.cs`: reads the end of the logs and makes names and summaries
- `Order.cs`: what shows and in which order
- `Sessions.cs`: reads Claude and Codex records
- `Apps.cs`: tells which AI apps and command-line tools run now, and which process holds a file
- `Agents.cs`: reads Antigravity, Gemini CLI and Grok CLI records, and adds a row for each open app
- `Reach.cs`: the trip to an app window
- `Locate.cs`: finds the tab and pane of a process
- `Switch.cs`: moves the person there and checks the result
- `app.manifest`: sharp text on every monitor, no admin rights
- `Build.cmd`: the build
- `Relay.ico`: the icon

The one thing people get wrong here: a Windows call that returns "true" means "allowed", not "done". Look at the result.
