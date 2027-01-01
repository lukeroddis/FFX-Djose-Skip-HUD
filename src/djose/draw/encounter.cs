// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>Draws the Encounter Widget: a bar that fills as Tidus runs, over the parts where an encounter is safe, possible or likely.</summary>
internal static class EncounterWidget {
    /// <summary>At normal size.</summary>
    public const float HEIGHT = 88f;

    /// <param name="at">its top left corner</param>
    /// <param name="k">size: 1 = normal</param>
    public static void Draw(ImDrawListPtr dl, Vector2 at, float k, EncounterView view) {
        float w = LeftSide.WIDTH * k, t = 16f * k, pad = 12f * k;
        Paint.Panel(dl, at, new(w, HEIGHT * k), 14f * k);
        Paint.Text(dl, at + new Vector2(pad, 8f * k), view.Head, t, Col.WHITE);
        Paint.Text(dl, new(at.X + w - pad - Paint.Measure(view.Word, t).X, at.Y + 8f * k), view.Word, t, view.Col);

        Vector2 bar = at + new Vector2(pad, 34f * k), size = new(w - 2f * pad, 16f * k);
        float from = 0f;
        foreach ((float to, uint col) in EncounterView.ZONES) {
            dl.AddRectFilled(bar + new Vector2(size.X * from, 0f), bar + new Vector2(size.X * to, size.Y), Col.Fade(col, 0.22f));
            from = to;
        }
        dl.AddRectFilled(bar, bar + new Vector2(size.X * view.Fill, size.Y), Col.Fade(view.Col, 0.9f));
        dl.AddRect(bar, bar + size, Col.EDGE, 0f, 1f);

        float x = at.X + pad;
        foreach ((string s, uint col) in view.Cells) {
            Paint.Text(dl, new(x, at.Y + 58f * k), s, t, col);
            x += Paint.Measure(s, t).X + 18f * k;
        }
    }
}
