// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>The turbo widget's numbers.</summary>
/// <param name="Ms">milliseconds per press; null: no turbo seen yet</param>
/// <param name="SkipPct">skipped beats in percent</param>
/// <param name="MissPct">missed presses in percent</param>
/// <param name="One">how often each Talk length came up with a 1-line text</param>
/// <param name="Two">and with a 2-line text</param>
/// <param name="Steps">how often the Crusader walked on none, one, or two or more stops between talks</param>
/// <param name="Presses">how many turbo presses it is measured over</param>
internal readonly record struct TurboStats(double? Ms, double SkipPct, double MissPct, (int talk, int n)[] One, (int talk, int n)[] Two, int[] Steps,
                                           long Presses = 0) {
    public static readonly TurboStats NONE = new(null, 0, 0, [], [], [0, 0, 0]);

    public static TurboStats From(in TurboCount turbo, TalkMeter talks, int[] steps) =>
        new(turbo.Ms, turbo.SkipPct, turbo.MissPct, talks.Lengths(1), talks.Lengths(2), steps, turbo.Presses);
}
