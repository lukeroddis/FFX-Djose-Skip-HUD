// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Drawing helpers for every widget.</summary>
internal static unsafe class Paint {
    /// <summary>Every box of the last drawing, for tools/drawtest to check that none overlap.  Null in the game.</summary>
    public static List<(Vector2 min, Vector2 max)>? Boxes = null;

    /// <summary>A widget's box: dark, see-through, with a light edge.</summary>
    public static void Panel(ImDrawListPtr dl, Vector2 at, Vector2 size, float round, float alpha = 1f, float edge = 2f) {
        dl.AddRectFilled(at, at + size, Col.Fade(Col.BOX, alpha), round);
        dl.AddRect      (at, at + size, Col.Fade(Col.EDGE, alpha), round, edge);
        Boxes?.Add((at, at + size));
    }

    /// <summary>How big a text is at this size.</summary>
    public static Vector2 Measure(string t, float size) {
        ImGui.PushFont(null, size); Vector2 v = ImGui.CalcTextSize(t); ImGui.PopFont(); return v;
    }

    public static void Text(ImDrawListPtr dl, Vector2 pos, string t, float size, uint col, bool shadow = false) {
        if (t.Length == 0) return;
        if (shadow) dl.AddText(ImGui.GetFont(), size, pos + new Vector2(2f), col & 0xFF000000, t);
        dl.AddText(ImGui.GetFont(), size, pos, col, t);
    }

    /// <summary>
    ///     Fills a polygon of any shape.  ImGui needs the points clockwise on screen: the other way round it fills across
    ///     the hollows, outside the outline.
    /// </summary>
    public static void FillPolygon(ImDrawListPtr dl, Vector2[] points, uint col) {
        fixed (Vector2* p = points) fill(dl, p, points.Length, col);
    }
    private static void fill(ImDrawListPtr dl, Vector2* p, int n, uint col) {
        float area = 0f;
        for (int i = 0; i < n; i++) { Vector2 a = p[i], b = p[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
        if (area >= 0f) { dl.AddConcavePolyFilled(p, n, col); return; }
        Vector2[] r = new Vector2[n];
        for (int i = 0; i < n; i++) r[i] = p[n - 1 - i];
        fixed (Vector2* q = r) dl.AddConcavePolyFilled(q, n, col);
    }

    /// <summary>A closed line through the points.</summary>
    public static void Outline(ImDrawListPtr dl, Vector2[] points, uint col, float thick) {
        fixed (Vector2* p = points) dl.AddPolyline(p, points.Length, col, thick, ImDrawFlags.Closed);
    }
}
