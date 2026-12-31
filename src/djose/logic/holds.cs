// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What a Hold gives, and the words for it.</summary>
internal readonly record struct HoldResult(Outcome Outcome, string Text);

/* Hold = Pray + Spin + Stay - Talk - Run - Pause, all in game steps.
 * What each Hold gives, by the stop the Crusader was talked to on.  The same in every language. */
internal static class Holds {
    /// <summary>His prayer, always this long.</summary>
    public const int PRAY = 181;

    /// <summary>The one Hold that works from each stop.</summary>
    public static readonly Dictionary<string, int> NEEDED = new() { ["X"] = 132, ["X-1"] = 136 };

    // Too short: the chocobo gets ahead.  Too long: it falls behind Clasko.
    private static readonly HoldResult RIGHT     = new(Outcome.Success,   "right"),
                                       TOO_SHORT = new(Outcome.HoldShort, "Hold too short"),
                                       TOO_LONG  = new(Outcome.HoldLong,  "Hold too long");
    // no Hold is known to work from X-2
    private static readonly Dictionary<int, HoldResult> FROM_X_MINUS_2 = new() {
        [132] = TOO_SHORT, [133] = new(Outcome.Other, "untested"), [134] = new(Outcome.HoldLong, "Hold probably too long"),
    };

    /// <summary>What this Hold gives from this stop; null if nothing is known about it.</summary>
    public static HoldResult? Result(string spot, long hold) {
        if (NEEDED.TryGetValue(spot, out int need)) return hold == need ? RIGHT : hold < need ? TOO_SHORT : TOO_LONG;
        return spot == "X-2" && FROM_X_MINUS_2.TryGetValue((int)hold, out HoldResult r) ? r : null;
    }
    public static bool IsRight(string spot, long? hold) => hold is long h && Result(spot, h)?.Outcome == Outcome.Success;

    /// <summary>"Hold too short" or "Hold too long".</summary>
    public static string WrongHoldText(Outcome o) => (o == Outcome.HoldShort ? TOO_SHORT : TOO_LONG).Text;

    /// <summary>For the log: "right", or how far off, for example "1 too short (X needs 132)".</summary>
    public static string Describe(string spot, long hold) {
        HoldResult? known = Result(spot, hold);
        if (IsRight(spot, hold)) return RIGHT.Text;
        if (!NEEDED.TryGetValue(spot, out int need)) return $"{known?.Text ?? "no data"} {Highroad.On(spot)}";
        return $"{Math.Abs(hold - need)} too {(hold > need ? "long" : "short")} ({spot} needs {need})";
    }

    /// <summary>The usual Run from this stop, in the game's language; null if not known.</summary>
    public static int? UsualRun(string spot) => spot switch {
        "X"   => Language.Current == "ch" ? 26 : 25,
        "X-1" => 26,
        _     => null,
    };
}
