// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The road strip on the right, road running up and the Crusader's stops at the bottom, called the Djose Highroad Map in the settings. */
public sealed unsafe partial class DjoseHudModule {
    private const uint ROAD_FILL = 0xAA38231B, ROAD_EDGE = 0xCCFFD6C9, HOLE = 0xCC1A0D0B, TRIG_COL = 0xFFD97AFF;

    /// <param name="at">its top left corner</param>
    /// <param name="cls">the close-ups that are open now</param>
    /// <param name="clear">the title's bottom right corner, for the close-ups</param>
    /// <param name="left_end">where the left side's widgets end</param>
    private void draw_strip(ImDrawListPtr dl, Vector2 at, float height, float k, Positions[] trail, BarsState? bars, Closeup[] cls, Vector2 clear, float left_end) {
        const float PAD = 28f;
        float S = (height - 2f * PAD * k) / RoadData.LENGTH;            // px per game unit
        float w = 2f * RoadData.HALF_WIDTH * S;
        Vector2 P(Vector2 uv) => new(at.X + w / 2f + uv.X * S, at.Y + height - PAD * k - uv.Y * S);
        Vector2 G(Vector2 game) => P(RoadData.ToStrip(game));

        // a plain framed box, so the map reads as one rectangle and not the road's cut-off shape
        Paint.Panel(dl, at, new(w, height), 10f * k);
        dl.PushClipRect(at + new Vector2(2f, 2f), at + new Vector2(w - 2f, height - 2f), true);
        MapPaint.Road(dl, RoadData.ROAD.Select(loop => loop.Select(P).ToArray()), ROAD_FILL, HOLE, ROAD_EDGE);
        draw_marks(dl, P, k, 5f, 12f, 1f);
        // everyone, at true collision size but at least 6 px: only the chocobo is bigger
        void Dot(Vector2 c, float radius, uint col) => MapPaint.Character(dl, c, Math.Max(6f * k, radius * S), col);
        Dot(P(RoadData.PRIEST), 2.5f, Cast.PRIEST);
        if (trail.Length > 0) {
            Positions now = trail[^1];
            if (_settings.show_trails.get()) {
                MapPaint.Trail(dl, trail.Select(t => t.Chocobo), Cast.CHOCOBO, G);
                MapPaint.Trail(dl, trail.Select(t => t.Clasko), Cast.CLASKO, G);
                MapPaint.Trail(dl, trail.Select(t => t.Elma), Cast.ELMA, G);
            }
            Vector2 cr = G(now.Crusader);
            Dot(cr, 3f, Cast.CRUSADER);
            if (bars is BarsState bs && bs.Now - bs.TalkAt is long dt && dt >= 0 && dt < 10) {   // flash: the talk (lines up with the text box)
                float q = dt / 10f;
                dl.AddCircle(cr, (8f + 26f * q) * k, ((uint)(255 * (1 - q)) << 24) | 0xFFFFFF, 0, 3f);
            }
            if (now.Elma   is Vector2 el) Dot(G(el), 2.5f, Cast.ELMA);
            if (now.Clasko is Vector2 cl) Dot(G(cl), 3f, Cast.CLASKO);
            if (now.Chocobo  is Vector2 ch) Dot(G(ch), 11f, Cast.CHOCOBO);
            Dot(G(now.Tidus), 4f, Col.TIDUS);
        }
        dl.PopClipRect();

        if (trail.Length == 0) return;
        // W3 goes to the top, so it never covers the Priest while you get into position
        ZoomArea[] areas = [.. cls.Select(c => new ZoomArea(G(c.Centre), c.Span * S, c.Alpha, AtTop: c.Area == Area.W3))];
        ZoomBoxes.Draw(dl, at, height, k, areas, clear, left_end, (i, box, size) => draw_closeup(dl, box, size, k, cls[i], trail[^1]));
    }

    /// <summary>The road's marks: the chocobo trigger Tidus crosses (dashed pink), the cutscene line (white: carried over it is a
    /// success) and the script's waypoints (hollow gold diamonds).</summary>
    private static void draw_marks(ImDrawListPtr dl, Func<Vector2, Vector2> P, float k, float diamond, float size, float A) {
        MapPaint.DashedLine(dl, P(RoadData.TRIG[0]), P(RoadData.TRIG[1]), Col.Fade(TRIG_COL, A), k);
        dl.AddLine(P(RoadData.CUT[0]), P(RoadData.CUT[1]), Col.Fade(0xFFFFFFFF, A), 2.5f);
        foreach ((string name, Vector2 uv) in RoadData.WAYPOINTS) MapPaint.Waypoint(dl, P(uv), name, diamond, size, k, A);
    }
}
