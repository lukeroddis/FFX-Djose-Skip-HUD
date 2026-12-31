// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What the Turbo Widget shows for the Djose Skip.</summary>
internal static class TurboRows {
    public static TurboRow[] From(TurboStats s) =>
        [.. TurboRow.Speed(s.Ms, s.SkipPct, s.MissPct), TurboRow.Lengths("1-line", s.One), TurboRow.Lengths("2-line", s.Two), Steps(s.Steps)];

    /// <summary>Stops he walked on between two talks; two or more is the double step a skipped turbo beat can cause.</summary>
    private static TurboRow Steps(int[] steps) {
        int total = steps.Sum();
        if (total == 0) return new("Steps", TurboRow.NO_TALKS);
        string[] names = ["0", "1", "2+"];
        return new("Steps", [.. steps.Select((n, i) => ($"{names[i]}: {100.0 * n / total:F0}%", i == 2 && n > 0 ? Col.YELLOW : Col.WHITE))], $"({total})");
    }
}
