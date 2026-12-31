// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>One row of the Turbo Widget.</summary>
/// <param name="Count">how many talks it is out of, at the right edge</param>
/// <param name="Columns">the cells stand in columns; false: one after the other</param>
internal sealed record TurboRow(string Name, (string text, uint col)[] Cells, string? Count = null, bool Columns = true) {
    /// <summary>The turbo's speed, and how its beats came.</summary>
    /// <param name="ms">milliseconds per press; null: no turbo seen yet</param>
    /// <param name="skip_pct">presses that came a frame late</param>
    /// <param name="miss_pct">presses the game never saw</param>
    public static TurboRow[] Speed(double? ms, double skip_pct, double miss_pct) {
        if (ms is not double m) return [new("Turbo", [("none seen yet", Col.GREY)]), new("Beats", [("none seen yet", Col.GREY)])];
        string speed = m < 67.0 ? "67 ms or faster" : FormattableString.Invariant($"{m:F1} ms   ({1000.0 / m:F1} presses/s)");
        return [new("Turbo", [(speed, Col.TIDUS)]),
                new("Beats", [($"ok {100 - skip_pct - miss_pct:F0}%", Col.WHITE), ($"skip {skip_pct:F0}%", Col.WHITE), (FormattableString.Invariant($"miss {miss_pct:F1}%"), Col.WHITE)], Columns: false)];
    }

    /// <summary>For a row about talks when there were none.</summary>
    public static readonly (string, uint)[] NO_TALKS = [("no talks yet", Col.GREY)];

    /// <summary>The three commonest lengths, shortest first, the commonest in Tidus's colour.</summary>
    public static TurboRow Lengths(string name, (int talk, int n)[] all) {
        int total = all.Sum(a => a.n);
        if (total == 0) return new(name, NO_TALKS);
        (int talk, int n)[] top = [.. all.OrderByDescending(a => a.n).Take(3).OrderBy(a => a.talk)];
        int best = top.Max(a => a.n);
        return new(name, [.. top.Select(a => ($"{a.talk}: {100.0 * a.n / total:F0}%", a.n == best ? Col.TIDUS : Col.WHITE))], $"({total})");
    }
}
