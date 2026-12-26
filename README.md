# Djose Skip practice HUD

A **practice and learning tool** for the Djose Skip in **Final Fantasy X HD Remaster** (PC). It shows, live and in the game
picture, what each attempt did and why it worked or failed.

It is a mod for the [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) framework, built and tested on version 1.1.0.

> [!IMPORTANT]
> **For practice and learning only. Do not use this mod in a live run.**
>
> - It gives live information that a runner is not allowed to have in a run.
> - The HUD's title shows in recordings on purpose, so a run played with the mod can be recognised.
> - Hiding, covering or removing the HUD or its title does not make it allowed.
> - Before you start a run, start the game without this mod.
>
> By installing it you accept that using it in a run breaks the leaderboard rules. What happens then is up to the moderators.

Status: in development, not released.

## What it shows

| Part | Where | What it tells you |
|---|---|---|
| Title | Top centre | Always on while the mod is loaded, with the attempt number |
| Frame bars | Bottom left | Tidus's Talk + Run + Hold against the Crusader's Pray + Spin + Stay, growing frame by frame, then the verdict and result |
| Session chart | Centre left | A pie chart of this session's results: success, chocobo too fast, Clasko too fast, Priest position, encounter, overstep. Resets before the trigger are not counted |
| Turbo and dialogue (test) | Centre left | Your turbo's real speed as the game sees it, its beats (see below), how often the Crusader's 1-line and 2-line texts take each number of frames to clear, and how many stops he walks on between talks (2+ is a double step) |
| Road strip | Right | The road from above with everyone on it, and zoomed-in boxes at the Crusader, at W3 and following Tidus |
| Log | Bottom right | Every event with its frame number |
| Road markers | On the ground | A dot at Tidus's centre, and a green outline of where to stand beside the Priest |

Press **F7** in the game to turn each part on or off and to change the text size. The title cannot be turned off.

## It shows in recordings

Mods normally draw after OBS's Game Capture has copied the frame, so they are missing from recordings unless "Capture
third-party overlays" is ticked. This HUD is drawn earlier, so that it shows in Game Capture with OBS's default settings.
If that ever stops working, the HUD turns itself off and shows a notice instead, and attempt details are kept out of the
log until it is back.

The HUD is part of the game's own picture by the time OBS copies it, so it does not depend on that OBS setting, and the F7
menu has no switch for the title. It is not proof against someone covering part of the video or editing the mod. Doing either
to hide the mod in a run is deliberate, and is not allowed.

## Changing the mod

Fixes, translations and versions for other skips are welcome. The licence lets you change the code, but it does not make the
mod, or any version of it, allowed in runs. Please keep the title always on and in the recorded picture. Notes for AI coding
assistants are in [AGENTS.md](AGENTS.md).

## Installing

1. Install [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit/blob/main/docs/guides/guide-install.md) and what it needs.
2. Copy the `djosehud` folder into Fahrenheit's `mods` folder.
3. Add a line with `djosehud` to the file `mods/loadorder` (make an empty file with that name if there isn't one).
4. Start the game from Fahrenheit's launcher, `fhstart`.

To remove it, delete the `djosehud` folder and its line in `loadorder`.

The mod only reads the game's state, draws on the picture and writes its own logs. It does not change the game or your save files.

## Reading the turbo beats

The game looks at the button once per frame, so the fastest press it can see is one every 2 frames (66.7 ms).

- **ok**: the press came 2 frames after the last one, on time.
- **skip**: it came a frame late. Every turbo slower than 66.7 ms has to do this now and then; the slower it is, the more it skips (about 5% at 68.4 ms, 11% at 70.4 ms, 22% at 74 ms).
- **miss**: the game never saw a press, so the gap was 4 frames. This happens when the turbo is as fast as the game can see or faster, or uneven.

## Your sessions in a spreadsheet

The mod collects its numbers in `logs/djosehud_sessions.csv` in the Fahrenheit folder, which opens in Excel or Google Sheets.
It has one line per session: results, mod version, real turbo speed, skipped and missed presses, dialogue lengths, and how often the Crusader stepped 0, 1 or 2+ stops.
Counts such as `26x27 27x3` mean Talk 26 came up 27 times and Talk 27 three times.

To compare turbo settings, press **F7** and flip **Start these numbers again** after each change: the numbers so far keep
their line and a new one starts. The last column is free for your own notes, for example which setting it was. Close the
spreadsheet while you play, or the mod cannot save to it.

## Reporting a problem

Every time the game starts, Fahrenheit makes a new folder in `logs`, named after the date and time. Zip the folder from the
session with the problem and send that. It holds everything the on-screen log showed (`DjoseHud.DjoseHudModule.log`), your
HUD settings, and Fahrenheit's own messages. Say roughly when it happened and what you expected to see.

## Known limits

- Timings are best known for Japanese text. Chinese and English have less data behind them.
- The settings menu is in English for every game language.

## Building

Needs the .NET 11 SDK. Close the game before copying a new build over the old one.

```
dotnet build -c Debug
```

The mod ends up in `artifacts/deploy/dbg/mods/djosehud`.

## Testing

```
dotnet test
```

These tests in `tests` need neither the game nor Windows. They play made-up attempts with every outcome, and check the turbo
and dialogue numbers, the files the mod writes and what each widget shows. GitHub runs them on every push.

`tools/earlytest` draws the real HUD in a small window without the game (Windows, with the 32-bit .NET 11 runtime). It checks
that each widget is in the picture at the point where OBS copies it, and that the title is there with everything switched off.

Reading the game's memory can only be checked in the game: play an attempt and compare the log with what happened.

## Licence

MIT, see [LICENSE](LICENSE). Based on the Fahrenheit template mod.
