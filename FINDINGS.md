# Relay: what was wrong, what changed, what is proven

2026-12-16. All work is in `C:\relay`. The original Codex folder is not changed.

## Version 2.2: the window itself

2.1 added themes, options, bars and a "Previous" link. I ran the same window test on 2.1 as received and on 2.2.

| What you feel | Case | 2.1 | 2.2 |
|---|---|---|---|
| Open and close the strip near the bottom of the screen | U01 | it climbs 384 px and stays there | same place |
| Click Previous | U04 | the button jumps 448 px away | 0 px |
| Change a theme with the keyboard | U03 | focus goes to the first theme | stays on your theme |
| Drag Relay by a row | U07 | it does not move | it moves and opens nothing |
| `Relay.exe` without `themes.json` | U06 | one theme and an error | four themes |
| CPU with a stand-in session at work | U05 | 3.3% of one core | 0.7% |
| CPU with your real logs | by hand | 4.1%, your running copy | 0.6%, test copy |

### Causes and fixes
- **The jump (U01).** The window was moved in two steps, and each new size was computed from the last place. The error added up.
  `Place.cs` keeps one resting place. Every size is computed from it, and place and size change in one Windows call.
- **The odd drop-down (U04).** It was a link under the list, so a longer list pushed it away. It is now a tab at the top.
- **Themes (U03, U06).** Each click built the page again and lost the focus. Focus and scroll are now kept. The themes are in the program.
- **Themes that did not reach all parts.** Buttons, scroll bar and tooltips used Windows colours. `Look.cs` gives them the theme.
- **CPU (U05).** The stripes moved all the time. They also said "progress" when there was no number. They are gone.
- **Names.** The project comes from the folder, or from the files the session works on. This helps because many sessions start in your home folder.

### Previous
It reads text that is already in the logs: the recap that Claude writes, or the last reply. It makes no AI call and sends nothing.
On this PC, the last 7 days gave 60 candidates. 36 were automatic runs in Temp or copies of the same talk, so Relay hides them. 24 remain,
19 have a project name, and 20 have a link or a file. The first read takes 0.4 s in the background, later reads about 4 ms.

### What went wrong on the way
- The first names were weak: 7 of 60 had a project. The files in the tool calls gave the answer.
- A count on real logs showed four equal rows for one test run. My synthetic cases did not show it.
- The screen locked during the desktop test. The click guard stopped the test, so no click went to another app.

### Not proven in 2.2
- **The mouse drag and keyboard focus (U07, U03)** passed on 2.2. After that I changed only `Recall.cs`. The screen was then locked, so the
  last run skipped them. `ui-after.txt` shows the skip.
- **The full click test from 2.0 (20 cases)** was not run on 2.2. It needs an unlocked screen and your mouse.
- **Continue in a terminal** is tested with a stand-in `claude.exe`, not with a real session.
- Two monitors with different scale, Narrator, and real use by you.

The rest of this document is about 2.0.

## The short version

The idea is good. The received build often failed at its one promise: one click to the right session.

| | Received | Now |
|---|---|---|
| Real clicks that reach the right place (L01 to L12) | 4 of 12 | 12 of 12 |
| Ten clicks between two busy tabs | 1 or 2 of 10 | 10 of 10, middle 0.2 s |
| Rules R01 to R21 | 6 of 21 | 21 of 21 |
| CPU at rest, same real sessions, same 20 seconds | 3.6% of one core | 0.3% |
| Replies that end before Relay opens | not shown | shown |
| Sharp text on a second monitor | no | on in Windows, not yet looked at |

"Now" is **built** and **tested with stand-in sessions**. It is **not yet used by you** with your real sessions.

## How to read the proof

- **R cases** run from one test file on both builds. They are red on the received source and green now.
- **L cases** are real mouse clicks on real Windows Terminal windows. After a click, the pane that has keyboard
  focus must show the id of the session that was clicked. Relay's own opinion does not count.
- **N cases** test new functions. The received build has nothing to call, so they have no red run.
- The note next to each case is in `tests\results\after.txt` and `tests\results\lab-after.txt`.

## Findings, worst first

### 1. A click could land on the wrong tab, or on no tab
- **You saw:** Relay asked you to choose again and again, or opened the wrong tab.
- **Cause:** it matched tabs by title. Claude 2.1.348 puts a moving sign (◐ ◑) before its title. The received list of
  signs did not have them. The memory of your choice also held the title, so it was lost when the sign moved.
- **Fix:** `Locate.cs` and `Switch.cs`. Relay adds ten invisible characters to the title of that exact process and looks
  for the tab that shows them. Then it puts the title back. A tab is remembered by its own Windows id.
- **Why it is better:** it is a proof, not a guess. Equal names, moving signs and moved tabs do not matter.
- **Proof:** R01, R02, L01, L08, L11.

### 2. Split panes and renamed tabs could not be found
- **You saw:** "choose a tab", each time.
- **Fix:** `Locate.Compare`. Relay compares the text on that session's screen with each pane. It needs 60 percent equal text
  and a lead of 20 points. The text stays in memory.
- **Why it is better:** this was a stated limit. It is now 12 of 12, with no question to you.
- **Proof:** L03, L05, L06, L09, N07, N10.

### 3. The right tab opened, but typing did nothing
- **Found by:** the desktop lab, in my own first version. The received build has the same fault.
- **Cause:** when a program selects a tab that is already open, Windows puts the keyboard on the tab strip.
- **Fix:** `Switch.FocusPane`. An open tab is not selected again, and the pane must hold the keyboard.
- **Proof:** L08 went from 3 of 10 to 10 of 10.

### 4. Finished replies were missed
- **You saw:** a session that was "idle" although a reply waited.
- **Cause:** Relay had to see "busy" first. It looks every 2 seconds, so it missed short turns and everything before it opened.
- **Fix:** `Reader.Finished` compares the times in the record.
- **Proof:** R03, R04.

### 5. Codex state was late, wrong or gone
- **Long turns:** Relay read the last 192 KB of a log. Real turns on this PC reach 2 MB. It now reads from the last
  known line, and looks back up to 16 MB at the start. R10, R11.
- **Old file time:** Windows updated the time of an open log up to 26 minutes late, so live chats could disappear.
  The time now comes from the last record. R12.
- **Silent work:** a job with no output for 6 minutes left the list. It now shows "Quiet, check it" or "Tool open, check it". R13.
- **Stopped turns** left the list at once. They now stay for 25 minutes. R14.
- **System chats** that you did not start are not shown. R15.
- **Hidden rows** came back at each event. R16.

### 6. Rows moved under the pointer
- **You saw:** you aimed at one session and opened another.
- **Fix:** `Order.Hold`. While you point at the list, rows keep their place. An ended row stays, dimmed.
- **Proof:** N01, L12.

### 7. "Seen" was not true
- **Cause:** a reply was marked as read when Windows accepted the request, not when the window was there.
- **Fix:** Relay checks the window, the tab and the keyboard. A reply that you read in its own terminal also counts.
- **Proof:** N04, N05, L14, L21.

### 8. One bad read removed a session
- **Cause:** Claude writes its record again in place. A read in the middle of that write lost the row.
- **Fix:** the last good row stays. A warning needs three bad reads in a row. Two terminals on one conversation give two rows.
- **Proof:** R05, R06.

### 9. It used CPU all day
- **Measured:** 3.6 percent of one core against 0.3 percent now, with the same real sessions. An earlier sample gave 7 percent.
- **Change:** the endless animation is gone. I did not test it alone, so it is the likely cause, not a proven one.
- **Not better:** memory is still about 180 MB. The received build had 216 MB.

### 10. The screen
- **One thing first:** a large line says what waits, for example "2 need you". A click goes there. The next click goes to the next one.
- **Keyboard:** Ctrl+Alt+N goes to the next waiting session from any app. Number keys work only while you see the numbers.
- **Shape and words:** each state has its own sign and words, so color is never the only signal.
- **Screen reader:** each row says name, state, age, app and folder.
- **Removed:** the footer and the animation. The Jira and UAT buttons moved to the right-click menu.
- **Proof:** N02, N09, N14, L13, R21.

## Stated limits that are now gone

| Stated limit | Result |
|---|---|
| Two tabs with the same name cannot be told apart | They can: L01, L02 |
| Split panes are not possible. My own reviewer also said that it was not worth it | It is possible: L05, L06 |
| A renamed tab needs your choice | It does not: L03, L09 |
| A silent Codex job cannot be shown | It shows as "check it": R13 |
| Replies before Relay opens are lost | They are shown: R04 |

## The climb: where the route changed

1. **Route one: a better title match.** It fixed the moving sign. It failed on equal names and renamed tabs.
   From there I could see that a title can never be a proof.
2. **Route two: mark the process.** The lab found the tab in 27 to 103 ms. It failed on renamed tabs and on the other half of a split.
3. **Route three: compare the screen.** It found them. My 30 rules were all green, and I could have stopped here.
4. **The real desktop said no.** The first run with real clicks: 6 of 16 failed. The rules saw none of it. The keyboard focus was wrong.
5. **A split changes line breaks.** I compared whole lines, and one pane scored only 45 percent. Pieces of eight letters, without line breaks,
   gave 80 percent or more. Wrong panes score about 10.
6. **A reviewer attacked my version.** It found ten more points. The important ones: two quick clicks could mix two searches, a wrong choice lasted
   forever, and one bad Codex log hid all the others. These are fixed: L18, L19, L21, N11, N12, N13.
7. **My own test made a mistake.** In one run, two test clicks went to the top left corner of your screen and brought **Outlook** to the front.
   The lab now clicks only when the pointer is over the Relay that it started. I did not look into Outlook. Please check that nothing is open or changed there.

Two of my own tests were also wrong at first. One passed for the wrong reason, because its test name had one letter. Both are corrected.

## What I removed

- The `UAT` folder. It tested a bike booking page, not Relay.
- `Guide.md`, `Research.md` and the old pictures. `README.md` replaces the guide.
- Checks that could never fail, and the final PASS that ignored a lost focus.

All of it is still in git, under the tag `received`.

## What is still not solved or not proven

| Point | Status |
|---|---|
| Your real sessions | Relay listed all 3 with a state. I did not click them |
| Codex asks for approval | The logs do not contain it. "Tool open, check it" after 6 minutes is the best available sign |
| Codex error event | The name `error` is an assumption. No log on this PC has one |
| Codex desktop chats | Relay sees that the app is in front, not that the right chat is open |
| A Codex reply that you read inside Codex | Relay cannot see it. It stays "ready" for up to 25 minutes |
| A terminal that runs as administrator | Not tested. Windows probably blocks the proof, so Relay may ask you |
| Other terminal apps, for example VS Code | Not tested |
| Two monitors with different scale, unplugging a monitor | Not tested by eye |
| Narrator | Row names are tested. Not heard |
| A new version of Claude or Codex changes its files | It can break the list. Only `Sessions.cs` must change |

## Start it

1. Right-click the old Relay, then select **Quit Relay**. The old one and the new one use the same lock.
2. Run `C:\relay\Relay.exe`.
3. To go back, quit it and start the old file again.

## Test it again

- `C:\relay\tests\Run-Tests.ps1 -Before` takes seconds and is safe.
- `C:\relay\tests\Run-Lab.ps1 -Ui -UiBefore` runs the window test on 2.2 and 2.1, about two minutes, with your mouse.
- `C:\relay\tests\Run-Lab.ps1 -Before` takes about five minutes and uses your mouse. Do not touch the PC while it runs.
