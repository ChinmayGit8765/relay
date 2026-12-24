# tests

Entry: `Run-Tests.ps1` (seconds, safe) and `Run-Lab.ps1` (two minutes, takes the mouse).

For the current copy use the normal run. The optional -Before mode requires the original repository and tag.
- `AppearanceChecks.cs`: theme selection, step validation and manual overrides
- `Stories.cs`: names, summaries, Previous, place, and the pictures
- `Detect.cs`: which apps and tools run, and the states of Antigravity, Gemini CLI and Grok CLI
- `LabUi.cs`: the window itself on the real desktop. `Run-Lab.ps1 -Ui`, and `-UiBefore` for 2.1 as received
- `Run-Tests.ps1`: builds, runs the rules, checks file sizes and READMEs, writes `..\manifest.json`
- `Regressions.cs`: the rules. Each FIXED case carries a note that says what was wrong and what changed
- `Run-Lab.ps1`: builds and runs the desktop test. `-Before` adds the received build
- `Lab.cs`: real clicks on real windows with stand-in sessions
- `FakeClaude.cs`: a stand-in named `claude.exe`. It prints an id and sets a title. No AI
- `results`: the last output of each run

FIXED means: red on the received source, green now. Cases N01 and up test new functions, so they have no red run
in these rules. GUARD means: it worked before and must keep working.

The one thing people get wrong here: green here is not "seen in real use". The stand-ins are not real Claude sessions.
