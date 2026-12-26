// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Djose Highroad numbers, ported from sim/live_logger.py (same names where possible).
 * Positions are (x, z) on the ground; the game's y is height and points down. */
internal static class Djose {
    // ---- game memory (module offsets) ----
    public const nint   ACTORS_COUNT     = 0x1FC44E0; // int
    public const nint   FRAME_COUNTER    = 0x88FBAC;  // uint, +1 per game logic frame
    public const nint   BATTLE_STATE     = 0xD2A8E0;  // byte, 0 on the field
    public const nint   BATTLE_FORMATION = 0xD2A8EC;  // ushort
    public const nint   GAME_SPEED       = 0x8E82B4;  // byte, 0 normal, 1 = x2, 2 = x4 (PC Booster)
    public const nint   ENC_ON           = 0x8421D8;  // byte, 1 encounters on
    public const ushort TIDUS_ID         = 0x0001;
    public const ushort CRUSADER_ID      = 0x2082;    // the purple Crusader
    public const int    CRUSADER_WORKER  = 10;        // script worker w0A

    // ---- his road near the X-spot (script data) ----
    static readonly Vector2 P0 = new(-215.338f, -521.666f), P1 = new(-96.1222f, -27.5842f), W1 = new(-93.4667f, -33.1836f);
    public static readonly Vector2 HEAD, PERP, X_SPOT;

    public const double GRID0 = 0.297, GRID_STEP = 1.667;   // his frame grid near X: X-1 = 0.30, X = 1.96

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

    // Release frames after the trigger, by spot (short forms of live_logger.RESULTS).  X 133 and 134 were "chocobo lined
    // up behind Clasko" until 2026-12-26: he is behind Clasko in the successes too, and the cure is the same, a shorter Hold.
    static readonly Dictionary<string, Dictionary<int, string>> RESULTS = new() {
        ["X"]   = new() { [130] = "chocobo too fast", [131] = "chocobo too fast", [132] = "SUCCESS",
                          [133] = "Clasko too fast", [134] = "Clasko too fast", [135] = "Clasko too fast" },
        ["X-1"] = new() { [135] = "chocobo too fast", [136] = "SUCCESS", [137] = "Clasko too fast" },
        ["X-2"] = new() { [132] = "chocobo too fast", [133] = "untested", [134] = "probably Clasko too fast" },
    };
    static readonly Dictionary<string, Dictionary<string, Dictionary<int, string>>> RESULTS_LANG = new() {
        ["ch"] = new() { ["X"] = new() { [130] = "untested", [131] = "SUCCESS (tentative)", [132] = "SUCCESS" } },
    };
    static readonly Dictionary<string, Dictionary<string, int>> RUN_LANG = new() { ["ch"] = new() { ["X"] = 26 } };

    public static string? Lang;   // the game's text language, from GameSetting.ini

    // ---- step 2: the pincer, W3, the Priest stand, the "if final" prediction ----
    public const ushort CHOCO = 0x5033, LEAD = 0x20E5, ELMA = 0x20E4;   // chocobo, Clasko, Elma
    public static readonly Vector2 W3 = new(212.109f, 506.889f); // where Clasko's and the chocobo's routes join
    public static readonly (double lo, double hi) W3_OK  = (12.0, 14.2);
    public static readonly (int lo, int hi)       GAP_OK = (6, 7);
    public const int    SPOT_FRAMES_BEFORE = 6;
    public const double ROUTE_BEARING = 55.6;
    public static readonly (double lo, double hi) BAND_ALONG = (-5.0, 11.0);
    public const double BAND_EDGE = 0.5;
    public const string BAND_TEXT = "8-9 u right of the route, out to 12 u by 9 u past the Priest; 5 u before to 11 u past him";
    public const int    START_BEST = 26;   // Japanese: Talk is 26 or 27
    static readonly Dictionary<string, int> START_BEST_LANG = new() { ["ch"] = 23 };

    public static int StartBest() => Lang != null && START_BEST_LANG.TryGetValue(Lang, out int s) ? s : START_BEST;

    static (double lo, double hi) BandSide(double along) => (7.8 + 0.06 * along, Math.Max(9.3 + 0.15 * along, 9.2 + 0.31 * along));

    public static (double side, double along) BandCoords(double b, double d) {
        double r = b * Math.PI / 180, a = ROUTE_BEARING * Math.PI / 180;
        double dx = d * Math.Sin(r), dz = d * Math.Cos(r);
        return (dx * Math.Cos(a) - dz * Math.Sin(a), dx * Math.Sin(a) + dz * Math.Cos(a));
    }

    /// <summary>What is wrong with standing at bearing b, d u from the Priest; null if inside the working strip.</summary>
    public static string? SpotProblem(double b, double d) {
        (double side, double along) = BandCoords(b, d);
        (double lo, double hi) = BandSide(Math.Clamp(along, BAND_ALONG.lo, BAND_ALONG.hi));
        double outside = Math.Max(Math.Max(BAND_ALONG.lo - along, along - BAND_ALONG.hi), Math.Max(lo - side, side - hi));
        if (outside <= 0) return null;
        if (outside <= BAND_EDGE) return $"on the edge ({outside:F1} u outside the strip, about 1 in 6 work)";
        if (along < BAND_ALONG.lo) return $"too far back ({-along:F1} u behind the Priest)";
        if (along > BAND_ALONG.hi) return $"too far ahead ({along:F1} u past the Priest)";
        if (side < lo) return $"too close to the route ({side:F1} u, needs {lo:F1}-{hi:F1})";
        return $"too far out ({side:F1} u, needs {lo:F1}-{hi:F1})";
    }

    public static string? GapVerdict(int? g) {
        if (g is not int v) return null;
        if (v >= GAP_OK.lo && v <= GAP_OK.hi) return "pincer timed right";
        if (v >= GAP_OK.hi + 2) return "Clasko too fast";
        if (v <= GAP_OK.lo - 3) return "chocobo too fast";
        return "just outside the logged success gap";
    }

    /// <summary>W3 reading: "chocobo first", or the chocobo's distance behind Clasko when he passed W3.</summary>
    public static string? W3Verdict(string? w) {
        if (w == null) return null;
        if (w == "chocobo first") return "chocobo too fast";
        double v = double.Parse(w, CultureInfo.InvariantCulture);
        if (v < W3_OK.lo - 1) return "chocobo too fast";
        if (v > W3_OK.hi) return "Clasko too fast";
        if (v >= W3_OK.lo) return "right";
        return "borderline (chocobo a little early)";
    }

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

    public static string? Result(string spot, int hold) {
        if (Lang != null && RESULTS_LANG.TryGetValue(Lang, out var l) && l.TryGetValue(spot, out var ls) && ls.TryGetValue(hold, out var r1))
            return r1;
        if (RESULTS.TryGetValue(spot, out var s) && s.TryGetValue(hold, out var r2)) return r2;
        // further off than the table: the same fail, only worse
        return SUCCESS_N.TryGetValue(spot, out int tg) ? hold < tg ? "chocobo too fast" : "Clasko too fast" : null;
    }

    public static int? Run(string spot) {
        if (Lang != null && RUN_LANG.TryGetValue(Lang, out var l) && l.TryGetValue(spot, out int r)) return r;
        return RUN.TryGetValue(spot, out int r2) ? r2 : null;
    }

    /// <summary>The language code from the game's settings (e.g. "jp"), as live_logger.game_language().</summary>
    public static string? ReadLanguage() {
        try {
            string path = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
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

    // ---- outcome kinds for the session chart ----
    public static readonly string[] KINDS = ["Success", "Chocobo too fast", "Clasko too fast", "Priest position",
                                             "Encounter", "Overstep", "Other"];
    public const int SUCCESS = 0, CHOCO_FAST = 1, CLASKO_FAST = 2, PRIEST_POS = 3, ENCOUNTER = 4, OVERSTEP = 5, OTHER = 6;
    public static int KindOf(string verdict) => verdict.Contains("Clasko too fast") ? CLASKO_FAST
        : verdict.Contains("chocobo too fast") ? CHOCO_FAST : OTHER;
}
