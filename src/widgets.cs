// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* What each widget shows, worked out apart from the drawing (hud.cs, bars.cs, strip.cs) and without the game, so that
 * tests/ can check it. */

/// <summary>The HUD's colours, one per character everywhere.  ImGui wants them as ABGR.</summary>
internal static class Col {
    public const uint TIDUS = 0xFFFFE03F, TIDUS_RUN = 0x99FFE03F, TIDUS_DIM = 0x66FFE03F, CHOCO = 0xFF4AD2FF, CLASKO = 0xFF8AE04B,
                      ELMA = 0xFF5B5BFF, CRUS = 0xFFFF8BC5, CRUS_SPIN = 0x99FF8BC5, CRUS_STAY = 0x55FF8BC5, PRIEST = 0xFFC8E6F0,
                      GREEN = CLASKO, RED = ELMA, ELMA_PUSH = 0xFFFF9A5B /* blue: red would say do not stand here */, WHITE = 0xCCFFFFFF, GREY = 0xFFC0C0C0, DIM = 0xFF808080,
                      INK = 0xFF1A0D0B, BOX = 0xB01A0D0B, EDGE = 0x99FFFFFF, TRACK = 0x14FFFFFF, LOG_BOX = 0xC02A1311;

    public static readonly uint[] KINDS = [GREEN, CHOCO, 0xFF3D8AFF /* orange */, PRIEST, 0xFFFF8C5B /* blue */, 0xFFA0A0A0, 0xFF606060];

    public static uint Of(EvKind k) => k switch {
        EvKind.Talk    => 0xFFFFFFFF,
        EvKind.Trigger => TIDUS,
        EvKind.Good    => GREEN,
        EvKind.Bad     => RED,
        EvKind.Warn    => CHOCO,
        _              => GREY,
    };

    public static uint Fade(uint col, float a) => (uint)((col >> 24) * Math.Clamp(a, 0f, 1f)) << 24 | (col & 0xFFFFFF);
}

/// <summary>Everyone's place at one game step.</summary>
internal readonly record struct Snap(Vector2 tid, Vector2 crus, float crot, Vector2? choco, Vector2? clasko, Vector2? elma);

/// <summary>A piece of text: its size (before the HUD's scale) and colour.</summary>
internal readonly record struct Line(string Text, float Size, uint Col);

// ---- the frame bars ----
internal readonly record struct Segment(long Frames, uint Col, string Label);

/// <param name="Frames">frames since the talk</param>
/// <param name="Target">the dashed line: how many frames in, and its label</param>
/// <param name="Verdict">the lines under the bars, once he has let go</param>
internal sealed record BarsView(long Frames, string? Spot, Segment[] Tidus, Segment[] Crusader, (long at, string label)? Target, Line[] Verdict) {
    private const int GIVE_UP = 300;   // a talk this long ago that never reached the trigger: an overstep, or walked away

    /// <summary>Null: nothing to show.</summary>
    public static BarsView? From(BarsState? state) {
        if (state is not BarsState s || (s.Run == null && s.Now - s.Talk > GIVE_UP)) return null;

        static long Up(long v, long? hi) => Math.Max(0, Math.Min(v, hi ?? long.MaxValue));
        long  e     = Math.Max(0, s.Now - s.Talk);
        long  talk  = Up(e, s.Start);
        long  run   = !s.Still ? Up(e - s.Start ?? 0, s.Run) : 0;
        long  since = Math.Max(0, e - s.Start - s.Run ?? 0);   // the trigger
        long  pause = Math.Min(since, s.Pauses);               // a frame off the Hold for each: its own block, so the Hold to reach stays the same
        long  hold  = Up(since - pause, s.Hold);
        long? total = s.Script ?? s.Start + s.Run + s.Pauses + s.Hold;   // both bars end on his release
        long? spins = total - Djose.PRAY - s.Stay;
        long  spin  = Up(e - Djose.PRAY, spins);
        long  stay  = Up(e - Djose.PRAY - spins ?? 0, s.Stay);
        int?  need  = Djose.SUCCESS_N.TryGetValue(s.Spot, out int n) ? n : null;

        Segment[] tidus = [new(talk, s.Unknown ? Col.TIDUS_DIM : Col.TIDUS, s.Unknown ? "Talk ?" : $"Talk {talk}"),
                           new(run, Col.TIDUS_RUN, $"Run {run}"),
                           .. pause > 0 ? [new(pause, Col.WHITE, $"Pause {pause}")] : Array.Empty<Segment>(), new(hold, Col.CHOCO, $"Hold {hold}")];
        Segment[] crusader = [new(Up(e, Djose.PRAY), Col.CRUS, $"Pray {Up(e, Djose.PRAY)}"), new(spin, Col.CRUS_SPIN, stay > 0 ? "" : $"Spin {spin}"),
                              new(stay, Col.CRUS_STAY, stay > 0 ? $"Spin {spin} + Stay {stay}" : "")];
        (long, string)? target = s.Start + s.Run + s.Pauses + need is long at ? (at, $"{s.Spot} needs Hold {need}") : null;

        List<Line> verdict = [];
        if (s.Hold is long held && e >= total) {
            verdict.Add(new($"Chocobo held {held} frames" + (need != null ? $" ({s.Spot} needs {need})" : ""), 17f, need == null ? Col.WHITE : held == need ? Col.GREEN : Col.RED));
            if (Djose.Result(s.Spot, held) is HoldResult r)
                verdict.Add(r.Kind == Kind.Success ? new("Correct Hold", 19f, Col.GREEN) : new(char.ToUpper(r.Text[0]) + r.Text[1..], 19f, Col.RED));
            // the attempt's own result: the Hold can be right and it still fail at the Priest
            if (s.Result != null) verdict.Add(new("Result: " + s.Result, 17f, s.ResultGood ? Col.GREEN : Col.RED));
        }
        return new(e, s.Spot.StartsWith('X') ? s.Spot : null, tidus, crusader, target, [.. verdict]);
    }
}

// ---- the session chart ----
internal readonly record struct Slice(Kind Kind, float From, float To, string Label);

/// <param name="Slices">clockwise from the top, success first; angles in radians, as ImGui counts them</param>
internal sealed record ChartView(string Head, uint HeadCol, Slice[] Slices) {
    public static ChartView From(int[] kinds) {
        int total = kinds.Sum();
        if (total == 0) return new("This session: no results yet", Col.WHITE, []);
        string pct(int n) => $"{100.0 * n / total:F0}%";
        List<Slice> slices = [];
        float a = -MathF.PI / 2f;
        for (int i = 0; i < kinds.Length; i++) {
            if (kinds[i] == 0) continue;
            float to = a + 2f * MathF.PI * kinds[i] / total;
            slices.Add(new((Kind)i, a, to, $"{Djose.KINDS[i]} {kinds[i]} ({pct(kinds[i])})"));
            a = to;
        }
        return new($"This session: {kinds[0]}/{total} successes ({pct(kinds[0])})", kinds[0] > 0 ? Col.GREEN : Col.WHITE, [.. slices]);
    }
}

// ---- turbo, dialogue and steps ----
/// <param name="Count">how many talks it is out of, at the right edge</param>
/// <param name="Columns">the cells stand in columns; false: one after the other</param>
internal sealed record TurboRow(string Name, (string text, uint col)[] Cells, string? Count = null, bool Columns = true) {
    public static TurboRow[] From(TurboStats s) {
        string speed = s.Ms is not double ms ? "none seen yet" : ms < 67.0 ? "67 ms or faster" : $"{ms:F1} ms   ({1000.0 / ms:F1} presses/s)";
        return [
            new("Turbo", [(speed, s.Ms == null ? Col.GREY : Col.TIDUS)]),
            // each press: on time, a frame late (skipped beat), or after one the game never saw (missed)
            new("Beats", s.Ms == null ? [("none seen yet", Col.GREY)]
                : [($"ok {100 - s.SkipPct - s.MissPct:F0}%", Col.WHITE), ($"skip {s.SkipPct:F0}%", Col.WHITE), ($"miss {s.MissPct:F1}%", Col.WHITE)], Columns: false),
            Lengths("1-line", s.One), Lengths("2-line", s.Two), Steps(s.Steps)];
    }

    private static readonly (string, uint)[] NONE = [("no talks yet", Col.GREY)];

    /// <summary>The three commonest lengths, shortest first, the commonest in Tidus's colour.</summary>
    private static TurboRow Lengths(string name, (int talk, int n)[] all) {
        int total = all.Sum(a => a.n);
        if (total == 0) return new(name, NONE);
        (int talk, int n)[] top = [.. all.OrderByDescending(a => a.n).Take(3).OrderBy(a => a.talk)];
        int best = top.Max(a => a.n);
        return new(name, [.. top.Select(a => ($"{a.talk}: {100.0 * a.n / total:F0}%", a.n == best ? Col.TIDUS : Col.WHITE))], $"({total})");
    }

    /// <summary>Stops he walked on between two talks; two or more is the double step a skipped turbo beat can cause.</summary>
    private static TurboRow Steps(int[] steps) {
        int total = steps.Sum();
        if (total == 0) return new("Steps", NONE);
        string[] names = ["0", "1", "2+"];
        return new("Steps", [.. steps.Select((n, i) => ($"{names[i]}: {100.0 * n / total:F0}%", i == 2 && n > 0 ? Col.CHOCO : Col.WHITE))], $"({total})");
    }
}

// ---- the log ----
internal static class LogView {
    /// <summary>The newest lines that fit in <paramref name="rows"/> rows, oldest first, padded at the top to a fixed height.</summary>
    public static List<(string text, uint col)> Lines(IReadOnlyList<(long f, string t, EvKind k)> log, int rows, float width, Func<string, float> measure) {
        List<(string, uint)> lines = [];
        for (int i = log.Count - 1; i >= 0 && lines.Count < rows; i--) {
            List<string> wrapped = Wrap($"f{log[i].f}  {log[i].t}", width, measure);
            for (int j = wrapped.Count - 1; j >= 0 && lines.Count < rows; j--) lines.Add((wrapped[j], Col.Of(log[i].k)));
        }
        while (lines.Count < rows) lines.Add(("", Col.GREY));
        lines.Reverse();
        return lines;
    }

    /// <summary>Word-wraps to a width; later lines are indented.</summary>
    public static List<string> Wrap(string text, float width, Func<string, float> measure) {
        List<string> lines = [];
        string cur = "";
        foreach (string word in text.Split(' ')) {
            string next = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && measure(next) > width) { lines.Add(cur); cur = "  " + word; }
            else cur = next;
        }
        lines.Add(cur);
        return lines;
    }
}

// ---- where they go ----
/// <summary>
///     The left side of the screen: the chart, the turbo widget under it, and the frame bars at the bottom.  The chart
///     sits at the middle of the screen while there is room; bigger text moves it up, and once it reaches the top (under
///     the title) the three stop growing.  So they never overlap, whatever the text size and the screen.
/// </summary>
/// <param name="K">the size they are drawn at</param>
internal readonly record struct LeftSide(float K, float ChartTop, float TurboTop) {
    public const float EDGE = 16f, GAP = 8f, BARS_K = 1.25f;   // the bars are a size up
    public const float WIDTH = 374f, BARS_WIDTH = 440f * BARS_K;

    /// <param name="top">the highest the chart may go</param>
    /// <param name="chart">heights at normal size; 0: switched off</param>
    public static LeftSide From(float height, float top, float k, float chart, float turbo, float bars) {
        static float With(float h) => h > 0 ? h + GAP : 0;
        float all  = With(chart) + With(turbo) + bars, room = height - EDGE - top;
        k = Math.Min(k, room / Math.Max(1f, all));
        float from = Math.Min(height * 0.45f - (chart > 0 ? chart / 2f : 88f) * k, height - EDGE - all * k);
        return new(k, from, from + With(chart) * k);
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

// ---- the close-ups ----
internal enum Area { Crusader, W3, Tidus }

/// <summary>A close-up to draw: the area (game position, size in game units) and how faded in it is (0-1).</summary>
internal readonly record struct Closeup(Area Area, Vector2 Centre, float Span, float Alpha) {
    public string Title => Area switch { Area.Crusader => "at the Crusader", Area.W3 => "at W3", _ => "following Tidus" };
}

/// <summary>
///     When each close-up is open, faded in and out over 10 frames:
///     at the Crusader (from the attempt's first talk until 45 frames after his release; 260 frames after a talk if the
///     trigger is not crossed), centred between his stop and where Tidus crossed the trigger (the trigger's middle until then);
///     at W3 (from Clasko 45 u from it until the chocobo is 40 frames past it);
///     following Tidus (from Clasko 60 u from the Priest until the next attempt).
/// </summary>
internal sealed class CloseupTimer {
    private int      _attempt = -1;
    private long?    _talk, _first, _w3_in, _w3_out, _w3_closest, _priest_in;
    private Vector2? _centre, _crossed;   // the centre glides when it moves (a new stop, the trigger crossed)
    private Vector2  _stop;
    private float    _w3_min = float.MaxValue;

    private static float Fade(long since, long? until, long now) =>
        Math.Clamp(Math.Min((now - since + 1) / 10f, until is long u ? (u + 10 - now) / 10f : 1f), 0f, 1f);

    /// <param name="snaps">everyone's places, one per step, this step last</param>
    public Closeup[] Step(int attempt, long step, IReadOnlyList<Snap> snaps, BarsState? bars) {
        if (attempt != _attempt) {
            _attempt = attempt;
            _talk = _first = _w3_in = _w3_out = _w3_closest = _priest_in = null; _crossed = _centre = null;
            _w3_min = float.MaxValue;
        }
        if (bars is not BarsState b) return [];
        Snap now = snaps[^1];
        if (b.Talk != _talk) { _talk = b.Talk; _stop = now.crus; _crossed = null; _first ??= b.Talk; }
        if (b.Run != null) _crossed ??= now.tid;

        List<Closeup> list = [];
        void Add(Area area, Vector2 centre, float span, float alpha) { if (alpha > 0) list.Add(new(area, centre, span, alpha)); }

        // open right through the setup: a new talk does not restart it
        Vector2 trigger = _crossed ?? (Djose.TRIG[0] + Djose.TRIG[1]) / 2f, target = (_stop + trigger) / 2f;
        _centre = _centre is Vector2 c ? Vector2.Lerp(c, target, 0.15f) : target;
        long? end = b.Script is long script ? b.Talk + script + 45 : _crossed != null ? null : b.Talk + 260;
        Add(Area.Crusader, _centre.Value, Math.Max(60f, 1.5f * Vector2.Distance(_stop, trigger)), Fade(_first ?? b.Talk, end, step));
        if (_crossed == null) return [.. list];

        // the chocobo's route (by W2) joins Clasko's at W3, and it catches him up
        if (now.clasko is Vector2 cl) {
            if (Vector2.Distance(cl, Djose.W3) < 45f)     _w3_in     ??= step;
            if (Vector2.Distance(cl, Djose.PRIEST) < 60f) _priest_in ??= step;
        }
        if (_w3_in != null && _w3_out == null && now.choco is Vector2 ch) {
            float d = Vector2.Distance(ch, Djose.W3);
            if (d < _w3_min) { _w3_min = d; _w3_closest = step; }
            else if (_w3_min < 40f && d > _w3_min + 3f) _w3_out = _w3_closest + 40;
        }
        if (_w3_in is long wi) Add(Area.W3, Djose.W3, 70f, Fade(wi, _w3_out, step));
        if (_priest_in is long pi) {   // his last 7 places averaged, so the box glides
            Vector2 sum = default; int n = 0;
            for (int i = Math.Max(0, snaps.Count - 7); i < snaps.Count; i++) { sum += snaps[i].tid; n++; }
            Add(Area.Tidus, sum / n, 56f, Fade(pi, null, step));
        }
        return [.. list];
    }
}
