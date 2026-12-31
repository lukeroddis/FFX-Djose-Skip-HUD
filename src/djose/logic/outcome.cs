// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>How an attempt ended, in the order of the session chart.  The Hold, W3 and the pincer are judged with it too.</summary>
internal enum Outcome { Success, HoldShort, HoldLong, PriestPosition, Encounter, Overstep, Other }

internal static class Outcomes {
    /// <summary>The names in the session chart, in the order of <see cref="Outcome"/>.</summary>
    public static readonly string[] NAMES = ["Success", "Hold too short", "Hold too long", "Priest position",
                                             "Encounter", "Overstep", "Other"];

    public static bool IsWrongHold(Outcome? o) => o is Outcome.HoldShort or Outcome.HoldLong;
}
