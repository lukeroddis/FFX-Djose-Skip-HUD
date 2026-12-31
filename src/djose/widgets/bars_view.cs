// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>One coloured block of a frame bar.</summary>
internal readonly record struct Segment(long Frames, uint Col, string Label);

/// <summary>What the Frame Widget shows.</summary>
/// <param name="Frames">frames since the talk</param>
/// <param name="Target">the dashed line: how many frames in, and its label</param>
/// <param name="Verdict">the lines under the bars, once he has let go</param>
internal sealed record BarsView(long Frames, string? Spot, Segment[] Tidus, Segment[] Crusader, (long at, string label)? Target, Line[] Verdict) {
    private const int GIVE_UP = 300;   // a talk this long ago that never reached the trigger: an overstep, or walked away

    /// <summary>Null: nothing to show.</summary>
    public static BarsView? From(BarsState? state) {
        if (state is not BarsState s || (s.Run == null && s.Now - s.TalkAt > GIVE_UP)) return null;

        // Each segment grows from the end of the one before it, up to its full length once that is known.
        static long Grown(long? so_far, long? full) => Math.Max(0, Math.Min(so_far ?? 0, full ?? long.MaxValue));
        long now = Math.Max(0, s.Now - s.TalkAt);
        int? need = Holds.NEEDED.TryGetValue(s.Spot, out int n) ? n : null;

        long talk          = Grown(now, s.Talk);
        long run           = s.Still ? 0 : Grown(now - s.Talk, s.Run);
        long since_trigger = Grown(now - s.Talk - s.Run, null);
        long pause         = Math.Min(since_trigger, s.Pauses);   // a frame off the Hold for each: its own block, so the Hold to reach stays the same
        long hold          = Grown(since_trigger - pause, s.Hold);
        List<Segment> tidus = [new(talk, s.TalkUnknown ? Col.TIDUS_DIM : Col.TIDUS, s.TalkUnknown ? "Talk ?" : $"Talk {talk}"),
                               new(run, Col.TIDUS_RUN, $"Run {run}")];
        if (pause > 0) tidus.Add(new(pause, Col.WHITE, $"Pause {pause}"));
        tidus.Add(new(hold, Cast.CHOCOBO, $"Hold {hold}"));

        long? release   = s.ToRelease ?? s.Talk + s.Run + s.Pauses + s.Hold;   // both bars end here
        long? full_spin = release - Holds.PRAY - s.Stay;
        long pray = Grown(now, Holds.PRAY);
        long spin = Grown(now - Holds.PRAY, full_spin);
        long stay = Grown(now - Holds.PRAY - full_spin, s.Stay);
        Segment[] crusader = [new(pray, Cast.CRUSADER, $"Pray {pray}"), new(spin, Cast.CRUSADER_SPIN, stay > 0 ? "" : $"Spin {spin}"),
                              new(stay, Cast.CRUSADER_STAY, stay > 0 ? $"Spin {spin} + Stay {stay}" : "")];

        (long, string)? target = s.Talk + s.Run + s.Pauses + need is long at ? (at, $"{s.Spot} needs Hold {need}") : null;
        Line[] verdict = s.Hold is long held && now >= release ? VerdictOn(held, need, s) : [];
        return new(now, s.Spot.StartsWith('X') ? s.Spot : null, [.. tidus], crusader, target, verdict);
    }

    private static Line[] VerdictOn(long held, int? need, in BarsState s) {
        List<Line> lines = [new($"Chocobo held {held} frames" + (need != null ? $" ({s.Spot} needs {need})" : ""), 17f,
                                need == null ? Col.WHITE : held == need ? Col.GREEN : Col.RED)];
        if (Holds.Result(s.Spot, held) is HoldResult r)
            lines.Add(r.Outcome == Outcome.Success ? new("Correct Hold", 19f, Col.GREEN) : new(char.ToUpper(r.Text[0]) + r.Text[1..], 19f, Col.RED));
        // the attempt's own result: the Hold can be right and it still fail at the Priest
        if (s.Result != null) lines.Add(new("Result: " + s.Result, 17f, s.ResultGood ? Col.GREEN : Col.RED));
        return [.. lines];
    }
}
