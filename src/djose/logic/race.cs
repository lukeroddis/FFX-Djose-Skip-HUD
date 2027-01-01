// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The race after the trigger: Clasko and the chocobo run to the Priest and catch Tidus between them ("the pincer").
 * Two moments show how it went: how far apart they are at W3, and how many frames apart they pass the Priest. */

/// <summary>W3: when Clasko passes it, how far behind him is the chocobo?</summary>
internal sealed class W3Pass {
    /// <summary>The distance the right Hold gives, by stop.  It is the same every time.</summary>
    public static readonly Dictionary<string, double> EXACT = new() { ["X"] = 12.8, ["X-1"] = 13.8 };
    private const double OK_FROM = 12.0, OK_TO = 14.2;   // a Hold one frame off can be in here too (13.2 u from X)
    private const double NEAR = 12;                      // u: this close to W3 before moving away again = passed it

    /// <summary>One of the two has passed, so the order or the distance is known.</summary>
    public bool   Done         { get; private set; }
    public bool   ChocoboFirst { get; private set; }
    /// <summary>The chocobo's distance behind Clasko, unless it was there first.</summary>
    public double Behind       { get; private set; }
    /// <summary>A battle had only just ended, so the distance may be off.</summary>
    public bool   JustAfterBattle;

    private double? _chocobo, _clasko;   // distance from W3 last step
    private bool    _clasko_passed;

    /// <returns>True on the step it is decided.</returns>
    public bool Step(Vector2? chocobo, Vector2? clasko) {
        if (Done) return false;
        double? chocobo_before = _chocobo;
        if (Passes(chocobo, ref _chocobo) && !_clasko_passed) { ChocoboFirst = Done = true; return true; }
        if (Passes(clasko, ref _clasko) && !_clasko_passed) {
            _clasko_passed = true;
            if (chocobo_before is double d) { Behind = Math.Round(d, 1); Done = true; return true; }
        }
        return false;
    }
    private static bool Passes(Vector2? at, ref double? before) {
        if (at is not Vector2 p) return false;
        double now = Vector2.Distance(p, Highroad.W3);
        bool passes = before < NEAR && now > before;
        before = now;
        return passes;
    }

    /// <summary>What it says about the Hold; null before it is decided.  Other: borderline, the chocobo a little early.</summary>
    public Outcome? Verdict => !Done ? null : ChocoboFirst ? Outcome.HoldShort : Judge(Behind);
    public static Outcome Judge(double behind) =>
        behind < OK_FROM - 1 ? Outcome.HoldShort : behind > OK_TO ? Outcome.HoldLong : behind >= OK_FROM ? Outcome.Success : Outcome.Other;

    /// <summary>The right Hold and the exact distance it gives.  Only this is green in the log, as W3 alone proves nothing.</summary>
    public bool IsExact(string spot, long? hold) => !ChocoboFirst && !JustAfterBattle && Holds.IsRight(spot, hold)
                                                    && EXACT.TryGetValue(spot, out double need) && Math.Abs(Behind - need) < 0.15;

    /// <summary>The log's line.</summary>
    public string Describe(string spot) => "W3: " + (ChocoboFirst ? "chocobo there before Clasko" : FormattableString.Invariant($"chocobo {Behind} u behind Clasko"))
        + (EXACT.TryGetValue(spot, out double need) ? FormattableString.Invariant($" ({spot} needs {need:F1})") : "")
        + (JustAfterBattle ? ", may be off: a battle had just ended" : "");
}

/// <summary>The pincer: frames between Clasko and the chocobo passing the Priest (the line through him across the road).</summary>
internal sealed class Pincer {
    private const int OK_FROM = 6, OK_TO = 7;

    /// <summary>When each passed the Priest, in field frames (no battles).</summary>
    public long? ChocoboAt { get; private set; }
    public long? ClaskoAt  { get; private set; }
    /// <summary>Frames the chocobo is after Clasko; below 0: before him.</summary>
    public int?  Gap => (int?)(ChocoboAt - ClaskoAt);

    private double _chocobo, _clasko;   // which side of the line last step: below 0 before it

    /// <returns>True on the step both have passed.</returns>
    public bool Step(long field, Vector2? chocobo, Vector2? clasko) {
        if (Gap != null) return false;
        if (Crosses(chocobo, ref _chocobo)) ChocoboAt ??= field;
        if (Crosses(clasko,  ref _clasko))  ClaskoAt  ??= field;
        return Gap != null;
    }
    private static bool Crosses(Vector2? at, ref double before) {
        if (at is not Vector2 p) return false;
        double now = p.X - Highroad.PRIEST.X + p.Y - Highroad.PRIEST.Y;
        bool crosses = before < 0 && now >= 0;
        before = now;
        return crosses;
    }

    /// <summary>What it says about the Hold; null before both have passed.  Other: just outside the gap that works.</summary>
    public Outcome? Verdict => Gap is int g ? Judge(g) : null;
    public static Outcome Judge(int gap) =>
        gap is >= OK_FROM and <= OK_TO ? Outcome.Success : gap >= OK_TO + 2 ? Outcome.HoldLong : gap <= OK_FROM - 3 ? Outcome.HoldShort : Outcome.Other;

    /// <summary>The log's line: the numbers only.  The Hold and the result say which way it failed, and this must not seem to disagree.</summary>
    public static string Describe(int gap) => $"Pincer: chocobo {Order(gap)} Clasko (needs {OK_FROM}-{OK_TO} after)";
    /// <summary>"7 frames after" or "4 frames before".</summary>
    public static string Order(int gap) => $"{Math.Abs(gap)} frames {(gap < 0 ? "before" : "after")}";
}

/// <summary>
///     A battle puts everyone back a frame but leaves them facing the way they had already turned, so whoever is in a
///     corner cuts it.  These are the frames after the trigger when that ruins the right Hold (simulated; the ones at W3
///     also seen in logs).  At W1 the chocobo turns as soon as the Crusader lets him go, so that one counts from his release.
/// </summary>
internal static class Corners {
    // simulated, except 181 at W2 from X: logged twice, both with the chocobo 3 frames after Clasko
    private static readonly (string spot, int from, int to, string where)[] ALL = [
        ("X", 181, 183, "W2"), ("X", 390, 396, "W3"), ("X-1", 183, 186, "W2"), ("X-1", 389, 394, "W3")];

    /// <summary>
    ///     Is the chocobo turning at W1 this many frames after the release?  Logged: harmless at 0, 9, 10 and later from X-1;
    ///     1 ruined it the only time it was seen there.
    /// </summary>
    public static bool AtW1(string spot, long after_release) =>
        spot == "X-1" ? after_release is >= 1 and <= 8 : after_release is >= 2 and <= 9;

    /// <summary>The corner whose frames this is close to, or null.  They are simulated, so an encounter just beside them may still be to blame.</summary>
    public static string? Near(string spot, long frame) {
        const int CLOSE = 10;
        int hold = Holds.NEEDED.GetValueOrDefault(spot);
        if (frame >= hold && frame <= hold + CLOSE) return "W1";
        return ALL.FirstOrDefault(c => c.spot == spot && frame >= c.from - CLOSE && frame <= c.to + CLOSE).where;
    }

    /// <summary>The corner a battle this many frames after the trigger disturbs, or null.</summary>
    public static string? At(string spot, long frame) => ALL.FirstOrDefault(c => c.spot == spot && frame >= c.from && frame <= c.to).where;
}
