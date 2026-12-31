// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The Zoom-In View's boxes.  Where they go: shared/draw/map.cs; when they are open: djose/widgets/closeups.cs. */
public sealed unsafe partial class DjoseHudModule {
    /// <summary>One close-up box: the road at true size round the area, with everyone at true size.</summary>
    private static void draw_closeup(ImDrawListPtr dl, Vector2 at, float size, float k, Closeup c, Positions cur) {
        float   s  = size / c.Span;                              // px per game unit
        Vector2 cu = RoadData.ToStrip(c.Centre), mid = at + new Vector2(size / 2f, size / 2f);
        Vector2 P(Vector2 uv) => new(mid.X + (uv.X - cu.X) * s, mid.Y - (uv.Y - cu.Y) * s);
        Vector2 G(Vector2 game) => P(RoadData.ToStrip(game));
        float A = c.Alpha;

        Paint.Panel(dl, at, new(size, size), 14f * k, A);
        dl.PushClipRect(at + new Vector2(2f, 2f), at + new Vector2(size - 2f, size - 2f), true);
        MapPaint.Road(dl, RoadData.ROAD.Select(loop => loop.Select(P).ToArray()), Col.Fade(0xAA634A3D, A), Col.Fade(0xCC1A0D0B, A));
        if (c.Area == Area.Tidus) draw_stands(dl, loop => [.. loop.Select(q => G(Highroad.PRIEST + PriestAreas.FromStand(q)))], A);
        draw_marks(dl, P, k, 8f, 13f, A);
        // true-size bodies (each character's collision size; a contact is the sum of two), at least 3 px
        void Body(Vector2? p, float rad, uint col) {
            if (p is Vector2 q) MapPaint.Character(dl, G(q), Math.Max(3f, rad * s), Col.Fade(0xCC000000 | (col & 0xFFFFFF), A), Col.Fade(Col.INK, A), 2f);
        }
        Body(cur.Crusader, 3f, Cast.CRUSADER);
        {   // which way the Crusader faces
            Vector2 cc = G(cur.Crusader), dir = RoadData.ToStripDir(new(MathF.Cos(cur.CrusaderFacing), MathF.Sin(cur.CrusaderFacing)));
            float r = Math.Max(3f, 3f * s) + 6f;
            dl.AddLine(cc, cc + new Vector2(dir.X, -dir.Y) * r, Col.Fade(0xFFFFFFFF, A), 2f);
        }
        Body(Highroad.PRIEST, 2.5f, Cast.PRIEST);
        Body(cur.Elma, 2.5f, Cast.ELMA); Body(cur.Clasko, 3f, Cast.CLASKO); Body(cur.Chocobo, 11f, Cast.CHOCOBO); Body(cur.Tidus, 4f, Col.TIDUS);
        dl.PopClipRect();
        Paint.Text(dl, at + new Vector2(10f * k, 6f * k), c.Title, 14f * k, Col.Fade(0xCCFFFFFF, A));
        if (c.Area == Area.Tidus)   // the key to the zones, bottom left
            for (int i = 0; i < ZONES.Length; i++) {
                Vector2 row = at + new Vector2(10f * k, size - (24f + 17f * i) * k);
                dl.AddRectFilled(row + new Vector2(0f, 2f * k), row + new Vector2(10f * k, 12f * k), Col.Fade(ZONES[i].col, 0.85f * A), 2f);
                Paint.Text(dl, row + new Vector2(15f * k, 0f), ZONES[i].name, 13f * k, Col.Fade(0xCCFFFFFF, A));
            }
    }
}
