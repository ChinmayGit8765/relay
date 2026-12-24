# Architecture

    Sessions.cs  records on disk  ->  Session rows         (no windows, no UI)
    Apps.cs      processes, windows ->  which AI apps and tools run now
    Agents.cs    Antigravity, Gemini, Grok records -> Session rows, and a row for each open app
    Order.cs     rows             ->  what shows, in order  (pure functions)
    Recall.cs    end of the logs  ->  Story: name, recap, outputs (worker thread, no UI)
    Locate.cs    one session      ->  its tab and pane      (worker thread)
    Switch.cs    a tab            ->  you are there         (worker thread)
    Relay.cs     timer, input, pages, the trip              (UI thread)
    Face.cs      draws Now and the strip                    (UI thread)
    Past.cs      draws Previous and the details of a row    (UI thread)
    Place.cs     one resting place; every size change is computed from it (UI thread)

Lower files never call Relay.cs or Face.cs. The one exception is `Dock.Trace`, which writes only under a test profile.

## How a click finds its tab

1. Ask Windows which terminal window owns that Claude process. Bring it forward.
2. Only one tab and one pane: done.
3. A remembered tab, by its UI Automation id: check its screen text. Equal: done. Not equal: go on.
4. Mark: add invisible characters to that process's title. The tab that shows them is the tab.
5. Screen: compare the text on that process's console with each pane. Needs a clear winner.
6. No proof: ask the person once, then remember.
7. Check the result: right window in front, tab selected, pane has keyboard focus. Only then, and only with a proof or your own choice,
   mark a reply as read.

Only one search runs at a time. A newer click stops an older search.

## Where a symptom lives

| Symptom | Go to |
|---|---|
| Click lands on the wrong tab, or Relay asks | `Locate.cs`; run the lab, then read `trace.txt` in its profile folder |
| Right tab, but typing does nothing | `Switch.cs`, `FocusPane` |
| A Claude state is wrong | `Sessions.cs`, `FromClaude` and `Finished` |
| A Codex state is wrong or late | `Sessions.cs`, `ReadLog` and `FromCodex` |
| An app or a tool is missing, or a helper shows as a tool | `Apps.cs`, `App` and `Tool` are pure rules |
| An Antigravity, Gemini or Grok state is wrong | `Agents.cs`, one function for each |
| A session is missing | `Order.cs`, `Shown`; then `Reader.Live` |
| Rows move under the pointer | `Order.cs`, `Hold`; `Relay.cs`, `Held` |
| The window jumps or creeps | `Place.cs`, `Fit` is pure; `rest` changes only on a drag |
| A name, summary or link is wrong | `Recall.cs`, `Talk` has the rules, no files |
| A closed session is missing | `Recall.cs`, `Past`: it skips robot runs, runs in Temp, copies and empty ones |
| Soft text on one monitor | `app.manifest` |
| A provider changed its file format | `Sessions.cs` for state, `Recall.cs` for summaries |
