// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>One slice of the session chart, from one angle to another.</summary>
internal readonly record struct Slice(float From, float To, uint Col, string Label);

/// <summary>What the Session Chart shows.</summary>
/// <param name="Slices">clockwise from the top, success first; angles in radians, as ImGui counts them</param>
internal sealed record ChartView(string Head, uint HeadCol, Slice[] Slices) {
    /// <param name="results">how many attempts ended each way, the successes first</param>
    /// <param name="names">what to call each</param>
    /// <param name="colours">and its colour</param>
    public static ChartView From(int[] results, string[] names, uint[] colours) {
        int total = results.Sum();
        if (total == 0) return new("This session: no results yet", Col.WHITE, []);
        string pct(int n) => $"{100.0 * n / total:F0}%";
        List<Slice> slices = [];
        float a = -MathF.PI / 2f;
        for (int i = 0; i < results.Length; i++) {
            if (results[i] == 0) continue;
            float to = a + 2f * MathF.PI * results[i] / total;
            slices.Add(new(a, to, colours[i], $"{names[i]} {results[i]} ({pct(results[i])})"));
            a = to;
        }
        return new($"This session: {results[0]}/{total} successes ({pct(results[0])})", results[0] > 0 ? Col.GREEN : Col.WHITE, [.. slices]);
    }
}
