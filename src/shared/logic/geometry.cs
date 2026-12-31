// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Geometry on the ground: (x, z) in the game, north is +z and east is +x.</summary>
internal static class Geometry {
    /// <summary>Which side of the line a -> b the point is on: below 0 or above it.</summary>
    public static double Side(Vector2 a, Vector2 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    /// <summary>True if the move p -> q crosses the segment a-b.</summary>
    public static bool SegmentsCross(Vector2 p, Vector2 q, Vector2 a, Vector2 b) =>
        Side(a, b, p) < 0 != Side(a, b, q) < 0 && Side(p, q, a) < 0 != Side(p, q, b) < 0;

    /// <summary>Compass bearing: 0 = north, 90 = east.</summary>
    public static double Bearing(double dx, double dz) => Mod(Math.Atan2(dx, dz) * 180 / Math.PI, 360);

    /// <summary>The remainder, never below 0.</summary>
    public static double Mod(double a, double m) => ((a % m) + m) % m;

    /// <summary>Is the point inside any of these outlines?</summary>
    public static bool InAny(Vector2[][] areas, Vector2 p) => areas.Any(a => Inside(a, p));

    /// <summary>Is the point inside this outline?  (Counts the edges to one side of it: an odd number means inside.)</summary>
    public static bool Inside(Vector2[] outline, Vector2 p) {
        bool inside = false;
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++) {
            Vector2 a = outline[i], b = outline[j];
            if (a.Y > p.Y != b.Y > p.Y && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    /// <summary>The outline's nearest point.</summary>
    public static Vector2 Nearest(Vector2[] outline, Vector2 p) {
        Vector2 best = outline[0];
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++) {
            Vector2 a = outline[j], ab = outline[i] - a;
            Vector2 q = a + ab * Math.Clamp(Vector2.Dot(p - a, ab) / Math.Max(1e-6f, ab.LengthSquared()), 0f, 1f);
            if (Vector2.Distance(q, p) < Vector2.Distance(best, p)) best = q;
        }
        return best;
    }
}
