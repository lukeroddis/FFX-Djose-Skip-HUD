// SPDX-License-Identifier: MIT

using System.Globalization;

namespace DjoseHud;

/// <summary>One line of the sessions file: everything counted since the game started.</summary>
internal sealed record SessionRow(DateTime Started, DateTime Updated, string Version, string Language, int Attempts, int[] Results,
                                  double? TurboMs, long Presses, double SkipPct, double MissPct, (int talk, int n)[] One, (int talk, int n)[] Two, int[] Steps,
                                  double[]? Runs = null, int[]? Waits = null) {
    public const string Header =
        "started,updated,mod_version,language,attempts,results,success,success_pct,hold_too_short,hold_too_long,"
      + "priest_position,encounter,overstep,other,turbo_ms,turbo_presses,turbo_skipped_pct,turbo_missed_pct,"
      + "talk_1line,talk_1line_usual,talk_1line_counts,talk_2line,talk_2line_usual,talk_2line_counts,"
      + "steps_0,steps_1,steps_2plus,steps_2plus_pct,trigger_run_median,wait_median,notes";

    /// <summary>Up to 0.3.7 the wrong Holds had other names.</summary>
    public static string Modernise(string header) => header.Replace("chocobo_too_fast,clasko_too_fast", "hold_too_short,hold_too_long");

    /// <summary>Nothing worth a line in the file yet.</summary>
    public bool Empty => Results.Sum() == 0 && Steps.Sum() == 0 && One.Length == 0 && Two.Length == 0;

    private static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
    private static string Pct(int a, int of) => of == 0 ? "" : N(100.0 * a / of, "F1");
    private static string When(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static string Usual((int talk, int n)[] t) => t.Length == 0 ? "" : t.MaxBy(p => p.n).talk.ToString();
    private static string Counts((int talk, int n)[] t) => string.Join(" ", t.Select(p => $"{p.talk}x{p.n}"));   // "26x27 27x3": Talk 26 27 times

    private static string Median(IEnumerable<double>? of) {
        double[] v = [.. (of ?? []).Order()];
        return v.Length == 0 ? "" : N((v[(v.Length - 1) / 2] + v[v.Length / 2]) / 2, "F0");
    }

    /// <summary>The line as it is in the file, without the notes.</summary>
    public string ToLine() {
        int res = Results.Sum();
        List<string> c = [When(Started), When(Updated), Version, Language, $"{Attempts}", $"{res}", $"{Results[0]}", Pct(Results[0], res)];
        c.AddRange(Results.Skip(1).Select(k => $"{k}"));
        c.Add(TurboMs is double ms ? N(ms, "F2") : ""); c.Add($"{Presses}");
        c.Add(TurboMs == null ? "" : N(SkipPct, "F1")); c.Add(TurboMs == null ? "" : N(MissPct, "F1"));
        foreach ((int talk, int n)[] t in new[] { One, Two }) { c.Add($"{t.Sum(p => p.n)}"); c.Add(Usual(t)); c.Add(Counts(t)); }
        c.AddRange(Steps.Select(s => $"{s}")); c.Add(Pct(Steps[2], Steps.Sum()));
        c.Add(Median(Runs)); c.Add(Median(Waits?.Select(w => (double)w)));
        return string.Join(",", c);
    }
}
