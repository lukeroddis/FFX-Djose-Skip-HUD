// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The road strip on the right, road running up and the Crusader's stops at the bottom, and its close-ups. */
public sealed unsafe partial class DjoseHudModule {
    private const uint ROAD_FILL = 0xAA38231B, ROAD_EDGE = 0xCCFFD6C9, HOLE = 0xCC1A0D0B, TRIG_COL = 0xFFD97AFF,
                       GOLD = 0xFF8AD9FF;

    private void draw_strip(ImDrawListPtr dl, Vector2 at, float height, float k, Snap[] snaps, BarsState? bars, Closeup[] cls, Vector2 clear, float left_end) {
        const float PAD = 28f;
        float S = (height - 2f * PAD * k) / RoadData.LENGTH;            // px per game unit
        float w = 2f * RoadData.HALF_WIDTH * S;
        Vector2 P(Vector2 uv) => new(at.X + w / 2f + uv.X * S, at.Y + height - PAD * k - uv.Y * S);
        Vector2 G(Vector2 game) => P(RoadData.ToStrip(game));

        // a plain framed box, so the map reads as one rectangle and not the road's cut-off shape
        panel(dl, at, new(w, height), 10f * k);
        dl.PushClipRect(at + new Vector2(2f, 2f), at + new Vector2(w - 2f, height - 2f), true);
        // the road (outer edge, then the holes in it), filled and outlined
        for (int i = 0; i < RoadData.ROAD.Length; i++) {
            Vector2[] pts = [.. RoadData.ROAD[i].Select(P)];
            fixed (Vector2* p = pts) {
                fill_poly(dl, p, pts.Length, i == 0 ? ROAD_FILL : HOLE);
                dl.AddPolyline(p, pts.Length, ROAD_EDGE, 1.5f, ImDrawFlags.Closed);
            }
        }
        draw_marks(dl, P, k, 5f, 12f, 1f);
        // everyone, at true collision size but at least 6 px: only the chocobo is bigger
        void Dot(Vector2 c, float rad, uint col) {
            float r = Math.Max(6f * k, rad * S);
            dl.AddCircleFilled(c, r, col);
            dl.AddCircle(c, r, 0xCC1A0D0B, 0, 1.5f);
        }
        Dot(P(RoadData.PRIEST), 2.5f, Col.PRIEST);
        if (snaps.Length > 0) {
            Snap now = snaps[^1];
            if (_settings.show_trails.get())
                foreach ((Func<Snap, Vector2?> get, uint col) in new (Func<Snap, Vector2?>, uint)[] {
                             (s => s.choco, Col.CHOCO), (s => s.clasko, Col.CLASKO),
                             (s => s.elma, Col.ELMA) }) {
                    for (int i = 1; i < snaps.Length; i++)
                        if (get(snaps[i - 1]) is Vector2 a && get(snaps[i]) is Vector2 b && Vector2.Distance(a, b) < 20f)
                            dl.AddLine(G(a), G(b), 0x88000000 | (col & 0xFFFFFF), 2f);
                }
            Vector2 cr = G(now.crus);
            Dot(cr, 3f, Col.CRUS);
            if (bars is BarsState bs && bs.Now - bs.Talk is long dt && dt >= 0 && dt < 10) {   // flash: the talk (lines up with the text box)
                float q = dt / 10f;
                dl.AddCircle(cr, (8f + 26f * q) * k, ((uint)(255 * (1 - q)) << 24) | 0xFFFFFF, 0, 3f);
            }
            if (now.elma   is Vector2 el) Dot(G(el), 2.5f, Col.ELMA);
            if (now.clasko is Vector2 cl) Dot(G(cl), 3f, Col.CLASKO);
            if (now.choco  is Vector2 ch) Dot(G(ch), 11f, Col.CHOCO);
            Dot(G(now.tid), 4f, Col.TIDUS);
        }
        dl.PopClipRect();

        // the close-ups: a white box on the strip round the area, and the close-up left of the strip at the same height
        // (clear of the strip's ends), joined by two light lines
        if (snaps.Length == 0) return;
        Snap cur = snaps[^1];
        // small enough for two under each other (or three, should that ever happen)
        float gap = 8f * k, bottom = at.Y + height, most = Math.Max(2, cls.Length);
        float left = at.X - 16f * k, size = Math.Min(Math.Min(300f * k, left - left_end), (height - gap * (most - 1)) / most);
        // clear of the title, if they are wide enough to reach it
        float top = left - size < clear.X ? clear.Y : at.Y;
        size = Math.Min(size, (bottom - top - gap * (most - 1)) / most);
        // W3 goes to the top, so it never covers the Priest while you get into position
        float[] tops = LeftSide.Stack([.. cls.Select(c => c.Area == Area.W3 ? top : G(c.Centre).Y)], size, gap, top, bottom);
        for (int i = 0; i < cls.Length; i++) {
            Closeup c = cls[i];
            Vector2 sc = G(c.Centre); float half = c.Span * S / 2f;
            Vector2 box0 = new(left - size, tops[i]), box1 = box0 + new Vector2(size, size);
            dl.AddRect(sc - new Vector2(half, half), sc + new Vector2(half, half), Col.Fade(0xDDFFFFFF, c.Alpha), 0, 1.5f);
            dl.AddLine(sc + new Vector2(-half, -half), new(box1.X, box0.Y), Col.Fade(0x70FFFFFF, c.Alpha), 1f);
            dl.AddLine(sc + new Vector2(-half,  half), box1, Col.Fade(0x70FFFFFF, c.Alpha), 1f);
            draw_closeup(dl, box0, size, k, c, cur);
        }
    }

    /// <summary>One close-up box: the road at true size round the area, with everyone at true size.</summary>
    private static void draw_closeup(ImDrawListPtr dl, Vector2 at, float size, float k, Closeup c, Snap cur) {
        float   s  = size / c.Span;                              // px per game unit
        Vector2 cu = RoadData.ToStrip(c.Centre), mid = at + new Vector2(size / 2f, size / 2f);
        Vector2 P(Vector2 uv) => new(mid.X + (uv.X - cu.X) * s, mid.Y - (uv.Y - cu.Y) * s);
        Vector2 G(Vector2 game) => P(RoadData.ToStrip(game));
        float A = c.Alpha;

        panel(dl, at, new(size, size), 14f * k, A);
        dl.PushClipRect(at + new Vector2(2f, 2f), at + new Vector2(size - 2f, size - 2f), true);
        for (int i = 0; i < RoadData.ROAD.Length; i++) {
            Vector2[] pts = [.. RoadData.ROAD[i].Select(P)];
            fixed (Vector2* p = pts) fill_poly(dl, p, pts.Length, Col.Fade(i == 0 ? 0xAA634A3D : 0xCC1A0D0B, A));
        }
        if (c.Area == Area.Tidus) draw_stands(dl, loop => [.. loop.Select(q => G(Djose.PRIEST + Djose.FromStand(q)))], A);
        draw_marks(dl, P, k, 8f, 13f, A);
        // true-size bodies (each character's collision size; a contact is the sum of two), at least 3 px
        void Body(Vector2? p, float rad, uint col) {
            if (p is not Vector2 q) return;
            float r = Math.Max(3f, rad * s);
            dl.AddCircleFilled(G(q), r, Col.Fade(0xCC000000 | (col & 0xFFFFFF), A));
            dl.AddCircle(G(q), r, Col.Fade(0xFF1A0D0B, A), 0, 2f);
        }
        Body(cur.crus, 3f, Col.CRUS);
        {   // which way the Crusader faces
            Vector2 cc = G(cur.crus), dir = RoadData.ToStripDir(new(MathF.Cos(cur.crot), MathF.Sin(cur.crot)));
            float r = Math.Max(3f, 3f * s) + 6f;
            dl.AddLine(cc, cc + new Vector2(dir.X, -dir.Y) * r, Col.Fade(0xFFFFFFFF, A), 2f);
        }
        Body(Djose.PRIEST, 2.5f, Col.PRIEST);
        Body(cur.elma, 2.5f, Col.ELMA); Body(cur.clasko, 3f, Col.CLASKO); Body(cur.choco, 11f, Col.CHOCO); Body(cur.tid, 4f, Col.TIDUS);
        dl.PopClipRect();
        text(dl, at + new Vector2(10f * k, 6f * k), c.Title, 14f * k, Col.Fade(0xCCFFFFFF, A));
        if (c.Area == Area.Tidus)   // the key to the zones, bottom left
            for (int i = 0; i < ZONES.Length; i++) {
                Vector2 row = at + new Vector2(10f * k, size - (24f + 17f * i) * k);
                dl.AddRectFilled(row + new Vector2(0f, 2f * k), row + new Vector2(10f * k, 12f * k), Col.Fade(ZONES[i].col, 0.85f * A), 2f);
                text(dl, row + new Vector2(15f * k, 0f), ZONES[i].name, 13f * k, Col.Fade(0xCCFFFFFF, A));
            }
    }

    /// <summary>The road's marks: the chocobo trigger Tidus crosses (dashed pink), the cutscene line (white: carried over it is a
    /// success) and the script's waypoints (hollow gold diamonds).</summary>
    private static void draw_marks(ImDrawListPtr dl, Func<Vector2, Vector2> P, float k, float diamond, float size, float A) {
        Vector2 t0 = P(RoadData.TRIG[0]), t1 = P(RoadData.TRIG[1]);
        float tl = Vector2.Distance(t0, t1);
        for (float d = 0; d < tl; d += 10f * k)
            dl.AddLine(Vector2.Lerp(t0, t1, d / tl), Vector2.Lerp(t0, t1, Math.Min(tl, d + 6f * k) / tl), Col.Fade(TRIG_COL, A), 2f);
        dl.AddLine(P(RoadData.CUT[0]), P(RoadData.CUT[1]), Col.Fade(0xFFFFFFFF, A), 2.5f);
        foreach ((string name, Vector2 uv) in RoadData.WAYPOINTS) {
            Vector2 c = P(uv); float r = diamond * k;
            dl.AddQuadFilled(c - new Vector2(0, r), c + new Vector2(r, 0), c + new Vector2(0, r), c - new Vector2(r, 0), Col.Fade(0x991A0D0B, A));
            dl.AddQuad      (c - new Vector2(0, r), c + new Vector2(r, 0), c + new Vector2(0, r), c - new Vector2(r, 0), Col.Fade(GOLD, A), 2f);
            text(dl, c + new Vector2(r + 4f * k, -MathF.Ceiling((size + 2f) / 2f) * k), name, size * k, Col.Fade(GOLD, A));
        }
    }

    /// <summary>
    ///     Fills a polygon of any shape.  ImGui needs the points clockwise on screen: the other way round it fills across
    ///     the hollows, outside the outline.
    /// </summary>
    private static void fill_poly(ImDrawListPtr dl, Vector2* p, int n, uint col) {
        float area = 0f;
        for (int i = 0; i < n; i++) { Vector2 a = p[i], b = p[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
        if (area >= 0f) { dl.AddConcavePolyFilled(p, n, col); return; }
        Vector2[] r = new Vector2[n];
        for (int i = 0; i < n; i++) r[i] = p[n - 1 - i];
        fixed (Vector2* q = r) dl.AddConcavePolyFilled(q, n, col);
    }
}
