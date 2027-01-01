# Djose Skip Practice HUD

<p align="center">
  <a href="https://github.com/lukeroddis/FFX-Djose-Skip-HUD/actions/workflows/build.yml"><img src="https://github.com/lukeroddis/FFX-Djose-Skip-HUD/actions/workflows/build.yml/badge.svg?branch=main" alt="Build and tests"></a>
  <a href="https://github.com/fahrenheit-crew/fahrenheit"><img src="https://img.shields.io/badge/Fahrenheit-1.1.0-orange" alt="Fahrenheit 1.1.0"></a>
  <a href="#installing"><img src="https://img.shields.io/badge/platform-Windows-blue" alt="Platform: Windows"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT-blue" alt="Licence: MIT"></a>
  <a href="https://github.com/lukeroddis/FFX-Djose-Skip-HUD/releases"><img src="https://img.shields.io/github/v/release/lukeroddis/FFX-Djose-Skip-HUD?include_prereleases" alt="Latest release"></a>
  <a href="https://github.com/lukeroddis/FFX-Djose-Skip-HUD/issues"><img src="https://img.shields.io/github/issues/lukeroddis/FFX-Djose-Skip-HUD" alt="Open issues"></a>
</p>

A practice and learning tool for the Djose Skip in **Final Fantasy X HD Remaster** (PC). Live information is overlaid onto the game, to aid the runner in their understanding of the skip.

It is a mod for the [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit) framework, built and tested on version 1.1.0.

**Windows only for now:** the mod has only been tested on Windows. Fahrenheit also runs on Linux through Proton, but the mod has not been tried there.

> [!IMPORTANT]
> **For practice and learning only. The mod is not allowed in a submitted run on the [FFX leaderboards](https://www.speedrun.com/ffx).**
>
> By installing the mod you accept to only use it as a learning aid and submitting a run with the mod installed may result in a rejected submission or leaderboard ban.

![A successful Djose Skip from X-1 with the HUD on (part of the run up the road is cut out)](docs/images/hud.gif)

## ⚡Installing

1. Install [Fahrenheit](https://github.com/fahrenheit-crew/fahrenheit/blob/main/docs/guides/guide-install.md), following their instructions for setting up.
2. *Optional:* To launch from Steam (e.g. to use their Turbo), `Games -> Add a Non-Steam Game to My Library -> Browse` for the `fhstart` executable.
3. Download the latest zip (e.g. `djosehud_v0.5.0.zip`) from the [Releases](https://github.com/lukeroddis/FFX-Djose-Skip-HUD/releases) page.
4. Launch Fahrenheit `fhstart` (from Steam if applicable), use the `Mods > Install Mod` command to install the zip you downloaded
5. *Optional:* Install the [Extra Fixes and Patches](https://github.com/fahrenheit-crew/fh-mods-efp/releases/) mod in the same way. This enables a Soft Reset feature to allow for logging multiple attempts in one session.
6. Check the Enabled box for Djose Skip Practice HUD, and launch Final Fantasy X.

To uninstall, delete the `mods/djosehud` folder and its line in the `loadorder` file.

The mod only reads the game's state, draws an overlay and writes its own logs. It does not change the game or your save files, and no analytics are collected.

## 🤖 AI Disclaimer
This passion project was made by an FFX speedrunner working with an AI assistant, Claude by Anthropic.

- [**Luke Roddis**](https://github.com/lukeroddis) led the project: knowledge of the skip, logging of practice attempts for better understanding of the skip, design decisions for the HUD, reviewed code and performed manual testing.
- [**Claude**](https://claude.com/claude-code) wrote most of the code and automated tests, analysed and summarised logged attempts, and wrote some documentation.

The mod itself does not contain AI. Changes are checked with automated tests and by playing with the mod in-game. Mistakes are still possible, so please [report](#1-reporting-an-issue) anything that looks wrong. AI contributions are welcome, see the [Contributing](#-contributing) section.

## 🎮 Features

### 1. Frame Widget

Shows the number of frames spent on each action by Tidus and the Crusader, growing as a live progress bar. The equation for the number of frames the Chocobo is held by the Crusader is:

Hold = Pray + Spin + Stay - Talk - Run - Pause

Pause is how many times you pause the game between the trigger and the release: each one makes the Hold a frame shorter. The triangle and Escape menus do not.

For an X-1 Setup, the Chocobo needs to be held by exactly 136 frames, and for an X Setup, it needs to be held for exactly 132 frames. The result is shown once the chocobo is released from the hold.

![The Frame Widget counting Talk, Run and Hold until the chocobo is released](docs/images/frame-widget.gif)

### 2. Turbo Widget

Shows information pertaining to your Turbo speed and the effect this has on the Talk frame length and the Crusader stepping. Use this information to adjust your turbo setting, so you get a more reliable Talk speed whilst balancing overstepping risk, as well as finding a good setup for your chosen Talk speed.

The game looks at the button once per frame, so the fastest press it can see is one every 2 frames, alternating between button press and button release (~66.7 ms).

- **ok**: the press came 2 frames after the last one, on time.
- **skip**: it came a frame late. Every turbo slower than 66.7 ms skips beats at an increasing rate, (e.g. about 5% at 68.4 ms, 11% at 70.4 ms, 22% at 74 ms).
- **miss**: the game never saw a press, so the gap was 4 frames. This happens when the turbo is as fast as the game can see or faster, or uneven.

![The Turbo Widget at 70.6 ms per press](docs/images/turbo-widget.png)

### 3. Session Chart

A pie chart to show your success rate with the skip relative to failures; Hold too short, Hold too long, Encounter Failure, Priest Positioning, and Overstepping.

![The Session Chart after 16 attempts](docs/images/session-chart.png)

### 4. Djose Highroad Map and Zoom-In View

A top-down view of the road and the live position of Tidus and the key NPCs on it. Next to it, a close-up view opens at several key moments on the road, namely the Crusader Setup, Waypoint 3 (W3) and the Priest Setup.

![The Djose Highroad Map with the Zoom-In View at W3, then at the Priest with the shaded areas, following Tidus](docs/images/zoom-in.gif)

### 5. Road Markers

A cyan dot at Tidus' centre in the road, as well as shaded areas next to the Priest to aid in positioning for both the Crusader and Priest Setup.

- **Green**: works whenever you get there, before or after Elma. The biggest is past the Priest and to the right. There is also a strip in front of him on the right, and a thin one on the left.
- **Blue**: works only if you are already talking to the Priest when Elma arrives, because she pushes Tidus into place.
- **White**: works only if you get there after Elma has run past.

The same areas show in the Zoom-In View. They come from a simulation of the chase, checked against logged attempts on the PC version.

![The shaded areas and dashed talk range by the Priest, and the dot under Tidus, who is in the smaller blue area in front](docs/images/road-markers.png)

### 6. Log Widget and Outputted Logs

A verbose log outputting details of events with their session frame number. This is also outputted to `logs/[session]/DjoseHud.DjoseHudModule.log` for debugging or post-session analysis.

![The Log Widget after a success where Elma pushed Tidus into place](docs/images/log.png)

Session data is also appended to `logs/djosehud_sessions.csv` in the Fahrenheit folder, so information pertaining to success rate, turbo variance, distance run before the trigger, language chosen, etc can be collated across multiple sessions.
For logging of the number of frames for Talks, counts such as `26x27 27x3` mean Talk 26 came up 27 times and Talk 27 three times.

To compare turbo settings, close the game, change the setting and start the game again: each session gets its own line. The last column is free for your own notes, for example which setting it was. Close the
spreadsheet while you play, or the mod cannot save to it.

### 7. Encounter Widget

A bar that fills as you run, to help you judge when the next encounter may come. Only running counts: standing still adds nothing, and neither does being pushed while the Priest's text is open. Being pushed without his text open does count. It starts again after each encounter. How many encounters you already had makes no difference.

- **Green**: safe for now, almost no encounter comes in the first 200 units.
- **Yellow**: possible, about one in four has come by 300 units.
- **Red**: likely. Half of them come by 360 units, and the chance keeps growing.

**Risk** is the chance, if you trigger now and run straight on, that an encounter ruins the skip by coming during the Hold, or while they turn at W1, W2 or W3, even with the right Hold. If it is high, keep the Crusader in place with talks and get the encounter first. Next to it is the risk with a wait of 15 or 30 frames. 30 is about the longest you can wait and still get to the Priest in time. About 7% of it from X, or 10% from X-1, is for W2 and W3: no wait before W1 makes that smaller. So the risk drops a few points when the Crusader steps from X-1 to X: the Hold from X is 4 frames shorter, and fewer frames at W2 and W3 can ruin it.

**The strip at the bottom** is the race from the trigger to the Priest. An encounter in a red part ruins the skip: the wide one is his prayer and W1, the thin ones are W2 and W3. Each encounter you get leaves a mark, red if it hit one of them.

After the trigger it shows how far you had run, and **Wait**: the frames you stood still. Each one lowers the risk, but leaves you less time to get to the Priest. Pausing the game does not count as a wait and does not change the risk.

![The Encounter Widget in a successful skip from X with two encounters that did no harm (the battles are cut out)](docs/images/encounter-widget.gif)

The numbers come from 879 logged encounters on the PC version. An encounter is always random, so the widget cannot tell you exactly when it comes.

### 8. Customise Widgets

Press **F7** in-game to hide/show each widget, as well as change the text size.

The widgets show when you are on the Djose Highroad, and stay up through a soft reset. In other areas only the title shows. Your session's numbers are kept until you close the game.

If the widgets cover something you want to see in encounters, the triangle menu or the Escape menu, switch on **Hide in Battles and Menus**. The title stays on screen, and pausing the game does not hide anything.

![The settings page in the F7 menu](docs/images/settings.jpg)

### 9. Recording with OBS

OBS's Game Capture leaves out Fahrenheit's overlay by default, and the HUD with it. To record your practice with the HUD, tick **Capture third-party overlays (such as steam)** in the properties of the Game Capture source.

## 📝 Contributing

Fixes, new features and other contributions are welcome. AI contributions are also welcome, please ensure changes are human-reviewed, with correct co-attribution on commits and pull requests, as well as builds and tests passing. Notes for AI coding assistants are in [AGENTS.md](AGENTS.md).

### 1. Reporting an Issue

If the HUD shows something wrong or missing for a Djose Skip attempt, please attach the log from that session, `logs/[session]/DjoseHud.DjoseHudModule.log`, and describe the problem in as much detail as you can.

If the game crashed, please wait a minute for Fahrenheit to finish writing its crash report. Then zip these together:

- the newest `.log` and `.dmp` files in the `crash` folder
- the newest session folder in `logs`

**Do not attach the zip to the public issue**, as it may contain private information. Open an issue to describe what happened, other mods installed, and email the zip to [luke@roddis.dev](mailto:luke@roddis.dev).

### 2. Known Issues

- Settings menu is only in English currently.

## 🛠️ Development

Needs the .NET 11 SDK. Close the game before copying a new build over the old one.

```
dotnet build -c Debug
```

The mod ends up in `artifacts/deploy/dbg/mods/djosehud`.

The [guide to the code](docs/CODE.md) explains how it works, where to find what, and which parts another skip's HUD could reuse.

## 🧪 Testing

```
dotnet test
```

These tests in `tests` need neither the game nor Windows. They play made-up attempts with every outcome, and check the turbo
and dialogue numbers, the files the mod writes and what each widget shows. GitHub runs them on every push.

`tools/drawtest` draws the real HUD in a hidden window without the game (Windows, with the 32-bit .NET 11 runtime). It checks
that each widget shows where it should, that nothing overlaps, and that the title is there with everything switched off.

Reading the game's memory can only be checked in the game: play an attempt and compare the log with what happened.

## 📄 Licence

MIT, see [LICENSE](LICENSE). Based on the Fahrenheit template mod.

The licence covers this mod's own code and documentation, not the game footage and screenshots shown on this page.

This is an unofficial, non-commercial fan project. It is not affiliated with, endorsed by or supported by Square Enix. FINAL FANTASY and FINAL FANTASY X are trademarks or registered trademarks of Square Enix Holdings Co., Ltd. The game, its characters, and all game footage and screenshots are © SQUARE ENIX CO., LTD. All other trademarks belong to their respective owners.

The mod does not include any game files. You need your own copy of the game to use it.
