// SPDX-License-Identifier: MIT

using System.Globalization;
using System.IO;
using System.Text;

namespace DjoseHud;

/// <summary>One line of the sessions file: everything counted since the game started.</summary>
internal sealed record SessionRow(DateTime Started, DateTime Updated, string Version, string Language, int Attempts, int[] Kinds,
                                  double? TurboMs, long Presses, double SkipPct, double MissPct, (int talk, int n)[] One, (int talk, int n)[] Two, int[] Steps) {
    public bool Empty => Kinds.Sum() == 0 && Steps.Sum() == 0 && One.Length == 0 && Two.Length == 0;
}

/// <summary>
///     The sessions file (logs/djosehud_sessions.csv, opens in Excel or Google Sheets): one line per session, from
///     starting the game to closing it.  The current line is written again as it grows, because the game can close
///     without warning.  Every other line is left exactly as it is,
///     so notes typed into the last column stay.  No game access here: tools/replay tests it.
/// </summary>
internal sealed class SessionFile(string path) {
    public static readonly string Header =
        "started,updated,mod_version,language,attempts,results,success,success_pct,hold_too_short,hold_too_long,"
      + "priest_position,encounter,overstep,other,turbo_ms,turbo_presses,turbo_skipped_pct,turbo_missed_pct,"
      + "talk_1line,talk_1line_usual,talk_1line_counts,talk_2line,talk_2line_usual,talk_2line_counts,"
      + "steps_0,steps_1,steps_2plus,steps_2plus_pct,notes";

    private static string N(double v, string f) => v.ToString(f, CultureInfo.InvariantCulture);
    private static string Pct(int a, int of) => of == 0 ? "" : N(100.0 * a / of, "F1");
    private static string When(DateTime t) => t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    private static string Usual((int talk, int n)[] t) => t.Length == 0 ? "" : t.MaxBy(p => p.n).talk.ToString();
    private static string Counts((int talk, int n)[] t) => string.Join(" ", t.Select(p => $"{p.talk}x{p.n}"));   // "26x27 27x3": Talk 26 27 times

    public static string Line(SessionRow r) {
        int res = r.Kinds.Sum();
        List<string> c = [When(r.Started), When(r.Updated), r.Version, r.Language, $"{r.Attempts}", $"{res}", $"{r.Kinds[0]}", Pct(r.Kinds[0], res)];
        c.AddRange(r.Kinds.Skip(1).Select(k => $"{k}"));
        c.Add(r.TurboMs is double ms ? N(ms, "F2") : ""); c.Add($"{r.Presses}");
        c.Add(r.TurboMs == null ? "" : N(r.SkipPct, "F1")); c.Add(r.TurboMs == null ? "" : N(r.MissPct, "F1"));
        foreach ((int talk, int n)[] t in new[] { r.One, r.Two }) { c.Add($"{t.Sum(p => p.n)}"); c.Add(Usual(t)); c.Add(Counts(t)); }
        c.AddRange(r.Steps.Select(s => $"{s}")); c.Add(Pct(r.Steps[2], r.Steps.Sum()));
        return string.Join(",", c);
    }

    /// <summary>
    ///     A file from another version of the mod: its lines move to this version's columns by name, blank where that
    ///     version had none.  If it has columns this version does not know (an older mod after a newer one, or a file saved
    ///     differently by a spreadsheet), it is set aside under another name instead, so nothing is lost.
    /// </summary>
    private List<string> Upgrade(List<string> lines) {
        // up to 0.3.7 the wrong Holds had other names
        string[] was = lines[0].Replace("chocobo_too_fast,clasko_too_fast", "hold_too_short,hold_too_long").Split(','), now = Header.Split(',');
        if (was[^1] != "notes" || was.Except(now).Any()) {
            string aside = Path.Join(Path.GetDirectoryName(path), $"{Path.GetFileNameWithoutExtension(path)}_until_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.Move(path, aside);
            return [];
        }
        List<string> to = [Header];
        foreach (string l in lines.Skip(1)) {
            string[] c = l.Split(',', was.Length);
            to.Add(string.Join(",", now.Select(n => Array.IndexOf(was, n) is int i and >= 0 && i < c.Length ? c[i] : "")));
        }
        return to;
    }

    /// <summary>Writes the row, in place of its earlier version if it is there.  Throws if the file is open in another program.</summary>
    public void Write(SessionRow r) {
        if (r.Empty) return;
        List<string> lines = File.Exists(path) ? [.. File.ReadAllLines(path)] : [];
        if (lines.Count > 0 && lines[0] != Header) lines = Upgrade(lines);
        if (lines.Count == 0) lines.Add(Header);
        string line = Line(r), key = When(r.Started) + ",";
        int i = lines.FindLastIndex(l => l.StartsWith(key));
        if (i < 0) lines.Add(line + ",");
        else {   // keep what was typed in the notes column of this very line
            string[] old = lines[i].Split(',', Header.Count(ch => ch == ',') + 1);
            lines[i] = line + "," + (old.Length > Header.Count(ch => ch == ',') ? old[^1] : "");
        }
        // a full new file swapped in, so the game closing halfway cannot leave a broken one
        string tmp = path + ".tmp";
        File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}
