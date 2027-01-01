// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>Draws the Encounter Widget: a bar that fills as Tidus runs, over the parts where an encounter is safe, possible or likely,
/// and under it the race from the trigger to the Priest, with the moments an encounter ruins it in red.</summary>
internal static class EncounterWidget {
    /// <summary>At normal size.</summary>
    public const float HEIGHT = 120f;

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
        race(dl, at + new Vector2(pad, 84f * k), size.X, k, view.Race);
    }

    private static void race(ImDrawListPtr dl, Vector2 at, float w, float k, RaceStrip race) {
        float h = 9f * k, t = 12f * k;
        dl.AddRectFilled(at, at + new Vector2(w, h), Col.Fade(Col.WHITE, 0.12f));
        if (race.Now is float now) dl.AddRectFilled(at, at + new Vector2(w * now, h), Col.Fade(Col.WHITE, 0.3f));
        foreach ((float from, float to, string label) in race.Dangers) {
            float a = w * from, b = Math.Max(w * to, a + 3f * k), lw = Paint.Measure(label, t).X;   // W2 is only 2 frames: wide enough to see
            dl.AddRectFilled(at + new Vector2(a, 0f), at + new Vector2(b, h), Col.Fade(Col.RED, 0.75f));
            Paint.Text(dl, at + new Vector2(Math.Max(0f, (a + b - lw) / 2f), h + 3f * k), label, t, Col.GREY);
        }
        Paint.Text(dl, at + new Vector2(w - Paint.Measure("Priest", t).X, h + 3f * k), "Priest", t, Col.GREY);
        foreach ((float x, bool bad) in race.Came) {   // each encounter: a tick through the strip, red if it hit a danger
            Vector2 c = at + new Vector2(w * x, 0f);
            dl.AddRectFilled(c - new Vector2(1.5f * k, 4f * k), c + new Vector2(1.5f * k, h + 3f * k), bad ? Col.RED : Col.WHITE);
        }
    }
}
