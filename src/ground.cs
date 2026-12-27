// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Road markers: marks painted onto the ground in the game picture.
 *
 * The field camera: FFX.exe+0xD3FCD0 holds the world-to-camera matrix (16 floats; a row vector [x y z 1] times it gives
 * camera space), followed by the PS2 projection values, [21] the y scale.  On the HD picture the lens is square:
 * pixel = (W/2, H/2) + ky * H/448 * (X/Z, Y/Z).  World y points down.
 *
 * Kept few on purpose: a dot at Tidus's centre, and by the Priest his talk range and where to stand (stand_data.cs): green
 * whenever Tidus gets there, blue only with Elma's push, white only after she has passed.
 * Nothing shows where to stand by the Crusader, so that runners find their own visual cues for him.  Marks are painted
 * over the picture, so a character standing on one does not hide it.
 */
public sealed unsafe partial class DjoseHudModule {
    private const nint   CAMERA    = 0xD3FCD0;
    private const ushort PRIEST_ID = 0x206E;
    private const float  TALK_RANGE = (float)Djose.TALK_RANGE;
    private static readonly (Vector2[][] zone, uint col, string name)[] ZONES = [
        (StandData.ZONE_ELMA, Col.ELMA_PUSH, "with Elma's push"), (StandData.ZONE_AFTER, Col.WHITE, "after Elma"), (StandData.ANY, Col.GREEN, "any time")];

    private readonly struct Cam {
        public readonly float[] m; public readonly float f; public readonly Vector2 c;
        public Cam(float[] m, float f, Vector2 c) { this.m = m; this.f = f; this.c = c; }
    }

    private static Cam? read_camera(Vector2 display) {
        float[] m = new float[22];
        for (int i = 0; i < m.Length; i++) m[i] = FhUtil.get_at<float>(CAMERA + 4 * i);
        if (!(m[21] > 1f) || !float.IsFinite(m[0]) || !float.IsFinite(m[14])) return null;
        return new Cam(m, m[21] * display.Y / 448f, display / 2f);
    }

    private static Vector2? project(in Cam c, Vector3 p) {
        float[] m = c.m;
        float X = p.X * m[0] + p.Y * m[4] + p.Z * m[8]  + m[12];
        float Y = p.X * m[1] + p.Y * m[5] + p.Z * m[9]  + m[13];
        float Z = p.X * m[2] + p.Y * m[6] + p.Z * m[10] + m[14];
        return Z > 1f ? c.c + new Vector2(X, Y) * (c.f / Z) : null;
    }

    /// <summary>A path on the ground (game x, z at height y): drawn only where every point is in front of the camera.</summary>
    private static Vector2[]? ground_path(in Cam c, IEnumerable<Vector2> xz, float y) {
        List<Vector2> pts = [];
        foreach (Vector2 q in xz) {
            if (project(c, new(q.X, y, q.Y)) is not Vector2 s) return null;
            pts.Add(s);
        }
        return pts.ToArray();
    }

    /// <summary>A dashed ring on the ground.</summary>
    private static void ring(ImDrawListPtr dl, in Cam c, Vector2 at, float y, float r, uint col, float thick) {
        const int N = 60;
        IEnumerable<Vector2> circle = Enumerable.Range(0, N).Select(i => 2f * MathF.PI * i / N).Select(a => at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r);
        if (ground_path(c, circle, y) is not Vector2[] p) return;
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
                if (path(loop) is Vector2[] p) fixed (Vector2* q = p) {
                    fill_poly(dl, q, p.Length, Col.Fade(col, 0.25f * A));
                    dl.AddPolyline(q, p.Length, Col.Fade(col, 0.85f * A), 1.5f, ImDrawFlags.Closed);
                }
    }

    private static void draw_ground(ImDrawListPtr dl, Vector2 display, float k) {
        if (read_camera(display) is not Cam cam) return;
        Vector2? tidus = null;
        foreach (nint ptr in actors()) {
            Actor* a = (Actor*)ptr;
            Vector2 at = ground_pos(a); float y = a->chr_pos_vec.Y;
            if (a->chr_id == Djose.TIDUS_ID) tidus ??= project(cam, new(at.X, y, at.Y));
            else if (a->chr_id == PRIEST_ID && Vector2.Distance(at, Djose.PRIEST) <= 30f) {   // only the Priest at the end of the road
                draw_stands(dl, loop => ground_path(cam, loop.Select(s => at + Djose.FromStand(s)), y), 1f);
                ring(dl, cam, at, y, TALK_RANGE, 0xAAC8E6F0, 1.5f);
            }
        }
        if (tidus is Vector2 t) {   // last, over the Priest's marks
            dl.AddCircleFilled(t, 3.5f * k, Col.TIDUS);
            dl.AddCircle(t, 3.5f * k, Col.INK, 0, 1.5f);
        }
    }
}
