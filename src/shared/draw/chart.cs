// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Draws the session chart.</summary>
internal static class ChartWidget {
    /// <summary>At normal size.</summary>
    public static float Height(ChartView view) => Math.Max(176f, 54f + view.Slices.Length * 20.25f);

    /// <param name="at">its top left corner</param>
    /// <param name="k">size: 1 = normal</param>
    public static void Draw(ImDrawListPtr dl, Vector2 at, float k, ChartView view) {
        float r = 62f * k, t = 15f * k, row = t * 1.35f;
        float w = LeftSide.WIDTH * k, h = Height(view) * k;
        Paint.Panel(dl, at, new(w, h), 14f * k);
        Paint.Text(dl, at + new Vector2(12f * k, 8f * k), view.Head, 16f * k, view.HeadCol);
        Vector2 c = at + new Vector2(14f * k + r, 40f * k + r);
        if (view.Slices.Length == 0) { dl.AddCircle(c, r, Col.EDGE, 0, 2f); return; }
        // each slice drawn in quarter-circle pieces, so each piece is convex; they overlap a little, or the joins show
        foreach (Slice s in view.Slices) {
            for (float s0 = s.From; s0 < s.To - 1e-4f; s0 += MathF.PI / 2f) {
                dl.PathLineTo(c); dl.PathArcTo(c, r, Math.Max(s.From, s0 - 0.03f), Math.Min(s.To, s0 + MathF.PI / 2f), 16); dl.PathFillConvex(s.Col);
            }
            if (view.Slices.Length > 1) dl.AddLine(c, c + new Vector2(MathF.Cos(s.From), MathF.Sin(s.From)) * r, Col.INK, 2f);
        }
        dl.AddCircle(c, r, 0xCC1A0D0B, 0, 2f);
        float lx = at.X + 2f * r + 30f * k, ly = at.Y + 40f * k;
        foreach (Slice s in view.Slices) {
            dl.AddRectFilled(new(lx, ly + 3f * k), new(lx + 11f * k, ly + 14f * k), s.Col, 2f);
            Paint.Text(dl, new(lx + 17f * k, ly), s.Label, t, Col.WHITE);
            ly += row;
        }
    }
}
