// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Road markers: marks painted onto the ground in the game picture.
 *
 * Kept few on purpose: a dot at Tidus's centre, and by the Priest his talk range and where to stand (stand_data.cs): green
 * whenever Tidus gets there, blue only with Elma's push, white only after she has passed.
 * The Priest's marks come up when Tidus gets as near as W3.
 * Nothing shows where to stand by the Crusader, so that runners find their own visual cues for him.  Marks are painted
 * over the picture, so a character standing on one does not hide it.
 */
public sealed unsafe partial class DjoseHudModule {
    private static readonly (Vector2[][] zone, uint col, string name)[] ZONES = [
        (StandData.ZONE_ELMA, Cast.ELMA_PUSH, "with Elma's push"), (StandData.ZONE_AFTER, Col.WHITE, "after Elma"), (StandData.ANY, Col.GREEN, "any time")];

    /// <summary>A dashed ring on the ground.</summary>
    private static void ring(ImDrawListPtr dl, Camera cam, Vector2 at, float y, float r, uint col, float thick) {
        const int N = 60;
        IEnumerable<Vector2> circle = Enumerable.Range(0, N).Select(i => 2f * MathF.PI * i / N).Select(a => at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r);
        if (cam.ProjectPath(circle, y) is not Vector2[] p) return;
        for (int i = 0; i < N; i += 2) dl.AddLine(p[i], p[(i + 1) % N], col, thick);
    }

    /// <summary>
    ///     Where to stand by the Priest, on the ground or in the close-up: three zones that never change, as there is no
    ///     time to react if they did.
    /// </summary>
    /// <param name="path">(along, right) from the Priest to the screen; null if it cannot be drawn</param>
    private static void draw_stands(ImDrawListPtr dl, Func<Vector2[], Vector2[]?> path, float A) {
        foreach ((Vector2[][] zone, uint col, _) in ZONES)
            foreach (Vector2[] loop in zone)
                if (path(loop) is Vector2[] p) {
                    Paint.FillPolygon(dl, p, Col.Fade(col, 0.25f * A));
                    Paint.Outline(dl, p, Col.Fade(col, 0.85f * A), 1.5f);
                }
    }

    private static void draw_ground(ImDrawListPtr dl, Vector2 display, float k) {
        if (GameReader.FieldCamera(display) is not Camera cam) return;
        Actor* tidus = null, priest = null;
        foreach (nint ptr in GameReader.Actors()) {
            Actor* a = (Actor*)ptr;
            if (a->chr_id == Characters.TIDUS && tidus == null) tidus = a;
            else if (a->chr_id == Characters.PRIEST && Vector2.Distance(GameReader.GroundPos(a), Highroad.PRIEST) <= 30f) priest = a;   // only the one at the end of the road
        }
        if (tidus == null) return;
        if (priest != null && PriestAreas.MarkersAlpha(GameReader.GroundPos(tidus)) is float A and > 0f) {
            Vector2 at = GameReader.GroundPos(priest); float y = priest->chr_pos_vec.Y;
            draw_stands(dl, loop => cam.ProjectPath(loop.Select(s => at + PriestAreas.FromStand(s)), y), A);
            ring(dl, cam, at, y, PriestAreas.TALK_RANGE, Col.Fade(0xAAC8E6F0, A), 1.5f);
        }
        Vector2 feet = GameReader.GroundPos(tidus);
        if (cam.Project(new(feet.X, tidus->chr_pos_vec.Y, feet.Y)) is Vector2 t) {   // last, over the Priest's marks
            dl.AddCircleFilled(t, 3.5f * k, Col.TIDUS);
            dl.AddCircle(t, 3.5f * k, Col.INK, 0, 1.5f);
        }
    }
}
