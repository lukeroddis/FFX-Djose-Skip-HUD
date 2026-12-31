// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The Djose Highroad: where things are, and what the stops are called.
 * Positions are (x, z) on the ground; the game's y is height and points down. */
internal static class Highroad {
    /// <summary>The game's number for the Djose Highroad.</summary>
    public const int AREA = 93;

    // ---- the Crusader's road near the X-spot (from the game's script) ----
    private static readonly Vector2 ROAD_START = new(-215.338f, -521.666f), ROAD_END = new(-96.1222f, -27.5842f), W1 = new(-93.4667f, -33.1836f);
    /// <summary>The way he walks, and the way across it.</summary>
    public static readonly Vector2 HEAD = Vector2.Normalize(ROAD_END - ROAD_START), PERP = new(HEAD.Y, -HEAD.X);
    public static readonly Vector2 X_SPOT = ROAD_START + HEAD * Vector2.Dot(W1 - ROAD_START, HEAD);

    // He only ever stops on a grid: X-1 is 0.30 u past the X-spot, X is 1.96 u past it, and so on.
    public const double GRID0 = 0.297, GRID_STEP = 1.667;
    /// <summary>This far along his road he is at X+1: an overstep.</summary>
    public const double OVERSTEP_AT = GRID0 + 2 * GRID_STEP - 0.4;

    // ---- lines Tidus crosses ----
    /// <summary>Crossing it makes the chocobo appear: "the trigger".</summary>
    public static readonly Vector2[] TRIGGER = [new(-102.64f, 19.8441f), new(-21.8076f, 24.017f)];
    /// <summary>The cutscene at the end of the Highroad.  Carried over it: the skip worked.</summary>
    public static readonly Vector2[] CUTSCENE = [new(508.754f, 840.871f), new(581.755f, 764.817f)];

    /// <summary>Waypoint 3, where Clasko's and the chocobo's routes join.</summary>
    public static readonly Vector2 W3     = new(212.109f, 506.889f);
    public static readonly Vector2 PRIEST = new(442.505f, 665.169f);

    /// <summary>(along, across) the Crusader's road, from the X-spot.</summary>
    public static (double along, double across) OnRoad(Vector2 p) {
        Vector2 v = p - X_SPOT;
        return (Vector2.Dot(v, HEAD), Vector2.Dot(v, PERP));
    }

    /// <summary>The name of the stop this far along his road: "X", "X-1", ... or "near X-8" away from his usual stops.</summary>
    public static string SpotName(double along) {
        double k = Math.Round((along - GRID0) / GRID_STEP);   // which stop: 0 = X-1, 1 = X
        if (Math.Abs(along - (GRID0 + k * GRID_STEP)) > 0.4 || k < -6 || k > 3) return $"near X{(int)k - 1:+0;-0;+0}";
        return k == 1 ? "X" : $"X{(int)k - 1:+0;-0}";
    }

    /// <summary>For a sentence: "on X-1", or "near X-8".</summary>
    public static string On(string spot) => spot.StartsWith("near") ? spot : $"on {spot}";

    /// <summary>Which side of the trigger: below 0 before it, 0 or more past it.</summary>
    public static double TriggerSide(Vector2 p) => Geometry.Side(TRIGGER[0], TRIGGER[1], p);
}
