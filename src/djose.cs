// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>How an attempt ended, in the order of the session chart.  The Hold, W3 and the pincer are judged with it too.</summary>
internal enum Kind { Success, HoldShort, HoldLong, PriestPosition, Encounter, Overstep, Other }

/// <summary>What a Hold gives: the kind, and the words for it.</summary>
internal readonly record struct HoldResult(Kind Kind, string Text);

/* The Djose Highroad's places and timings, and what they mean for an attempt.  No game access here.
 * Positions are (x, z) on the ground; the game's y is height and points down. */
internal static class Djose {
    // ---- game memory (module offsets) ----
    public const nint   ACTORS_COUNT     = 0x1FC44E0; // int
    public const nint   FRAME_COUNTER    = 0x88FBAC;  // uint, +1 per game logic frame
    public const nint   BATTLE_STATE     = 0xD2A8E0;  // byte, 0 on the field
    public const nint   GAME_SPEED       = 0x8E82B4;  // byte, 0 normal, 1 = x2, 2 = x4 (PC Booster)
    public const nint   STEPS_LEFT       = 0xEFB808;  // int, steps the main loop still has to run in this frame
    // ints, not 0 while the field stands still: the triangle menu, the pause, and one more the main loop checks with them.
    // The Escape menu sets none: the main loop stops, and the frame counter has jumped when it goes on
    public static readonly nint[] MENUS      = [0xF40824, 0xF40828, 0xF4082C];
    public const ushort TIDUS_ID         = 0x0001;
    public const ushort CRUSADER_ID      = 0x2082;    // the purple Crusader
    public const int    CRUSADER_WORKER  = 10;        // script worker w0A

    // ---- his road near the X-spot (script data) ----
    static readonly Vector2 P0 = new(-215.338f, -521.666f), P1 = new(-96.1222f, -27.5842f), W1 = new(-93.4667f, -33.1836f);
    public static readonly Vector2 HEAD, PERP, X_SPOT;

    public const double GRID0 = 0.297, GRID_STEP = 1.667;   // his frame grid near X: X-1 = 0.30, X = 1.96
    public const double OVERSTEP_AT = GRID0 + 2 * GRID_STEP - 0.4;   // on his road from X: he is at X+1

    public static readonly Vector2[] TRIG     = [new(-102.64f, 19.8441f), new(-21.8076f, 24.017f)];   // chocobo-spawn trigger
    public static readonly Vector2[] CUT_TRIG = [new(508.754f, 840.871f), new(581.755f, 764.817f)];   // end-of-Highroad cutscene
    public static readonly Vector2   PRIEST   = new(442.505f, 665.169f);

    public const int CUT_LATEST = 700;   // field frames after the trigger: carried successes cross at 589-590
    public const int FAIL_AFTER = 1200;  // frames after the trigger with no success = fail
    public const int PRAY       = 181;
    public const int STILL_FRAMES = 8;   // a stop this long within 30 u of the Priest = arrived
    public const int HELD_FAIL    = 250; // still not carried this many frames after arriving = fail

    public static readonly Dictionary<string, int> RUN       = new() { ["X"] = 25, ["X-1"] = 26 };
    public static readonly Dictionary<string, int> SUCCESS_N = new() { ["X"] = 132, ["X-1"] = 136 };

    // What each Hold gives, by spot, the same in every language.  Too short: the chocobo gets ahead; too long: it falls behind Clasko.
    static readonly HoldResult RIGHT = new(Kind.Success, "right"), TOO_SHORT = new(Kind.HoldShort, "Hold too short"),
                               TOO_LONG = new(Kind.HoldLong, "Hold too long"), UNTESTED = new(Kind.Other, "untested");
    static readonly Dictionary<string, Dictionary<int, HoldResult>> RESULTS = new() {
        ["X"]   = new() { [130] = TOO_SHORT, [131] = TOO_SHORT, [132] = RIGHT, [133] = TOO_LONG, [134] = TOO_LONG, [135] = TOO_LONG },
        ["X-1"] = new() { [135] = TOO_SHORT, [136] = RIGHT, [137] = TOO_LONG },
        ["X-2"] = new() { [132] = TOO_SHORT, [133] = UNTESTED, [134] = new(Kind.HoldLong, "Hold probably too long") },
    };
    static readonly Dictionary<string, Dictionary<string, int>> RUN_LANG = new() { ["ch"] = new() { ["X"] = 26 } };

    public static string? Lang;   // the game's text language, from GameSetting.ini

    // ---- the pincer, W3 and where to stand at the Priest ----
    public const ushort CHOCO = 0x5033, LEAD = 0x20E5, ELMA = 0x20E4;   // chocobo, Clasko, Elma
    public static readonly Vector2 W3 = new(212.109f, 506.889f); // where Clasko's and the chocobo's routes join
    public static readonly (double lo, double hi) W3_OK  = (12.0, 14.2);
    // With the right Hold the distance at W3 is the same every time.  One a frame off can be inside W3_OK too (13.2 u from X).
    public static readonly Dictionary<string, double> W3_EXACT = new() { ["X"] = 12.8, ["X-1"] = 13.8 };
    public static readonly (int lo, int hi)       GAP_OK = (6, 7);
    public const int    SPOT_FRAMES_BEFORE = 6;
    // A battle puts everyone back a frame but leaves them facing the way they had already turned, so whoever is in a corner cuts it.
    // Frames after the trigger when that ruins the right Hold (simulated; the ones at W3 also seen in logs).
    private static readonly Dictionary<string, (int lo, int hi, string where)[]> CORNERS = new() {
        ["X"]   = [(183, 183, "W2"), (390, 396, "W3")],
        ["X-1"] = [(183, 186, "W2"), (389, 394, "W3")],
    };
    public const double ROUTE_BEARING = 55.6;
    public const double TALK_RANGE = 15, STAND_EDGE = 0.3;   // this little outside a stand area counts as on the edge

    /// <summary>A place by the Priest (game units from him) as (along the route, + is past him; to its right).</summary>
    public static Vector2 StandCoords(Vector2 from_priest) {
        float sa = MathF.Sin((float)(ROUTE_BEARING * Math.PI / 180)), ca = MathF.Cos((float)(ROUTE_BEARING * Math.PI / 180));
        return new(from_priest.X * sa + from_priest.Y * ca, from_priest.X * ca - from_priest.Y * sa);
    }
    /// <summary>The other way: (along, right) to game units from the Priest.</summary>
    public static Vector2 FromStand(Vector2 at) {
        float sa = MathF.Sin((float)(ROUTE_BEARING * Math.PI / 180)), ca = MathF.Cos((float)(ROUTE_BEARING * Math.PI / 180));
        return new(at.X * sa + at.Y * ca, at.X * ca - at.Y * sa);
    }

    /// <summary>"9.1 u past the Priest, 9.4 u right".</summary>
    public static string StandText(Vector2 at) => FormattableString.Invariant(
        $"{Math.Abs(at.X):F1} u {(at.X < 0 ? "before" : "past")} the Priest, {Math.Abs(at.Y):F1} u {(at.Y < 0 ? "left" : "right")}");

    /// <summary>Standing there: good, on the edge (just outside), or how far off and which way.</summary>
    /// <param name="before_elma">his text was open before Elma pushed him: she moves him, so other places work</param>
    public static (string text, bool works, bool edge) Stand(Vector2 at, bool before_elma) {
        // out of range and not pushed there by Elma: no text was open, so he was still free to move
        if (!before_elma && at.Length() > TALK_RANGE + 0.5) return ("not talking to the Priest, too far away", false, false);
        Vector2[][] areas = before_elma ? StandData.BEFORE : StandData.AFTER;
        bool inside = areas.Any(a => Inside(a, at));
        Vector2 off = at - areas.Select(a => Nearest(a, at)).MinBy(p => Vector2.Distance(p, at));   // from the nearest area that works
        bool edge = off.Length() <= STAND_EDGE;
        if (inside) return (StandData.ANY.Any(a => Inside(a, at)) ? "good, works whenever you get there" : "good", true, false);
        string ahead = off.X > 0 ? "too far past the Priest" : "not far enough past the Priest", across = off.Y > 0 ? "too far right" : "too far left";
        float x = Math.Abs(off.X), y = Math.Abs(off.Y);
        if (at.X < 0 && at.X - off.X < 0) ahead = off.X > 0 ? "too close to the Priest" : "too far before the Priest";   // he and the area are both in front of him
        if (edge) return ("on the edge, a little " + (x > 1.5f * y ? ahead : across), false, true);
        // one way is enough when the other hardly matters; the nearest place is often diagonal, and then both do
        return (Math.Min(x, y) < 0.45f * Math.Max(x, y) ? FormattableString.Invariant($"{off.Length():F1} u {(x > y ? ahead : across)}")
                                                        : FormattableString.Invariant($"{y:F1} u {across}, {x:F1} u {ahead}"), false, false);
    }

    public static bool Inside(Vector2[] loop, Vector2 p) {
        bool on = false;
        for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++) {
            Vector2 a = loop[i], b = loop[j];
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) on = !on;
        }
        return on;
    }
    private static Vector2 Nearest(Vector2[] loop, Vector2 p) {
        Vector2 best = loop[0];
        for (int i = 0, j = loop.Length - 1; i < loop.Length; j = i++) {
            Vector2 a = loop[j], ab = loop[i] - a;
            Vector2 q = a + ab * Math.Clamp(Vector2.Dot(p - a, ab) / Math.Max(1e-6f, ab.LengthSquared()), 0f, 1f);
            if (Vector2.Distance(q, p) < Vector2.Distance(best, p)) best = q;
        }
        return best;
    }

    /// <summary>The pincer, from how many frames after Clasko the chocobo passes the Priest.  Other: just outside the working gap.</summary>
    /// <summary>The corner a battle this many frames after the trigger disturbs, or null.</summary>
    public static string? Corner(string spot, long frame) =>
        CORNERS.TryGetValue(spot, out var all) ? all.FirstOrDefault(c => frame >= c.lo && frame <= c.hi).where : null;

    public static Kind? GapVerdict(int? gap) => gap switch {
        null                                         => null,
        int g when g >= GAP_OK.lo && g <= GAP_OK.hi => Kind.Success,
        int g when g >= GAP_OK.hi + 2                => Kind.HoldLong,
        int g when g <= GAP_OK.lo - 3                => Kind.HoldShort,
        _                                            => Kind.Other,
    };

    /// <summary>W3, from the chocobo's distance behind Clasko when he passes it.  Other: borderline, a little early.</summary>
    public static Kind W3Verdict(double behind) =>
        behind < W3_OK.lo - 1 ? Kind.HoldShort : behind > W3_OK.hi ? Kind.HoldLong : behind >= W3_OK.lo ? Kind.Success : Kind.Other;

    static Djose() {
        HEAD = Vector2.Normalize(P1 - P0);
        PERP = new(HEAD.Y, -HEAD.X);
        float t = Vector2.Dot(W1 - P0, HEAD);
        X_SPOT = P0 + HEAD * t;
    }

    /// <summary>(along, across) his road, from the X-spot.</summary>
    public static (double along, double across) Road(Vector2 p) {
        Vector2 v = p - X_SPOT;
        return (Vector2.Dot(v, HEAD), Vector2.Dot(v, PERP));
    }

    public static double Mod(double a, double m) => ((a % m) + m) % m;

    /// <summary>Compass bearing: 0 = north (+z), 90 = east (+x).</summary>
    public static double Bearing(double dx, double dz) => Mod(Math.Atan2(dx, dz) * 180 / Math.PI, 360);

    public static string SpotName(double s) {
        double k = Math.Round((s - GRID0) / GRID_STEP);   // banker's rounding, as Python's round()
        if (Math.Abs(s - (GRID0 + k * GRID_STEP)) > 0.4 || k < -6 || k > 3) return $"near X{(int)k - 1:+0;-0;+0}";   // off his usual stops
        return k == 1 ? "X" : $"X{(int)k - 1:+0;-0}";
    }

    public static double TrigSide(Vector2 p) {
        Vector2 a = TRIG[0], b = TRIG[1];
        return (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    }

    /// <summary>True if the move p -> q crosses the segment a-b.</summary>
    public static bool SegmentsCross(Vector2 p, Vector2 q, Vector2 a, Vector2 b) {
        static double S(Vector2 o, Vector2 u, Vector2 v) => (u.X - o.X) * (v.Y - o.Y) - (u.Y - o.Y) * (v.X - o.X);
        return (S(a, b, p) < 0) != (S(a, b, q) < 0) && (S(p, q, a) < 0) != (S(p, q, b) < 0);
    }

    /// <summary>What this Hold gives from this spot; null if nothing is known about the spot.</summary>
    public static HoldResult? Result(string spot, long hold) {
        int n = (int)hold;
        if (RESULTS.TryGetValue(spot, out var s) && s.TryGetValue(n, out var r)) return r;
        // further off than the table: the same fail, only worse
        return SUCCESS_N.TryGetValue(spot, out int target) ? n < target ? TOO_SHORT : TOO_LONG : null;
    }

    /// <summary>The usual Run from this spot; null if not known.</summary>
    public static int? Run(string spot) {
        if (Lang != null && RUN_LANG.TryGetValue(Lang, out var l) && l.TryGetValue(spot, out int r)) return r;
        return RUN.TryGetValue(spot, out int r2) ? r2 : null;
    }

    /// <summary>The language code from the game's settings (e.g. "jp"); null if it cannot be read.</summary>
    public static string? ReadLanguage(string? path = null) {
        try {
            path ??= Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                                    "SQUARE ENIX", "FINAL FANTASY X&X-2 HD Remaster", "GameSetting.ini");
            foreach (string line in File.ReadLines(path)) {
                int eq = line.IndexOf('=');
                if (eq > 0 && line[..eq].Trim().Equals("language", StringComparison.OrdinalIgnoreCase)) {
                    string v = line[(eq + 1)..].Trim().ToLowerInvariant();
                    return v.Length > 0 ? v : null;
                }
            }
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>The kinds' names in the session chart, in the order of Kind.</summary>
    public static readonly string[] KINDS = ["Success", "Hold too short", "Hold too long", "Priest position",
                                             "Encounter", "Overstep", "Other"];

    public static bool WrongHold(Kind? k) => k is Kind.HoldShort or Kind.HoldLong;
    /// <summary>"Hold too short" or "Hold too long", for a line of text.</summary>
    public static string WrongHoldText(Kind k) => (k == Kind.HoldShort ? TOO_SHORT : TOO_LONG).Text;
}
