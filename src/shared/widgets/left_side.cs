// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>
///     The left side of the screen: the chart, then the encounter and turbo widgets, and the frame bars at the bottom.  The chart
///     sits at the middle of the screen while there is room; bigger text moves it up, and once it reaches the top (under
///     the title) they all stop growing.  So they never overlap, whatever the text size and the screen.
/// </summary>
/// <param name="K">the size they are drawn at</param>
internal readonly record struct LeftSide(float K, float ChartTop, float EncountersTop, float TurboTop) {
    public const float EDGE = 16f, GAP = 8f, BARS_K = 1.25f;   // the bars are a size up
    public const float WIDTH = 374f, BARS_WIDTH = 440f * BARS_K;

    /// <param name="top">the highest the chart may go</param>
    /// <param name="chart">heights at normal size; 0: switched off</param>
    public static LeftSide From(float height, float top, float k, float chart, float encounters, float turbo, float bars) {
        static float With(float h) => h > 0 ? h + GAP : 0;
        float all = With(chart) + With(encounters) + With(turbo) + bars, room = height - EDGE - top;
        k = Math.Min(k, room / Math.Max(1f, all));
        float from = Math.Min(height * 0.45f - (chart > 0 ? chart / 2f : 88f) * k, height - EDGE - all * k);
        float next = from + With(chart) * k;
        return new(k, from, next, next + With(encounters) * k);
    }

    /// <summary>Boxes of one size in a column, each as near as can be to where it wants its middle, none overlapping.</summary>
    /// <returns>Their top edges, in the order given.</returns>
    public static float[] Stack(float[] middles, float size, float gap, float top, float bottom) {
        int[] order = [.. Enumerable.Range(0, middles.Length).OrderBy(i => middles[i])];
        float[] at = new float[middles.Length];
        float from = top;
        foreach (int i in order) { at[i] = Math.Max(from, middles[i] - size / 2f); from = at[i] + size + gap; }
        float to = bottom;
        foreach (int i in order.Reverse()) { at[i] = Math.Min(at[i], to - size); to = at[i] - gap; }
        return at;
    }
}
