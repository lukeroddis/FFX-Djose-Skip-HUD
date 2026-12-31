// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Draws the turbo and dialogue widget.</summary>
internal static class TurboWidget {
    /// <summary>At normal size.</summary>
    public static float Height(TurboRow[] rows) => rows.Length * 22.4f + 16f;

    /// <param name="at">its top left corner</param>
    /// <param name="k">size: 1 = normal</param>
    public static void Draw(ImDrawListPtr dl, Vector2 at, float k, TurboRow[] rows) {
        float t = 16f * k, row = t * 1.4f, w = LeftSide.WIDTH * k, y = at.Y + 8f * k;
        Paint.Panel(dl, at, new(w, Height(rows) * k), 14f * k);
        foreach (TurboRow r in rows) {
            Paint.Text(dl, new(at.X + 12f * k, y), r.Name, t, Col.WHITE);
            float x = at.X + 84f * k;
            foreach ((string s, uint col) in r.Cells) {
                Paint.Text(dl, new(x, y), s, t, col);
                x += r.Columns ? 78f * k : Paint.Measure(s, t).X + 18f * k;
            }
            if (r.Count is string of) Paint.Text(dl, new(at.X + w - 12f * k - Paint.Measure(of, t).X, y), of, t, Col.GREY);
            y += row;
        }
    }
}
