// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>
///     When a skip's widgets are on screen: in the areas where the skip is done, and for a little while after, so that the
///     result can still be read.  The title screen and the load menu change nothing, however long the player stays there: many
///     study their numbers between attempts.  So they go only when Tidus is really somewhere else.
///     This is only about drawing: the session's numbers are never cleared, and the HUD's title is always there.
/// </summary>
/// <param name="areas">the game's numbers of those areas</param>
internal sealed class AreaRule(params int[] areas) {
    /// <summary>The area numbers while no save is loaded: 23 is the title screen, 0 is before anything is loaded.</summary>
    public const int TITLE_SCREEN = 23, NOTHING = 0;
    /// <summary>How long the widgets stay after leaving.</summary>
    public const double STAY_SECONDS = 10;

    public bool Shown { get; private set; }
    private double? _left_at;   // when it was first seen somewhere else

    /// <param name="area">where the game says it is</param>
    /// <param name="here">the skip's own characters are here: surely the right area, whatever the number says</param>
    /// <param name="playing">Tidus is on a map: not a menu, a load or a battle</param>
    /// <param name="now">any clock, in seconds</param>
    public void Step(int area, bool here, bool playing, double now) {
        if (here || areas.Contains(area)) { Shown = true; _left_at = null; return; }
        if (!playing || area is TITLE_SCREEN or NOTHING) { _left_at = null; return; }
        _left_at ??= now;
        if (now - _left_at >= STAY_SECONDS) Shown = false;
    }
}
