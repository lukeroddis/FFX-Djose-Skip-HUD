# Changelog

The version shows in the HUD's title, at the top of every log, in the sessions file and in
Fahrenheit's mod list. The middle number goes up for new features, the last one for fixes. 1.0.0 will be the first release.

## 0.5.1 (not released yet)

- Encounter Widget: a pause no longer adds a frame to Wait or lowers the Risk. Everyone stands still in the frame a pause starts, so Tidus has
  run just as far when the danger is over. The strip at the bottom, and the warnings about W1, W2 and W3, leave out the frames of every pause too

## 0.5.0 (2027-01-01)

- The widgets are only on screen on the Djose Highroad, and for 10 seconds after you leave it. They stay up through a soft reset, on
  the title screen and in the load menu, for as long as you like. The title is still on screen everywhere, and the session's numbers are kept wherever you go
- New in the F7 menu: Hide in Battles and Menus, off by default. It hides the widgets and road markers in encounters, the triangle menu
  and the Escape menu, where they can cover the game's own. A pause does not hide them
- The road markers by the Priest come up when you get as near to him as W3. From further away they looked like broken pixels
- New Encounter Widget, under the session chart: how far you have run since the last encounter, and the risk of one ruining the skip if you
  trigger now, and with a wait of 15 or 30 frames. After the trigger it shows your wait and what it did to the risk. The distances are in the log and the sessions file too.
  The strip at the bottom is the race from the trigger to the Priest: an encounter in the red parts ruins the skip (his prayer and W1, W2, W3), and each one you get leaves a mark
- When the Hold was right but the race went wrong after an encounter, the result says "probably an encounter", with when they came and
  the corner they were near, and the chart counts it as Encounter. It was "the race went wrong", counted as Other
- An encounter just after his release is called "likely ruined" only when the chocobo is turning at W1: 1 to 9 frames after it on X, 1 to 8 on X-1.
  Before, it was anything up to 12, and one attempt with that warning was a success. After a pause during the Hold, the frames for W2 and W3 were one off
- The frames that do harm at W2 and W3 are corrected. W2: 181 and 182 after the trigger from X, 181 to 185 from X-1. W3: 388 to 395 from X, 387 to 393 from X-1
- Your position at the Priest is judged where you start talking to him. Before, it could be a few frames too early, and a success while
  running in was called "too far away". If you never talked to him, the result now says so
- The game's language is read from the running game, not from its settings file. With the text switched in Fahrenheit's own settings,
  the log's "usually 25 from X" and the language in the sessions file were those of the settings file. Results were not affected
- Numbers always have a decimal point. On a computer set to, say, German, some had a comma
- The code is tidied up and split into parts another skip's HUD could reuse and parts that are only about the Djose Skip, with more
  tests and a guide to it (docs/CODE.md). Everything else works as before

## 0.4.2 (2026-12-30)

- The W3 line in the log is green only when the Hold was right and the chocobo is exactly as far behind Clasko as it should be:
  12.8 u from X, 13.8 u from X-1. Otherwise it is grey. Before, a Hold one frame too long from X could still show it in green
- With the game in Chinese, Hold 131 from X was called "Correct Hold" in green, under a red "Chocobo held 131 frames (X needs
  132)". It is a frame too short, as in every language, and now says so. The result and the session chart had the same mistake
- The Frame Widget always writes "Spin" with its number under the Crusader's bar. From 7 frames up it was mostly a bare number inside
  the bar, and after a Stay a long Spin was not written at all
- With the PC Booster's 2x or 4x speed-up on, every step the game runs is counted. Before, only one step in 2 or 4 was, so Hold, Spin,
  the W3 distance and the pincer came out wrong, and with them the reason for a fail. The "not valid" messages are gone
- Time spent paused or in the triangle or Escape menu is left out of every count. Each pause during the Hold makes it a frame shorter, so
  "Pause" now has its own block in the Frame Widget, after Talk and Run, and its number in the log. The menus change nothing
- Removed the Japanese and Chinese language files, which were copies of the English one

## 0.4.1 (2026-12-28)

- An encounter while Clasko and the chocobo turn at W3 (or at W2) ruins the race even with the right Hold. The log now says so when
  it happens, and the result gives it as the reason
- The HUD is now drawn only through Fahrenheit's own drawing step. The mod no longer changes the game's graphics function table
  while it runs. OBS's Game Capture therefore leaves the HUD out unless "Capture third-party overlays" is ticked (see the README)

## 0.4.0 (2026-12-27)

- New areas to stand in by the Priest, on the road and in the Zoom-In View: green works whenever you get there, blue only if
  Elma pushes Tidus while he is talking to the Priest, white only after she has run past
- If you are already talking to the Priest when Elma arrives, the log says that she pushed Tidus and from where, and the
  position is judged from there. Before, most of these successes were called a bad position
- The log says how far the position was from the nearest area that works, and which way, for example "1.2 u too far left",
  or that Tidus was too far away to be talking to the Priest
- The position is read just before Clasko or the chocobo first touches Tidus. In front of the Priest it could be about 3 u off
- "Chocobo too fast" and "Clasko too fast" are now "Hold too short" and "Hold too long", also in the sessions file (lines
  already there are kept). If the Hold was right and something else upset the race, it counts as Encounter or Other

## 0.3.7 (2026-12-26)

- New name and address for the project: https://github.com/lukeroddis/FFX-Djose-Skip-HUD
- Marked as a Windows program, which clears the build warnings. Nothing changes in the game

## 0.3.6 (2026-12-26)

- The widgets no longer overlap at bigger text sizes or on smaller screens: the left side moves up as it grows, and stops
  growing once it fills the screen's height
- The log takes at most just under half the screen's height
- No more faint lines inside the session chart's slices

## 0.3.5 (2026-12-26)

- Fewer settings: the target line and verdict now always show with the Frame Widget, and the turbo numbers can no longer be
  reset. To try another turbo setting, start a new session
- Clearer names and shorter descriptions in the F7 menu

## 0.3.4 (2026-12-26)

- An overstep is counted as soon as the Crusader reaches X+1 before you cross the trigger, not at the next reset

## 0.3.3 (2026-12-26)

- Code tidied up, with no change to what the HUD shows or writes
- Unit tests for every attempt outcome, the numbers, the files and what each widget shows

## 0.3.2 (2026-12-26)

- Clearer notices that this is a practice and learning tool, not allowed in live runs: README, code files, and AGENTS.md
  for AI assistants. The mod itself works as before

## 0.3.1 (2026-12-26)

- While the HUD cannot be drawn, attempt details are not written to the log or the sessions file either. They are
  written once it is back

## 0.3.0 (2026-12-26)

- Turbo widget: a Beats line with the share of presses on time, skipped (a frame late) and missed by the game
- Sessions file: columns for skipped and missed presses. A file from an older version is brought over, notes included
- The version shows in the title

## 0.2.0 (2026-12-26)

- Sessions file, `logs/djosehud_sessions.csv`: one line per session, or per turbo setting
- Clearer log: one line per talk, "SUCCESS" only for the final result, no test output
- "Chocobo lined up behind Clasko" (Hold 133 and 134 from X) now counts as "Clasko too fast"
- Loading a save no longer counts as an attempt

## 0.1.0 (2026-12-24 to 26)

- First version: frame bars, session chart, road strip with close-ups, log, road markers, turbo and dialogue widget
- Drawn early, so that it shows in OBS recordings with the default settings
