// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>
///     Is the game showing something of its own that the widgets could cover: a battle, the triangle menu or the Escape menu?
///     Not the pause: it is part of the skip, and a good moment to look at the numbers.  Not the title screen or the load menu either.
/// </summary>
internal sealed class CoverRule {
    private const int  TRIANGLE_MENU = 1 << 0;   // in the menu flags (see GameMemory.MENUS)
    /// <summary>The Escape menu has no flag, but the game's main loop stands still.  Longer than a hitch.</summary>
    public const long STILL_MS = 300;

    /// <summary>The longest wait for the rewards screens.  They come within half a second of the battle's end.</summary>
    public const long REWARDS_MS = 3000;

    private long? _battle_end;   // when the battle ended, until the rewards screens are up

    /// <summary>Called each time the main loop has run.  True: something is on screen, or about to be, as between a battle and its rewards.</summary>
    public bool Step(bool battle, int menus, int area, long now_ms) {
        bool covered = ByGame(battle, menus, area);
        if (battle) _battle_end = now_ms;
        else if (covered || area is AreaRule.TITLE_SCREEN or AreaRule.NOTHING) _battle_end = null;   // the rewards are up, or it was a soft reset
        return covered || now_ms - _battle_end < REWARDS_MS;
    }

    /// <param name="area">the game's number of the area; a flag can still be on at the title screen after a soft reset</param>
    public static bool ByGame(bool battle, int menus, int area) =>
        area is not (AreaRule.TITLE_SCREEN or AreaRule.NOTHING) && (battle || (menus & TRIANGLE_MENU) != 0);

    /// <param name="on_map">the skip's characters are here, so the loop should be running</param>
    /// <param name="still_ms">how long ago the main loop last ran</param>
    public static bool ByEscapeMenu(bool on_map, long still_ms) => on_map && still_ms >= STILL_MS;
}
