# Djose Skip practice HUD

An on-screen practice HUD for the Djose Skip in **Final Fantasy X HD Remaster** (PC). It shows, live and in the game
picture, what each attempt did and why it worked or failed.

It is a mod for the [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) framework, built and tested on version 1.1.0.

> [!IMPORTANT]
> **For practice only. Do not use it in runs.** The leaderboard rules allow only the FFX Speedrun Mod; anything else is
> decided case by case by the moderators.

Status: in development, not released.

## What it shows

| Part | Where | What it tells you |
|---|---|---|
| Title | Top centre | Always on while the mod is loaded, with the attempt number |
| Frame bars | Bottom left | Tidus's Talk + Run + Hold against the Crusader's Pray + Spin + Stay, growing frame by frame, then the verdict and result |
| Session chart | Centre left | A pie chart of this session's results: success, chocobo too fast, Clasko too fast, chocobo behind Clasko, Priest position, encounter, overstep. Resets before the trigger are not counted |
| Turbo and dialogue (test) | Centre left | Your turbo's real speed as the game sees it, and how often the Crusader's 1-line and 2-line texts take each number of frames to clear, and how many stops he walks on between talks (2+ is a double step) |
| Road strip | Right | The road from above with everyone on it, and zoomed-in boxes at the Crusader, at W3 and following Tidus |
| Log | Bottom right | Every event with its frame number |
| Road markers | On the ground | A dot at Tidus's centre, and a green outline of where to stand beside the Priest |

Press **F7** in the game to turn each part on or off and to change the text size. The title cannot be turned off.

## It shows in recordings

Mods normally draw after OBS's Game Capture has copied the frame, so they are missing from recordings unless "Capture
third-party overlays" is ticked. This HUD is drawn earlier, so that it shows in Game Capture with OBS's default settings.
If that ever stops working, the HUD turns itself off and shows a notice instead.

This makes the HUD hard to hide by accident. It is not proof against someone editing the mod.

## Installing

1. Install [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit/blob/main/docs/guides/guide-install.md) and what it needs.
2. Copy the `djosehud` folder into Fahrenheit's `mods` folder.
3. Add a line with `djosehud` to the file `mods/loadorder` (make an empty file with that name if there isn't one).
4. Start the game from Fahrenheit's launcher, `fhstart`.

To remove it, delete the `djosehud` folder and its line in `loadorder`.

The mod only reads the game's state and draws on the picture. It does not change the game or your save files.

## Known limits

- Timings are best known for Japanese text. Chinese and English have less data behind them.
- The settings menu is in English for every game language.

## Building

Needs the .NET 11 SDK. Close the game before copying a new build over the old one.

```
dotnet build -c Debug ./Fahrenheit.Mods.Template.slnx
```

The mod ends up in `artifacts/deploy/dbg/mods/djosehud`.

`tools/earlytest` runs the HUD's drawing in a small window without the game, and checks it is in the picture at the point
where OBS copies it.

## Licence

MIT, see [LICENSE](LICENSE). Based on the Fahrenheit template mod.
