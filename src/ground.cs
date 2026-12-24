// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Road markers (TEST): marks painted onto the ground in the game picture.
 *
 * The field camera (found 2026-12-10, research FINDINGS "The field camera"): FFX.exe+0xD3FCD0 holds the world-to-camera
 * matrix (16 floats; a row vector [x y z 1] times it gives camera space), followed by the PS2 projection values, [21]
 * the y scale.  On the HD picture the lens is square: pixel = (W/2, H/2) + ky * H/448 * (X/Z, Y/Z).  World y points down.
 *
 * Drawn: a small dot at Tidus's centre and the Priest's green stand strip with his 15 u talk range (user, 2026-12-19:
 * rings under everyone, the stop marks and the trigger line were too cluttered and hid the X spot and the feet).  Marks are painted over the
 * picture, so a character standing on one does not hide it.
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

    private static void draw_ground(ImDrawListPtr dl, Vector2 display, float k, Aim? aim, Snap? now) {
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
                fixed (Vector2* q = bp) {
                    fill_poly(dl, q, bp.Length, 0x338AE04B);    // green, faint: the ground must stay visible
                    dl.AddPolyline(q, bp.Length, 0xDD8AE04B, 1.5f, ImDrawFlags.Closed);
                }
            }
            ring(dl, cam, pr, pp.Y, 15f, 0xAAC8E6F0, 1.5f, dashed: true);   // talk range
        }

        // the angle off his heading and the Spin it gives, with where to stand (drawn under Tidus's dot)
        if (aim is Aim am && now is Snap sn)
            foreach ((ushort id, Vector3 p) in who)
                if (id == Djose.TIDUS_ID) { draw_aim(dl, cam, k, am, sn, p.Y); break; }

        // Tidus: a small dot at his centre, on the ground (the HUD names the Crusader's stop, so no stop marks)
        foreach ((ushort id, Vector3 p) in who) {
            if (id != Djose.TIDUS_ID || project(cam, p) is not Vector2 t) continue;
            dl.AddCircleFilled(t, 3.5f * k, TIDUS);
            dl.AddCircle(t, 3.5f * k, INK, 0, 1.5f);
            break;
        }
    }

    // ---- the angle and the Spin (research sim/spin_map.py) ----
    // Spin = his angle off his walking heading / 6 deg, rounded down, 1 to 15; Hold = Pray 181 + Spin + Stay - Talk - Run.
    // Run is 26, except from X at about 9 deg or more to his left, 25.  His walking heading at X-2..X+1: compass 25.09.
    private const float SPIN_HEAD = 25.09f, RUN_SPLIT = 9f;
    private static readonly Dictionary<string, (int a, int b)> TALKS = new() { ["jp"] = (26, 27), ["ch"] = (23, 24), ["en"] = (28, 29) };

    private static int spin_of(float a) => Math.Min(15, Math.Max(1, (int)MathF.Floor(MathF.Abs(a) / 6f)));
    private static int run_of(string spot, float a) => spot == "X" && a >= RUN_SPLIT ? 25 : 26;

    /// <summary>The angles (left of his heading, deg) where a final talk with this Talk gives the target Hold.</summary>
    private static List<(float lo, float hi)> stand_windows(string spot, int talk, int stay) {
        List<(float, float)> w = [];
        int target = Djose.SUCCESS_N[spot];
        float amin = spot == "X-1" ? -18f : -24f, amax = 72f;
        float? lo = null;
        for (float a = amin; a <= amax + 0.001f; a += 0.25f) {
            bool ok = Djose.PRAY + spin_of(a) + stay - talk - run_of(spot, a) == target;
            if (ok && lo == null) lo = a;
            if (!ok && lo is float l) { w.Add((l, a)); lo = null; }
        }
        if (lo is float l2) w.Add((l2, amax));
        return w;
    }

    /// <summary>A point on the ground: r u from him, a deg to the left of his heading.</summary>
    private static Vector2 at_angle(Vector2 crus, float a, float r) {
        float b = (SPIN_HEAD - a) * MathF.PI / 180f;
        return crus + new Vector2(MathF.Sin(b), MathF.Cos(b)) * r;
    }

    private static void sector(ImDrawListPtr dl, in Cam cam, Vector2 crus, float y, float a0, float a1, float r0, float r1, uint fill, uint edge) {
        List<Vector2> pts = [];
        int n = Math.Max(2, (int)MathF.Ceiling((a1 - a0) / 1.5f));
        for (int i = 0; i <= n; i++) pts.Add(at_angle(crus, a0 + (a1 - a0) * i / n, r1));
        for (int i = n; i >= 0; i--) pts.Add(at_angle(crus, a0 + (a1 - a0) * i / n, r0));
        if (ground_path(cam, pts, y) is not Vector2[] p) return;
        fixed (Vector2* q = p) {
            if (fill != 0) fill_poly(dl, q, p.Length, fill);
            dl.AddPolyline(q, p.Length, edge, 1.5f, ImDrawFlags.Closed);
        }
    }

    // ---- where to stand (research FINDINGS "X decoded"): his step onto the next stop shoves a hugging Tidus straight out
    // from that stop to the 7.0 u contact distance, so the angle he has there is set by where he stood before the step
    // (checked on 418 logged single steps: 417 exact).  So the mark for "final talk when he arrives on the next stop" can
    // be drawn before the step, on the contact ring round where he stands now. ----
    private const float CONTACT = 7.0f;
    private static readonly (string name, Vector2 at)[] STOPS = [   // research sim/map_plot.py STOPS
        ("X-3", new(-97.927f, -35.256f)), ("X-2", new(-97.333f, -33.661f)), ("X-1", new(-96.611f, -32.120f)),
        ("X",   new(-95.889f, -30.578f)),
    ];

    private static float angle_from(Vector2 c, Vector2 p) =>
        (float)(Djose.Mod(SPIN_HEAD - Djose.Bearing(p.X - c.X, p.Y - c.Y) + 540, 360) - 180);

    private static bool final_ok(string spot, float a, int talk, int stay) =>
        Djose.PRAY + spin_of(a) + stay - talk - run_of(spot, a) == Djose.SUCCESS_N[spot];

    /// <summary>Standing at p now (he on stop i), does stepping on to stop f and talking on arrival give the target?</summary>
    private static bool arrival_ok(Vector2 crus, int i, int f, Vector2 p, int talk) {
        for (int j = i + 1; j <= f; j++) {
            Vector2 c = crus + STOPS[j].at - STOPS[i].at;
            Vector2 v = p - c;
            if (v.Length() < CONTACT) p = c + Vector2.Normalize(v) * CONTACT;   // shoved straight out
        }
        Vector2 cf = crus + STOPS[f].at - STOPS[i].at;
        return final_ok(STOPS[f].name, angle_from(cf, p), talk, 0);
    }

    /// <summary>The green mark: the angles round him (on the contact ring) where test holds, as filled arcs, and a label.</summary>
    private static void mark(ImDrawListPtr dl, in Cam cam, float k, Vector2 crus, float y, Func<Vector2, int, bool> ok, int t1, int t2, string label) {
        Cam c = cam;
        float? lo = null; int lo_talk = 0;
        Vector2 label_at = default; bool any = false;
        void Close(float hi) {
            if (lo is not float l) return;
            sector(dl, c, crus, y, l, hi, CONTACT - 0.3f, CONTACT + 0.7f, lo_talk == 1 ? 0x668AE04Bu : 0x2A8AE04Bu, 0xDD8AE04B);
            if (!any) { label_at = at_angle(crus, (l + hi) / 2f, CONTACT + 1.6f); any = true; }
            lo = null;
        }
        for (float a = 0f; a <= 90.001f; a += 0.25f) {   // his left only: the stands the logs cover (the run to the trigger differs on his right)
            Vector2 p = at_angle(crus, a, CONTACT);
            int talk = ok(p, t1) ? 1 : ok(p, t2) ? 2 : 0;
            if (talk != lo_talk || talk == 0) { Close(a); }
            if (talk != 0 && lo == null) { lo = a; lo_talk = talk; }
        }
        Close(90f);
        if (any && project(cam, new(label_at.X, y, label_at.Y)) is Vector2 lp) {
            Vector2 sz = measure(label, 13f * k);
            text(dl, lp - sz / 2f, label, 13f * k, GREEN, true);
        }
    }

    private static void draw_aim(ImDrawListPtr dl, in Cam cam, float k, Aim am, Snap sn, float y) {
        // only while he stands still on a stop from X-3 to X before the trigger, with Tidus near him
        int i = Array.FindIndex(STOPS, s => s.name == am.spot);
        if (am.running || !am.still || i < 0) return;
        Vector2 crus = sn.crus;
        if (Vector2.Distance(sn.tid, crus) > 25f) return;
        (int t1, int t2) = TALKS.TryGetValue(Djose.Lang ?? "jp", out var tt) ? tt : TALKS["jp"];
        int ix1 = 2, ix = 3;

        // stay: talk to him again on this stop (X-1 or X) so he stays; he does not move, so no shove
        if (i >= ix1)
            mark(dl, cam, k, crus, y, (p, t) => final_ok(am.spot, angle_from(crus, p), t, 1), t1, t2, $"stay on {am.spot}");
        // set up for the next good stop: from X-3/X-2 the final on X-1, from X-1 the final on X
        int f = i < ix1 ? ix1 : i == ix1 ? ix : -1;
        if (f > 0)
            mark(dl, cam, k, crus, y, (p, t) => arrival_ok(crus, i, f, p, t), t1, t2, $"for {STOPS[f].name}");
    }
}
