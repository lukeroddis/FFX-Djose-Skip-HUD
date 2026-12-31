// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Drawing helpers for a top-down map: the road's outline, the characters on it, lines and waypoints.</summary>
internal static class MapPaint {
    private const uint RIM = 0xCC1A0D0B, WAYPOINT = 0xFF8AD9FF;

    /// <summary>A road from its outline: the first loop is the outer edge, the rest are holes in it.  Already in screen positions.</summary>
    /// <param name="edge">the outline's colour; null: none</param>
    public static void Road(ImDrawListPtr dl, IEnumerable<Vector2[]> loops, uint fill, uint hole, uint? edge = null) {
        uint col = fill;
        foreach (Vector2[] loop in loops) {
            Paint.FillPolygon(dl, loop, col);
            if (edge is uint e) Paint.Outline(dl, loop, e, 1.5f);
            col = hole;
        }
    }

    /// <summary>A character, from above.</summary>
    /// <param name="r">in pixels</param>
    public static void Character(ImDrawListPtr dl, Vector2 at, float r, uint col, uint rim = RIM, float edge = 1.5f) {
        dl.AddCircleFilled(at, r, col);
        dl.AddCircle(at, r, rim, 0, edge);
    }

    /// <summary>Where a character has been: a line through its places, broken where it is missing or jumps.</summary>
    /// <param name="jump">game units in one step: further than this is a jump</param>
    /// <param name="to_screen">a game position to the screen</param>
    public static void Trail(ImDrawListPtr dl, IEnumerable<Vector2?> places, uint col, Func<Vector2, Vector2> to_screen, float jump = 20f) {
        Vector2? last = null;
        foreach (Vector2? place in places) {
            if (last is Vector2 a && place is Vector2 b && Vector2.Distance(a, b) < jump) dl.AddLine(to_screen(a), to_screen(b), 0x88000000 | (col & 0xFFFFFF), 2f);
            last = place;
        }
    }

    public static void DashedLine(ImDrawListPtr dl, Vector2 a, Vector2 b, uint col, float k) {
        float length = Vector2.Distance(a, b);
        for (float d = 0; d < length; d += 10f * k)
            dl.AddLine(Vector2.Lerp(a, b, d / length), Vector2.Lerp(a, b, Math.Min(length, d + 6f * k) / length), col, 2f);
    }

    /// <summary>A hollow gold diamond with its name.</summary>
    /// <param name="r">the diamond's size</param>
    /// <param name="size">the text's</param>
    public static void Waypoint(ImDrawListPtr dl, Vector2 at, string name, float r, float size, float k, float alpha) {
        r *= k;
        Vector2 up = new(0, -r), right = new(r, 0);
        dl.AddQuadFilled(at + up, at + right, at - up, at - right, Col.Fade(0x991A0D0B, alpha));
        dl.AddQuad      (at + up, at + right, at - up, at - right, Col.Fade(WAYPOINT, alpha), 2f);
        Paint.Text(dl, at + new Vector2(r + 4f * k, -MathF.Ceiling((size + 2f) / 2f) * k), name, size * k, Col.Fade(WAYPOINT, alpha));
    }
}

/// <summary>A part of the map to zoom in on.</summary>
/// <param name="Centre">on the screen, on the map</param>
/// <param name="Size">its width on the map, in pixels</param>
/// <param name="Alpha">how faded in it is (0-1)</param>
/// <param name="AtTop">goes to the top, not next to the place it shows</param>
internal readonly record struct ZoomArea(Vector2 Centre, float Size, float Alpha, bool AtTop);

/// <summary>The zoom-in boxes left of a map: a white frame on the map round each area, joined to its box by two light lines.</summary>
internal static class ZoomBoxes {
    private const uint FRAME = 0xDDFFFFFF, JOIN = 0x70FFFFFF;

    /// <param name="map">the map's top left corner</param>
    /// <param name="height">the map's: the boxes stay between its ends</param>
    /// <param name="title">the title's bottom right corner: stay clear of it</param>
    /// <param name="left_end">where the left side's widgets end</param>
    /// <param name="draw_inside">draws one box: which area, its top left corner, its size</param>
    public static void Draw(ImDrawListPtr dl, Vector2 map, float height, float k, ZoomArea[] areas, Vector2 title, float left_end, Action<int, Vector2, float> draw_inside) {
        // small enough for two under each other (or three, should that ever happen)
        float gap = 8f * k, bottom = map.Y + height, most = Math.Max(2, areas.Length);
        float right = map.X - 16f * k, size = Math.Min(Math.Min(300f * k, right - left_end), (height - gap * (most - 1)) / most);
        // clear of the title, if they are wide enough to reach it
        float top = right - size < title.X ? title.Y : map.Y;
        size = Math.Min(size, (bottom - top - gap * (most - 1)) / most);
        float[] tops = LeftSide.Stack([.. areas.Select(a => a.AtTop ? top : a.Centre.Y)], size, gap, top, bottom);
        for (int i = 0; i < areas.Length; i++) {
            ZoomArea a = areas[i];
            float half = a.Size / 2f;
            Vector2 box = new(right - size, tops[i]);
            dl.AddRect(a.Centre - new Vector2(half), a.Centre + new Vector2(half), Col.Fade(FRAME, a.Alpha), 0, 1.5f);
            dl.AddLine(a.Centre + new Vector2(-half, -half), box + new Vector2(size, 0), Col.Fade(JOIN, a.Alpha), 1f);
            dl.AddLine(a.Centre + new Vector2(-half,  half), box + new Vector2(size), Col.Fade(JOIN, a.Alpha), 1f);
            draw_inside(i, box, size);
        }
    }
}
