# Djose Skip Practice HUD

A practice and learning tool for the Djose Skip in **Final Fantasy X HD Remaster** (PC). Live information is overlayed onto the game, to aid the runner in their understanding of the skip.

It is a mod for the [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) framework, built and tested on version 1.1.0.

Status: in development, not released.

> [!IMPORTANT]
> **For practice and learning only. The mod is not allowed in a submitted run on the [FFX leaderboards](https://www.speedrun.com/ffx).**
>
> By installing the mod you accept to only use it as a learning aid and submitting a run with the mod installed may result in a rejected submission or leaderboard ban.

## Installing

1. Install [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit/blob/main/docs/guides/guide-install.md), following their instructions for setting up.
2. Copy the `djosehud` folder into Fahrenheit's `mods` folder.
3. Add a line with `djosehud` to the file `mods/loadorder` (make an empty file with that name if there isn't one).
4. *Optional:* To launch from Steam (e.g. to use their Turbo), Games->Add a Non-Steam Game to My Library...->Browse for the fhstart executable.
5. Start the game from Fahrenheit's launcher, `fhstart`, or via Steam.

To remove it, delete the `djosehud` folder and its line in `loadorder`.

The mod only reads the game's state, draws an overlay and writes its own logs. It does not change the game or your save files.

## Features

### Frame Widget
Shows the number of frames spent on each action by Tidus and the Crusader, growing as a live progress bar. The equation for the number of frames the Chocobo is held by the Crusader is:

Hold = Pray + Spin + Stay - Talk - Run

For an X-1 Setup, the Chocobo needs to be held by exactly 136 frames, and for a X Setup, they required to be held for exactly 132 frames. The result is shown once the chocobo is released from the hold.

### Turbo Widget
Shows information pertaining to your Turbo speed and the effect this has on the Talk frame length and the Crusader stepping. Use this information to adjust your turbo setting, so you get a more reliable Talk speed whilst balancing overstepping risk, as well as finding a good setup for your chosen Talk speed.

The game looks at the button once per frame, so the fastest press it can see is one every 2 frames, alternating between button press and button release (~66.7 ms).

- **ok**: the press came 2 frames after the last one, on time.
- **skip**: it came a frame late. Every turbo slower than 66.7 ms skips beats at an increasing rate, (e.g. about 5% at 68.4 ms, 11% at 70.4 ms, 22% at 74 ms).
- **miss**: the game never saw a press, so the gap was 4 frames. This happens when the turbo is as fast as the game can see or faster, or uneven.

### Session Chart
A pie chart to show your success rate with the skip relative to failures; Chocobo/Clasko too fast, Encounter Failure, Priest Positioning, and Overstepping. **Recommended:** Install a soft reset mod such as the [Fahrenheit: Extra Fixes And Patches](https://github.com/fahrenheit-crew/fh-mods-efp/releases/) mod so this information is retained for an entire session.

### Djose Highroad Map
A top-down view of the road and the live position of Tidus and the key NPCs on it.

### Zoom-In View
A close-up view of several key moments on the road, namely the Crusader Setup, Waypoint 3 (W3) and the Priest Setup.

### Road Markers
A cyan dot at Tidus' centre in the road, as well as a green outline next to the Priest to aid in positioning for both the Crusader and Priest Setup.

### Log Widget and Outputted Logs
A verbose log outputting details of events with their session frame number. This is also outputted to `logs/[session]/DjoseHud.DjoseHudModule.log` for debugging or post-session analysis.

Session data is also appended to `logs/djosehud_sessions.csv` in the Fahrenheit folder, so information pertaining to success rate, turbo variance, language chosen, etc can be collated across multiple sessions.
For logging of the number of frames for Talks, counts such as `26x27 27x3` mean Talk 26 came up 27 times and Talk 27 three times.

To compare turbo settings, press **F7** and flip **Start these numbers again** after each change: the numbers so far keep
their line and a new one starts. The last column is free for your own notes, for example which setting it was. Close the
spreadsheet while you play, or the mod cannot save to it.

### Customise Widgets
Press **F7** in-game to hide/show each widget, as well as change the text size.

## Contributing

Fixes, new features and other contributions are welcome. AI contributions are also welcome, though please ensure changes are human-reviewed, with builds and tests passing. Notes for AI coding assistants are in [AGENTS.md](AGENTS.md).

## Reporting a problem/Feature Request

Every time the game starts, Fahrenheit makes a new folder in `logs`, named after the date and time. Zip the folder from the
session with the problem and add it to a newly created issue. It holds everything the on-screen log showed (`DjoseHud.DjoseHudModule.log`), your
HUD settings, and Fahrenheit's own messages. Give as much detail in the issue ticket with the problem or feature request.

## Known limits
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
