// SPDX-License-Identifier: MIT

namespace DjoseHud;

internal enum EvKind { Info, Talk, Trigger, Hold, Good, Bad, Warn }

/// <summary>What the frame bars need, from the last talk: everything in game steps, null while not known yet.</summary>
internal readonly record struct BarsState(long Talk, long Now, long? Start, long? Run, long? Hold, long? Script, int Stay,
                                          string Spot, string? Result, bool ResultGood, bool Unknown, bool Still);

/* Per-frame attempt events, ported from live_logger.Events: talks with the "if final" hint, Talk, trigger + Run,
 * release + Hold, soft resets, battles, the speed-up, the pincer gap, W3, the Priest stand, and success / fail with
 * the logger's fail reasons.  Not ported: the session tallies and the results.csv row.
 *
 * Times are in game steps: the frame counter plus any extra step the game ran on a count it did not advance
 * (the logger's "two steps on one frame", seen here directly as a second main-loop pass with movement). */
internal sealed class Detector {
    private sealed class Frame {
        public long    step;
        public Vector2 tid, crus;
        public float   crot;
        public double  cs, clat;
        public int     prio;
    }

    private sealed class Attempt {
        public long    trig, trig_field, t2t;
        public long?   start, rel, n;
        public string  spot = "?";
        public bool    battle, enc_prayer, speedup, speedup_before;
        public int?    battle_rel;
        public int     still;
        public long?   stance;
        public Vector2? near_tid;   // Tidus's last spot within 200 u of the Priest (before a reset teleports him)
        public int[]?  pred;
        public long?   resumed;
        // the pincer: field frames when Clasko and the chocobo crossed the line through the Priest
        public readonly Dictionary<ushort, long>   cross = [];
        public readonly Dictionary<ushort, double> side  = [];
        public int?    gap;
        // W3: distances from W3 last frame; who has passed it
        public readonly Dictionary<ushort, double> w3d    = [];
        public readonly HashSet<ushort>            passed = [];
        public string? w3;
        public bool    w3_battle;
        // the Priest stand
        public readonly List<(long ff, double dx, double dz)> hist = [];
        public double? bear, dist;
    }

    private readonly Action<long, string, EvKind> _emit;   // (frame, text for the log, colour)

    public int Number { get; private set; } = 1;
    /// <summary>The last talk's step, and frames from it to Tidus's first move (null: not yet).</summary>
    public long?   TalkStep  => _talk_step;
    public long?   FirstMove => _first_move;

    private Frame?   _prev;
    private double?  _gap_cs;      // his last road position before a gap (map change, load): to still see a reset
    private double?  _heading;
    private long?    _talk_step, _first_move, _trig_step;
    private double?  _talk_s, _max_cs;
    private int      _stay;
    private Attempt? _att;
    private bool     _recorded;
    private long     _shift_total;
    private string?  _speedup_pre;
    private int[]?   _pred;

    // battles
    private bool  _in_battle, _resume_pending;
    private long? _pre_battle_step, _back_step;

    public Detector(Action<long, string, EvKind> emit) { _emit = emit; }

    static string Brief(string? t) => t == null ? "not logged" : t.Split(" (")[0];

    // ---- the frame bars (from the last talk until the next talk or reset) ----
    private long?   _bar_run, _bar_hold, _bar_script;
    private string  _bar_spot = "";
    private string? _bar_result;
    private bool    _bar_good;

    // Talk on the bars, as the OBS overlay works it out live (overlay_template.html, parts()): the text has closed when
    // the game reads the talk button again (its field is 0 while the text is up) or when Tidus moves.  Checked on 278
    // logged finals: the first press is within 1 frame of the logged Talk in 274.  Once he crosses the trigger, Talk is
    // his first move, as in the log.  No sign by +45: Talk is unknown (shown dim at 45).
    // In the game that guess is not used: the Crusader's script says when the text closes (dialogue.cs), and until then
    // Talk just keeps growing.  The guess took a turbo press before the text box opened for the close ("Talk 15",
    // user, 2026-12-26).  It stays for old logs (tools/replay) and in case the script cannot be read.
    /// <summary>The text's closing frame comes from the script (TextClosed), not from the guess.</summary>
    public bool ExactText { get; set; }
    private long? _bar_text;   // Talk from the script: frames from the talk to the first frame Tidus can move
    public void TextClosed(long talk_step, long talk) { if (talk_step == _talk_step) _bar_text = talk; }

    // How many stops he walked on between two talks: none, one, two or more.  Only when the next talk came straight after
    // his prayer (180-195 frames later in the logs), so letting him walk on purpose does not count.
    private const int NEXT_TALK = 200;
    private readonly int[] _steps = new int[3];
    public int[] Steps => [.. _steps];
    public void ResetSteps() => Array.Clear(_steps);

    private Vector2 _talk_pos;
    private long?   _bar_sig, _bar_move;

    public BarsState? Bars {
        get {
            if (_talk_step is not long t) return null;
            long now = _last_step - t;
            long? start = null; bool unknown = false;
            if (_bar_run != null) start = _first_move;
            else if (ExactText) { if (_bar_text is long x) start = _bar_move is long mx && mx <= x + 3 ? mx : x; }
            else if (_bar_sig is long sig && sig <= 70) start = _bar_move is long mv && mv <= sig + 3 ? mv : sig;
            else if (_bar_move is long mv2 && mv2 <= 70) start = mv2;
            else if (now > 45) { start = 45; unknown = true; }
            // off to the trigger, not just shuffling (a nudge to the next stop leaves the Run segment empty)
            bool running = !unknown && _bar_move is long m && start is long st && m <= st + 3 && now - m <= 40;
            return new(t, _last_step, start, _bar_run, _bar_hold, _bar_script, _stay, _bar_spot, _bar_result, _bar_good,
                       unknown, _bar_run == null && !running);
        }
    }

    private long    _last_step;   // the last frame seen, kept across gaps (a reset after a load still needs it)
    private Vector2 _last_tid;
    private long Now => _last_step;

    public void Update(long step, Vector2 tid, Vector2 crus, float crot, int prio, Vector2? choco = null, Vector2? lead = null, int btn = 0) {
        (double cs, double clat) = Djose.Road(crus);
        if (_att != null && Vector2.Distance(tid, Djose.PRIEST) < 200) _att.near_tid = tid;
        Frame  cur = new() { step = step, tid = tid, crus = crus, crot = crot, cs = cs, clat = clat, prio = prio };
        Frame? p   = _prev;

        if (p == null && _gap_cs is double gcs && cs < gcs - 50 && cs <= -500) p = new() { step = step, cs = gcs, tid = tid, crus = crus };
        _gap_cs = null;

        // Soft reset: the Crusader jumps back to his start.
        if (p != null && cs < p.cs - 50) {
            if (cs > -500) {   // transient during a soft reset (he shows up mid-road for a frame): wait for the real one
                p.cs = cs; p.step = step; return;
            }
            Finish("reset");
            _last_step = step; _last_tid = tid;
            Number++;
            _emit(step, $"--- attempt {Number} ---", EvKind.Info);
            _recorded = false; _max_cs = null; _att = null;
            _bar_result = null;
            _heading = null; _talk_step = null; _talk_s = null; _trig_step = null; _first_move = null; _speedup_pre = null; _pred = null;
            _prev = cur;
            return;
        }
        if (p != null && p.step == step && _prev == null) p = null;   // only borrowed for the reset check
        _prev = cur; _last_step = step; _last_tid = tid;

        // After a battle: wait until the field moves again; none of the battle counts.
        if (_resume_pending) {
            if (p == null) { _back_step = step; return; }
            bool stirred = Vector2.Distance(tid, p.tid) > 0.05f || Math.Abs(cs - p.cs) > 0.05;
            long since   = step - (_back_step ?? step);
            if ((!stirred || since < 5) && since < 300) return;
            if (_pre_battle_step is long pb) Shift(step - pb - 1);
            if (_att != null) _att.still = 0;
            _resume_pending = false;
            if (_att != null) { _att.battle = true; _att.resumed = step; }
        }
        if (p == null) return;

        if (_att == null && Math.Abs(cs) < 150) _max_cs = _max_cs is double m ? Math.Max(m, cs) : cs;

        bool moved = Math.Abs(cs - p.cs) > 0.5;

        // Release: he walks on near the X-spot after the trigger.
        if (moved && _trig_step is long ts && cs > -15 && cs < 15) {
            long   n    = step - ts;
            string spot = _talk_s is double s ? Djose.SpotName(s) : "?";
            string known = Djose.Result(spot, (int)n) ?? "not logged yet";
            if (_att != null && _att.enc_prayer) known = "released early - the encounter cut his prayer short";
            else if (_att != null && _att.battle) known += " (battle in between: count approximate)";
            string tail = "";
            if (Djose.SUCCESS_N.TryGetValue(spot, out int tg)) {
                long spin = _talk_step is long tk ? step - tk - Djose.PRAY - _stay : 0;
                string dv = n == tg ? "" : $", {Math.Abs(n - tg)} too {(n > tg ? "long" : "short")}";
                tail = $" (target {tg}{dv}; Spin {spin}, Stay {_stay})";
            }
            _emit(step, $"HOLD {n}{tail}: {known}", known.StartsWith("SUCCESS") ? EvKind.Good : EvKind.Bad);
            if (_att != null) { _att.n = n; _att.rel = step; }
            _bar_hold = n; _bar_script = _talk_step is long tk2 ? step - tk2 : null;
            _trig_step = null;
        }
        if (moved) _heading = crot;

        // Talk: his talk script runs (priority 7) and he starts turning from his walking heading.
        if (prio == 7 && _heading is double hd0 && Math.Abs(p.crot - hd0) < 0.003 && Math.Abs(crot - hd0) > 0.003 && Math.Abs(cs) < 30) {
            int? k_mv = _talk_s is double ls ? (int)Math.Round((cs - ls) / Djose.GRID_STEP) : null;
            double hd  = Djose.Mod(90 - hd0 * 180 / Math.PI, 360);
            double off = Djose.Mod(hd - Djose.Bearing(tid.X - crus.X, tid.Y - crus.Y) + 540, 360) - 180;
            float  d   = Vector2.Distance(tid, crus);
            string again = k_mv == 0 ? " (again)" : k_mv > 1 ? $" ({k_mv} points!)" : "";
            _emit(p.step, $"talk on {Djose.SpotName(cs)}{again}  (you {d:F1} u, {Math.Abs(off):F0} deg {(off > 0 ? "left" : "right")})", EvKind.Talk);
            _stay = k_mv == 0 ? 1 : 0;
            if (k_mv is int st && _talk_step is long pt && p.step - pt <= NEXT_TALK) _steps[Math.Clamp(st, 0, 2)]++;
            _talk_step = p.step; _talk_s = cs; _first_move = null; _speedup_pre = null;
            string sp = Djose.SpotName(cs);
            // the predicted script, used only for the outcome at the trigger (the "if final" line is gone: no time to read it)
            _pred = Djose.RUN.ContainsKey(sp) ? Djose.PredictScript(sp, Djose.Road(tid).across - clat, off, k_mv == 0).sc : null;
            _bar_spot = sp; _bar_run = _bar_hold = _bar_script = null; _bar_result = null;
            _bar_sig = _bar_move = _bar_text = null; _talk_pos = tid;
        }

        // For the bars: the first talk-button read and the first move, from 15 frames after the talk.
        if (_talk_step is long tb && _att == null && step - tb >= 15) {
            if (_bar_sig == null && btn != 0) _bar_sig = step - tb;
            if (_bar_move == null && (!ExactText || _bar_text != null) && Vector2.Distance(tid, _talk_pos) > 0.3f) _bar_move = step - tb;
        }

        // Talk count: frames from the talk until Tidus first moves.
        if (_talk_step is long t0 && _first_move == null && _att == null && Vector2.Distance(tid, p.tid) > 0.3f)
            _first_move = step - t0;

        // Trigger crossing.
        if (Djose.TrigSide(p.tid) < 0 && Djose.TrigSide(tid) >= 0 && _talk_step is long t1 && _att == null) {
            _trig_step = step;
            _att = new() { trig = step, trig_field = step - _shift_total, t2t = step - t1,
                           spot = _talk_s is double s2 ? Djose.SpotName(s2) : "?", start = _first_move, pred = _pred };
            if (_speedup_pre != null) { _att.speedup = true; _att.speedup_before = true; }
            string txt = "TRIGGER";
            if (_first_move is long fm) { txt += $"  Talk {fm}, Run {step - t1 - fm}"; _bar_run = step - t1 - fm; }
            if (Djose.Run(_att.spot) is int run && _first_move is long fm2 && step - t1 - fm2 != run)
                txt += $" (usual Run from {_att.spot}: {run})";
            if (_pred != null && Djose.SUCCESS_N.TryGetValue(_att.spot, out int tgt)) {
                long t2t = step - t1;
                if (_pred.Length == 1)
                    txt += $"  ->  Hold {_pred[0] - t2t} (target {tgt}, if Spin {_pred[0] - Djose.PRAY - _stay}): {Brief(Djose.Result(_att.spot, (int)(_pred[0] - t2t)))}";
                else {
                    var ok = _pred.Where(sc => Brief(Djose.Result(_att.spot, (int)(sc - t2t))) == "SUCCESS").Select(sc => sc - Djose.PRAY - _stay).ToArray();
                    txt += ok.Length > 0 ? $"  ->  works if his Spin is {string.Join("/", ok)}" : $"  ->  no Spin gives Hold {tgt}";
                }
            }
            if (_att.speedup) txt += "  [speed-up on: counts not valid]";
            _emit(step, txt, EvKind.Trigger);
        }

        // Outcome.
        if (_att != null) {
            long field = step - _shift_total;
            Vector2 dp = tid - Djose.PRIEST;
            Track(step, field, dp, choco, lead);
            if (_att == null) return;
            if (Djose.SegmentsCross(p.tid, tid, Djose.CUT_TRIG[0], Djose.CUT_TRIG[1])) {
                if (field - _att.trig_field <= Djose.CUT_LATEST) Outcome(step, "SUCCESS - carried over the cutscene trigger", true);
                else Fail(step, tid);
            }
            else if (dp.X + dp.Y > 0 && dp.Length() > 120) { /* being carried: wait for the trigger crossing */ }
            else if ((_att.stance is long st && step - st > Djose.HELD_FAIL) || step - _att.trig > Djose.FAIL_AFTER) Fail(step, tid);
            else {
                // arrival: Tidus's first stop (STILL_FRAMES) within 30 u of the Priest
                bool near = dp.Length() < 30, still = Vector2.Distance(tid, p.tid) < 0.15f;
                _att.still = near && still ? _att.still + 1 : 0;
                if (_att.still == Djose.STILL_FRAMES && _att.stance == null) {
                    _att.stance = step;
                    _emit(step, $"at the Priest ({step - Djose.STILL_FRAMES - _att.trig} frames after the trigger)", EvKind.Info);
                }
            }
        }
    }

    /// <summary>After the trigger: the pincer gap, W3 and the Priest stand, as live_logger.Events.update.</summary>
    private void Track(long step, long ff, Vector2 dp, Vector2? choco, Vector2? lead) {
        Attempt a = _att!;
        (ushort id, Vector2? pos)[] two = [(Djose.CHOCO, choco), (Djose.LEAD, lead)];

        // The pincer: frames between Clasko and the chocobo passing the Priest (crossing the line through him across the road).
        foreach ((ushort id, Vector2? pos) in two) {
            if (pos is not Vector2 q || a.cross.ContainsKey(id)) continue;
            double v = q.X - Djose.PRIEST.X + q.Y - Djose.PRIEST.Y;
            if (a.side.GetValueOrDefault(id, 0) < 0 && v >= 0) a.cross[id] = ff;
            a.side[id] = v;
            if (a.cross.ContainsKey(Djose.CHOCO) && a.cross.ContainsKey(Djose.LEAD) && a.gap == null) {
                int g = (int)(a.cross[Djose.CHOCO] - a.cross[Djose.LEAD]);
                a.gap = g;
                string gv = Djose.GapVerdict(g)!;
                _emit(step, $"pincer: {gv.Replace("pincer ", "")} (gap {g})", gv == "pincer timed right" ? EvKind.Good : EvKind.Bad);
            }
        }

        // W3: when Clasko passes it, how far behind is the chocobo?
        double? choco_prev = a.w3d.TryGetValue(Djose.CHOCO, out double cp) ? cp : null;
        foreach ((ushort id, Vector2? pos) in two) {
            if (pos is not Vector2 q || a.w3 != null) continue;
            double d3 = Vector2.Distance(q, Djose.W3);
            if (a.w3d.TryGetValue(id, out double old3) && old3 < 12 && d3 > old3 && !a.passed.Contains(id)) {
                a.passed.Add(id);
                if (id == Djose.CHOCO && !a.passed.Contains(Djose.LEAD)) a.w3 = "chocobo first";
                else if (id == Djose.LEAD && choco_prev is double c) a.w3 = Math.Round(c, 1).ToString(CultureInfo.InvariantCulture);
                if (a.w3 != null) {
                    if (step - (a.resumed ?? -999) < 30) a.w3_battle = true;   // field only just came back from a battle
                    string wv = Djose.W3Verdict(a.w3)!;
                    if (a.w3_battle) wv += " - but a battle ended just before W3, so this may be off";
                    _emit(step, "W3: " + (a.w3 == "chocobo first" ? "chocobo first" : $"chocobo {a.w3} u behind") + $" -> {wv}",
                          wv.StartsWith("right") ? EvKind.Good : wv.StartsWith("borderline") ? EvKind.Warn : EvKind.Bad);
                }
            }
            a.w3d[id] = d3;
        }

        // The Priest stand: where Tidus was when Clasko and the chocobo caught him.
        a.hist.Add((ff, dp.X, dp.Y));
        if (a.hist.Count > 12) a.hist.RemoveAt(0);
        if (a.cross.TryGetValue(Djose.LEAD, out long lead_ff) && a.bear == null) {
            var h   = a.hist;
            var old = h.LastOrDefault(q => q.ff <= lead_ff - Djose.SPOT_FRAMES_BEFORE, h[0]);
            static double Along((long ff, double dx, double dz) q) =>
                Djose.BandCoords(Djose.Bearing(q.dx, q.dz), Math.Sqrt(q.dx * q.dx + q.dz * q.dz)).along;
            // follow a late walk-in up to the frame before the carry pushes him along the route
            foreach (var q in h.Where(q => q.ff > old.ff).ToList()) {
                if (Along(q) - Along(old) > 0.4) break;
                old = q;
            }
            double b    = Djose.Bearing(old.dx, old.dz);
            double dist = Math.Sqrt(old.dx * old.dx + old.dz * old.dz);
            a.bear = Math.Round(b, 1); a.dist = Math.Round(dist, 1);
            string verdict = a.cross.TryGetValue(Djose.CHOCO, out long cf) && cf <= lead_ff
                ? "n/a - the chocobo got there first and shoved Tidus"
                : Djose.SpotProblem(b, dist) ?? "good";
            string vs = verdict.Split(" - ")[0];
            _emit(step, $"Priest spot: {vs.ToLowerInvariant()}" + (vs.Contains('(') ? "" : $" ({dist:F1} u)"),
                  verdict == "good" ? EvKind.Good : verdict.StartsWith("on the edge") ? EvKind.Warn : EvKind.Bad);
        }
    }

    private void Shift(long k) {
        _shift_total += k;
        if (_talk_step != null) _talk_step += k;
        if (_trig_step != null) _trig_step += k;
        if (_att != null) _att.trig += k;
    }

    private void Outcome(long step, string text, bool good) {
        Attempt? a = _att; _att = null; _recorded = true;
        if (a != null && a.speedup) text += a.speedup_before ? " [speed-up on: Talk, Run and Hold not valid]" : " [speed-up on: Hold not valid]";
        // for the bars: "SUCCESS", or "FAIL: " and the reason up to its first bracket or semicolon
        string brief = text.Split(" - ")[0];
        int open = text.IndexOf(" (");
        if (text.StartsWith("FAIL") && open >= 0) brief = "FAIL: " + text[(open + 2)..].Split(" (")[0].Split(";")[0].TrimEnd(')');
        if (a != null && a.speedup) brief += " [speed-up]";
        _bar_result = brief; _bar_good = good;
        _emit(step, "RESULT: " + text, good ? EvKind.Good : EvKind.Bad);
    }

    private void Fail(long step, Vector2 tid) {
        Attempt a = _att!;
        if (a.near_tid is Vector2 nt && Vector2.Distance(tid, Djose.PRIEST) > 200) tid = nt;
        float d = Vector2.Distance(tid, Djose.PRIEST);
        // Reason, most trusted first (live_logger._fail): an encounter in his prayer, the release count, W3, the pincer
        // gap, the Priest stand, then where Tidus is held.
        string why;
        string  known = (a.n is long n ? Djose.Result(a.spot, (int)n) : null) ?? "";
        string? prob  = a.bear is double bb ? Djose.SpotProblem(bb, a.dist ?? 10) : null;
        bool    off   = prob != null && (a.gap ?? 0) > 0;
        string? gv    = Djose.GapVerdict(a.gap);
        string? w3v   = Djose.W3Verdict(a.w3);
        string  tg    = Djose.SUCCESS_N.TryGetValue(a.spot, out int t) ? t.ToString() : "?";
        if (a.enc_prayer)
            why = "encounter during his prayer released him early -> chocobo too fast";
        else if (a.battle_rel is int br && known.StartsWith("SUCCESS"))
            why = $"chocobo too fast - a battle started {br} frames after his release, which shifts the race (Hold {a.n} from {a.spot} is otherwise right"
                + (a.gap is int g0 ? $"; pincer gap {g0}" : "") + ")";
        else if (known.Contains("too fast") || known.Contains("lined up behind")) {
            why = $"{known} - Hold {a.n} from {a.spot} (target {tg})";
            if (gv != null && gv.Contains("too fast") && !known.Contains(gv) && !known.Contains("lined up behind"))
                why += $" (pincer gap {a.gap} said {gv}: they went round the Priest the other way)";
        }
        else if (w3v != null && w3v.Contains("too fast") && !a.w3_battle)
            why = $"{w3v} - " + (a.w3 == "chocobo first" ? "the chocobo reached W3 first" : $"the chocobo was {a.w3} u behind Clasko at W3");
        else if (gv != null && gv.Contains("too fast"))
            why = $"{gv} - chocobo passed the Priest {a.gap} frames after Clasko";
        else if (gv == "pincer timed right" && off)
            why = prob!.Contains("AWAY")
                ? $"stood too far out from the route {prob.Split(" - ")[0][12..]}: the chocobo pushed you away from Clasko; the pincer itself was timed right"
                : $"slipped between Clasko and the chocobo? {prob.Split(" - ")[0].ToLowerInvariant()} (stand {Djose.BAND_TEXT}); the pincer itself was timed right";
        else if (off)
            why = $"out of position at the Priest? ({prob!.Split(" - ")[0].ToLowerInvariant()}; stand {Djose.BAND_TEXT})";
        else if (gv == "pincer timed right" && known.StartsWith("SUCCESS"))
            why = $"lost at the Priest: Hold {a.n} and pincer gap {a.gap} were right, but Tidus was pushed out of the pincer (ended {d:F0} u away)";
        else
            why = (d > 26 ? "Clasko too fast?" : "chocobo too fast?") + " judged from where Tidus is held";
        if (a.battle) why += "; a battle came after the trigger";
        Outcome(step, $"FAIL - stuck {d:F0} u from the Priest ({why})", false);
    }

    /// <summary>Close the current attempt (reset or HUD unloaded).</summary>
    public void Finish(string why) {
        if (_att != null) {
            if (_att.enc_prayer || (_att.stance is long st && Now - st > 30)) Fail(Now, _att.near_tid ?? _last_tid);
            else {
                // a reset after the release usually means the Hold already showed the attempt was lost: say what it said
                string? said = _att.n is long n ? Djose.Result(_att.spot, (int)n) : null;
                Outcome(Now, $"no result ({why} before the pincer"
                    + (said != null ? $"; Hold {_att.n} from {_att.spot} said {said.Split(" (")[0]}" : "") + ")", false);
            }
        }
        else if (_talk_s is double s && !_recorded) {
            string sp   = Djose.SpotName(s);
            bool   over = _max_cs is double m && m > Djose.GRID0 + 2 * Djose.GRID_STEP - 0.4;
            _emit(Now, over ? $"RESULT: overstep - he reached X+1 ({why}; last talk on {sp})"
                            : $"RESULT: no trigger ({why}; last talk on {sp})", EvKind.Bad);
            _recorded = true;
        }
    }

    public void GameSpeed(int value) {
        if (value == 0) return;
        string word = value switch { 1 => "x2", 2 => "x4", _ => $"mode {value}" };
        if (_att != null && _att.rel == null && !_att.speedup) {
            _att.speedup = true;
            _emit(Now, $"game speed {word}: this attempt's Hold count is not valid", EvKind.Warn);
        }
        else if (_talk_step != null && _att == null && _speedup_pre == null) {
            _speedup_pre = $"game speed {word} after the talk";
        }
    }

    /// <summary>Called when the battle-state byte changes (0 = field).</summary>
    public void Battle(int state, int formation) {
        if (state != 0 && !_in_battle) {
            _in_battle = true;
            Frame? p = _prev;
            _pre_battle_step = p?.step;
            string where;
            EvKind kind = EvKind.Warn;
            if (_att != null && p != null) {
                where = $"{p.step - _att.trig} frames after the trigger";
                long? since_rel = _att.n is long n ? p.step - _att.trig - n : null;
                if (since_rel is long sr && sr >= 0 && sr <= 12) {
                    _att.battle_rel = (int)sr;
                    where += $", only {sr} after his release - LIKELY RUINED"; kind = EvKind.Bad;
                }
                if (_trig_step != null) {
                    _att.enc_prayer = true;
                    where += " - DURING HIS PRAYER: SKIP RUINED"; kind = EvKind.Bad;
                }
            }
            else if (_talk_step is long tk && p != null) {
                long k = p.step - tk;
                if (p.prio == 7 && k < 193) { where = $"{k} frames into his talk/prayer - SKIP LIKELY RUINED"; kind = EvKind.Bad; }
                else where = $"Crusader free (last talk {k} frames ago)";
            }
            else where = "before the first talk";
            _emit(Now, $"ENCOUNTER (formation {formation}): {where}", kind);
        }
        else if (state == 0 && _in_battle) {
            _in_battle = false;
            _resume_pending = true;
            _prev = null;   // positions and frames jump across a battle: don't read it as a reset or a move
        }
    }

    /// <summary>The Crusader or Tidus is not there (another map, a load): forget the last frame.</summary>
    public void Lost() {
        if (_prev != null) _gap_cs = _prev.cs;
        _prev = null;
    }
}
