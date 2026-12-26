// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Road markers (TEST): marks painted onto the ground in the game picture.
 *
 * The field camera (found 2026-12-10, research FINDINGS "The field camera"): FFX.exe+0xD3FCD0 holds the world-to-camera
 * matrix (16 floats; a row vector [x y z 1] times it gives camera space), followed by the PS2 projection values, [21]
 * the y scale.  On the HD picture the lens is square: pixel = (W/2, H/2) + ky * H/448 * (X/Z, Y/Z).  World y points down.
 *
 * Drawn: a small dot at Tidus's centre and the Priest's stand strip, outlined in green, with his 15 u talk range (user, 2026-12-19:
 * rings under everyone, the stop marks and the trigger line were too cluttered and hid the X spot and the feet).  Marks are painted over the
 * picture, so a character standing on one does not hide it.  The green "where to stand" marks beside the Crusader were
 * taken out on 2026-12-26: runners would lean on them instead of finding their own visual cues.
 */
public sealed unsafe partial class DjoseHudModule {
    private const nint   CAMERA    = 0xD3FCD0;
    private const ushort PRIEST_ID = 0x206E;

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

    private static IEnumerable<Vector2> circle(Vector2 at, float r, int n = 40) {
        for (int i = 0; i < n; i++) {
            float a = 2f * MathF.PI * i / n;
            yield return at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
        }
    }

    private static void ring(ImDrawListPtr dl, in Cam c, Vector2 at, float y, float r, uint col, float thick, bool dashed = false) {
        if (ground_path(c, circle(at, r, dashed ? 60 : 40), y) is not Vector2[] p) return;
        if (!dashed) { fixed (Vector2* q = p) dl.AddPolyline(q, p.Length, col, thick, ImDrawFlags.Closed); return; }
        for (int i = 0; i < p.Length; i += 2) dl.AddLine(p[i], p[(i + 1) % p.Length], col, thick);
    }

    private static void draw_ground(ImDrawListPtr dl, Vector2 display, float k) {
        if (read_camera(display) is not Cam cam) return;

        // everyone we mark, with their height (the ground under them)
        Actor* actors = Globals.actors;
        int    count  = FhUtil.get_at<int>(Djose.ACTORS_COUNT);
        if (actors == null || count <= 0 || count > 512) return;
        List<(ushort id, Vector3 p)> who = [];
        for (int i = 0; i < count; i++) {
            Actor* a = actors + i;
            if ((a->chr_enabled & 0xFF) == 0) continue;
            ushort id = a->chr_id;
            if (id is Djose.TIDUS_ID or PRIEST_ID)
                who.Add((id, new Vector3(a->chr_pos_vec.X, a->chr_pos_vec.Y, a->chr_pos_vec.Z)));
        }
        if (who.Count == 0) return;

        // the Priest's stand strip (research pose_zones.py priest_band): in the route frame through him (bearing 55.6 deg,
        // along > 0 ahead, side > 0 south-east), side from 7.8 + 0.06 along to max(9.3 + 0.15 along, 9.2 + 0.31 along),
        // along -5..11, within his 15 u talk range
        foreach ((ushort id, Vector3 pp) in who) {
            if (id != PRIEST_ID) continue;
            Vector2 pr = new(pp.X, pp.Z);
            if (Vector2.Distance(pr, Djose.PRIEST) > 30f) continue;   // only the Priest at the end of the road
            float A = (float)(Djose.ROUTE_BEARING * Math.PI / 180.0), sa = MathF.Sin(A), ca = MathF.Cos(A);
            Vector2 W(float along, float side) => pr + new Vector2(along * sa + side * ca, along * ca - side * sa);
            List<Vector2> band = [];
            for (float a = -5f; a <= 11.001f; a += 0.5f) band.Add(W(a, 7.8f + 0.06f * a));
            for (float a = 11f; a >= -5.001f; a -= 0.5f)
                band.Add(W(a, MathF.Min(MathF.Max(9.3f + 0.15f * a, 9.2f + 0.31f * a), MathF.Sqrt(225f - a * a))));
            if (ground_path(cam, band, pp.Y) is Vector2[] bp) {
                fixed (Vector2* q = bp) dl.AddPolyline(q, bp.Length, 0xDD8AE04B, 2f, ImDrawFlags.Closed);   // outline only (user, 2026-12-26)
            }
            ring(dl, cam, pr, pp.Y, 15f, 0xAAC8E6F0, 1.5f, dashed: true);   // talk range
        }

        // Tidus: a small dot at his centre, on the ground (the HUD names the Crusader's stop, so no stop marks)
        foreach ((ushort id, Vector3 p) in who) {
            if (id != Djose.TIDUS_ID || project(cam, p) is not Vector2 t) continue;
            dl.AddCircleFilled(t, 3.5f * k, TIDUS);
            dl.AddCircle(t, 3.5f * k, INK, 0, 1.5f);
            break;
        }
    }
}
