// SPDX-License-Identifier: MIT

namespace DjoseHud;

internal enum EvKind { Info, Talk, Trigger, Hold, Good, Bad, Warn }

/// <summary>What the frame bars need, from the last talk: everything in game steps, null while not known yet.</summary>
internal readonly record struct BarsState(long Talk, long Now, long? Start, long? Run, long? Hold, long? Script, int Stay,
                                          string Spot, string? Result, bool ResultGood, bool Unknown, bool Still, int Pauses = 0);

/* Follows the attempt frame by frame: talks, Talk, the trigger and Run, his release and Hold, soft resets, battles,
 * the pincer, W3, where Tidus stands at the Priest, and the result with its reason.  No game access here:
 * tools/replay runs it on recorded sessions and tests/ on made-up ones.
 *
 * Times are in game steps: the frame counter, plus any extra step the game ran on a count it did not advance. */
internal sealed class Detector {
    private sealed class Frame {
        public long    step;
        public Vector2 tid, crus;
        public float   crot;
        public double  cs, clat;
        public int     prio;
    }

    private sealed class Attempt {
        public long    trig, trig_field;
        public long?   rel, n;   // n: his Hold as the race feels it, a frame less for each pause
        public string  spot = "?";
        public bool    battle, enc_prayer;
        public int?    battle_rel;
        public int     battles;       // so far: each one puts everyone back a frame, which the count does not show
        public string? corner;        // the corner they were in when one came
        public int     still;
        public long?   stance;
        public Vector2? near_tid;   // Tidus's last spot within 200 u of the Priest (before a reset teleports him)
        public long?   resumed;
        // the pincer: field frames when Clasko and the chocobo crossed the line through the Priest
        public readonly Dictionary<ushort, long>   cross = [];
        public readonly Dictionary<ushort, double> side  = [];
        public int?    gap;
        // W3: distances from W3 last frame; who has passed it
        public readonly Dictionary<ushort, double> w3d    = [];
        public readonly HashSet<ushort>            passed = [];
        public bool    w3_done, w3_choco_first, w3_battle;
        public double  w3_behind;   // the chocobo's distance behind Clasko, unless it was there first
        // the Priest stand
        public readonly List<(long ff, double dx, double dz)> hist = [];
        public Vector2? stand;        // (along, right) from the Priest, once Clasko is there
        public bool     before_elma;  // he was standing there before Elma pushed him
        public Vector2? caught_from;  // the same for Clasko and the chocobo
        public Vector2? pushed_from;  // where he stood when she first pushed him, unless he has moved by himself since
        public int      quiet;        // frames in a row he has stood still
    }

    private readonly Action<long, string, EvKind> _emit;   // (frame, text for the log, colour)

    public int Number { get; private set; } = 1;
    /// <summary>The last talk's step.</summary>
    public long?   TalkStep => _talk_step;

    private Frame?   _prev;
    private double?  _gap_cs;      // his last road position before a gap (map change, load): to still see a reset
    private double?  _heading;
    private long?    _talk_step, _first_move, _trig_step;
    private double?  _talk_s;
    private int      _stay;
    private Attempt? _att;
    private bool     _recorded;
    private long     _shift_total;

    // battles
    private bool  _in_battle, _resume_pending;
    private long? _pre_battle_step, _back_step;

    /// <summary>An attempt's result, for the session chart (not raised for resets that say nothing).</summary>
    public Action<Kind>? Result;

    public Detector(Action<long, string, EvKind> emit) { _emit = emit; }

    // A talk is one line, written when its text closes and the length is known; anything else that happens first (a
    // reset, a battle) writes it out as it stands.
    private (long f, string t)? _talk_line;
    private void Say(long step, string text, EvKind kind) { FlushTalk(null); _emit(step, text, kind); }
    private void FlushTalk(string? text) {
        if (_talk_line is not (long f, string t)) return;
        _talk_line = null;
        _emit(f, text == null ? t : $"{t}, {text}", EvKind.Talk);
    }

    /// <summary>"on X-1", or "near X-8" away from his usual stops.</summary>
    private static string On(string spot) => spot.StartsWith("near") ? spot : $"on {spot}";

    // The number goes up only when the attempt before it had a talk, so loading the save is not attempt 1.
    private int _announced;
    private void Announce(long step) {
        if (_announced == Number) return;
        _announced = Number;
        Say(step, $"--- attempt {Number} ---", EvKind.Info);
    }

    // ---- the frame bars (from the last talk until the next talk or reset) ----
    private long?   _bar_run, _bar_hold, _bar_script;
    private int     _hold_pauses;   // pauses during this Hold
    private string  _bar_spot = "";
    private string? _bar_result;
    private bool    _bar_good;

    // Talk on the bars.  In the game the Crusader's script says when the text closes (dialogue.cs); until then Talk just
    // keeps growing.  Without the script (old recordings, or it could not be read) it is a guess: the text has closed when
    // the game reads the talk button again, or when Tidus moves; no sign of either by +45 and Talk is unknown.
    /// <summary>The text's closing frame comes from the script (TextClosed), not from the guess.</summary>
    public bool ExactText { get; set; }
    private long? _bar_text;   // Talk from the script: frames from the talk to the first frame Tidus can move
    public void TextClosed(int lines, long talk_step, long talk) {
        if (talk_step != _talk_step) return;
        _bar_text = talk;
        FlushTalk(talk > TalkMeter.MAX_TALK ? $"text closed after {talk} frames" : $"{lines}-line text, Talk {talk}");
    }

    // How many stops he walked on between two talks: none, one, two or more.  Only when the next talk came straight after
    // his prayer (180-195 frames later in the logs), so letting him walk on purpose does not count.
    private const int NEXT_TALK = 200;
    private readonly int[] _steps = new int[3];
    public int[] Steps => [.. _steps];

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
                       unknown, _bar_run == null && !running, _hold_pauses);
        }
    }

    private long    _last_step;   // the last frame seen, kept across gaps (a reset after a load still needs it)
    private Vector2 _last_tid;
    private long Now => _last_step;

    public void Update(long step, Vector2 tid, Vector2 crus, float crot, int prio, Vector2? choco = null, Vector2? lead = null, int btn = 0, Vector2? elma = null) {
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
            if (_talk_s != null) Number++;
            Announce(step);
            _recorded = false; _att = null;
            _bar_result = null;
            _heading = null; _talk_step = null; _talk_s = null; _trig_step = null; _first_move = null;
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

        bool moved = Math.Abs(cs - p.cs) > 0.5;
        if (moved) { Release(cur); _heading = crot; }
        Talk(p, cur);
        FirstMoves(p, cur, btn);
        Trigger(p, cur);
        Overstep(cur);
        Track(p, cur, choco, lead, elma);
    }

    /// <summary>
    ///     The game was paused (not the triangle or Escape menu).  In the frame a pause starts nobody walks, but his prayer and turn
    ///     still go on, so the race runs as if the Hold were a frame shorter, for each pause.  (Seen 2026-12-30 in six attempts: 133
    ///     from X with one pause raced exactly like 132, 136 from X-1 with four like 132.)  After the release it changed nothing.
    /// </summary>
    public void Paused() { if (_trig_step != null) _hold_pauses++; }

    /// <summary>His release: he walks on near the X-spot after the trigger.</summary>
    private void Release(Frame cur) {
        if (_trig_step is not long ts || cur.cs is <= -15 or >= 15) return;
        long   n    = cur.step - ts - _hold_pauses;
        string pauses = _hold_pauses > 0 ? $", Pause {_hold_pauses}" : "";
        string spot = _talk_s is double s ? Djose.SpotName(s) : "?";
        bool   cut  = _att != null && _att.enc_prayer, right = Djose.Result(spot, n)?.Kind == Kind.Success;
        long?  script = _talk_step is long tk ? cur.step - tk : null;   // from the talk: Pray + Spin + Stay
        string txt  = cut ? $"Hold {n}: cut short by the encounter" : $"Hold {n}: {HoldText(spot, n)}";
        // a Spin under 1 cannot be: a battle upset the count, so leave it out
        if (!cut && script - Djose.PRAY - _stay is long spin and >= 1) txt += $"  (Spin {spin}, Stay {_stay}{pauses})";
        else txt += pauses.Replace(", ", "  (") + (pauses == "" ? "" : ")");
        if (!cut && _att != null && _att.battle) txt += ", count approximate (battle in between)";
        Say(cur.step, txt, right && !cut ? EvKind.Good : EvKind.Bad);
        if (_att != null) { _att.n = n; _att.rel = cur.step; }
        _bar_hold = n; _bar_script = script;
        _trig_step = null;
    }

    /// <summary>A talk: his talk script runs (priority 7) and he starts turning from his walking heading.</summary>
    private void Talk(Frame p, Frame cur) {
        if (cur.prio != 7 || _heading is not double hd0 || Math.Abs(p.crot - hd0) >= 0.003 || Math.Abs(cur.crot - hd0) <= 0.003 || Math.Abs(cur.cs) >= 30) return;
        int?   stops = _talk_s is double ls ? (int)Math.Round((cur.cs - ls) / Djose.GRID_STEP) : null;   // since the last talk
        double hd    = Djose.Mod(90 - hd0 * 180 / Math.PI, 360);
        double off   = Djose.Mod(hd - Djose.Bearing(cur.tid.X - cur.crus.X, cur.tid.Y - cur.crus.Y) + 540, 360) - 180;
        float  d     = Vector2.Distance(cur.tid, cur.crus);
        string spot  = Djose.SpotName(cur.cs);
        string again = stops == 0 ? " (again)" : stops > 1 ? $" (moved {stops} stops)" : "";
        Announce(p.step);
        FlushTalk(null);
        _talk_line = (p.step, $"Talk {On(spot)}{again}: {Math.Abs(off):F0}\u00b0 {(off > 0 ? "left" : "right")}, {d:F1} u away");
        if (!ExactText) FlushTalk(null);   // no text length to wait for
        _stay = stops == 0 ? 1 : 0;
        if (stops is int st && _talk_step is long pt && p.step - pt <= NEXT_TALK) _steps[Math.Clamp(st, 0, 2)]++;
        _talk_step = p.step; _talk_s = cur.cs; _first_move = null;
        _bar_spot = spot; _bar_run = _bar_hold = _bar_script = null; _bar_result = null; _hold_pauses = 0;
        _bar_sig = _bar_move = _bar_text = null; _talk_pos = cur.tid;
    }

    /// <summary>After the talk: Tidus's first move (Talk), and for the bars the first button read too.</summary>
    private void FirstMoves(Frame p, Frame cur, int btn) {
        if (_talk_step is not long t || _att != null) return;
        long since = cur.step - t;
        if (since >= 15) {
            if (_bar_sig == null && btn != 0) _bar_sig = since;
            if (_bar_move == null && (!ExactText || _bar_text != null) && Vector2.Distance(cur.tid, _talk_pos) > 0.3f) _bar_move = since;
        }
        if (_first_move == null && Vector2.Distance(cur.tid, p.tid) > 0.3f) _first_move = since;
    }

    /// <summary>Tidus crosses the chocobo's trigger: the attempt is on.</summary>
    private void Trigger(Frame p, Frame cur) {
        if (_att != null || _recorded || _talk_step is not long t || Djose.TrigSide(p.tid) >= 0 || Djose.TrigSide(cur.tid) < 0) return;
        _trig_step = cur.step; _hold_pauses = 0;
        _att = new() { trig = cur.step, trig_field = cur.step - _shift_total, spot = _talk_s is double s ? Djose.SpotName(s) : "?" };
        string txt = "Trigger";
        if (_first_move is long talk) {
            long run = cur.step - t - talk;
            txt += $": Talk {talk}, Run {run}"; _bar_run = run;
            if (Djose.Run(_att.spot) is int usual && run != usual) txt += $" (usually {usual} from {_att.spot})";
        }
        Say(cur.step, txt, EvKind.Trigger);
    }

    /// <summary>He reached X+1 and the trigger is not crossed: the skip is no longer possible, so the attempt ends here.</summary>
    private void Overstep(Frame cur) {
        if (_att != null || _recorded || _talk_s is not double s || cur.cs <= Djose.OVERSTEP_AT || cur.cs >= 150) return;
        _recorded = true;
        Say(cur.step, $"RESULT: overstep, he reached X+1 before the trigger (last talk {On(Djose.SpotName(s))})", EvKind.Bad);
        Result?.Invoke(Kind.Overstep);
    }

    /// <summary>After the trigger: the race, and how the attempt ends.</summary>
    private void Track(Frame p, Frame cur, Vector2? choco, Vector2? lead, Vector2? elma) {
        if (_att is not Attempt a) return;
        long    field = cur.step - _shift_total;
        Vector2 dp    = cur.tid - Djose.PRIEST;
        ElmaPush(a, p.tid, cur, choco, lead, elma);
        Pincer(a, cur.step, field, choco, lead);
        AtW3(a, cur.step, choco, lead);
        PriestStand(a, cur.step, field, dp);

        if (Djose.SegmentsCross(p.tid, cur.tid, Djose.CUT_TRIG[0], Djose.CUT_TRIG[1])) {
            if (field - a.trig_field <= Djose.CUT_LATEST) Outcome(cur.step, "SUCCESS", "SUCCESS", Kind.Success);
            else Fail(cur.step, cur.tid);
            return;
        }
        if (dp.X + dp.Y > 0 && dp.Length() > 120) return;   // being carried: wait for the line
        if ((a.stance is long st && cur.step - st > Djose.HELD_FAIL) || cur.step - a.trig > Djose.FAIL_AFTER) { Fail(cur.step, cur.tid); return; }
        // arrival: Tidus's first stop (STILL_FRAMES) within 30 u of the Priest
        bool still = dp.Length() < 30 && Vector2.Distance(cur.tid, p.tid) < 0.15f;
        a.still = still ? a.still + 1 : 0;
        if (a.still == Djose.STILL_FRAMES && a.stance == null) {
            a.stance = cur.step;
            Say(cur.step, $"At the Priest {cur.step - Djose.STILL_FRAMES - a.trig} frames after the trigger", EvKind.Info);
        }
    }

    /// <summary>The pincer: frames between Clasko and the chocobo passing the Priest (the line through him across the road).</summary>
    private void Pincer(Attempt a, long step, long field, Vector2? choco, Vector2? lead) {
        foreach ((ushort id, Vector2? pos) in new[] { (Djose.CHOCO, choco), (Djose.LEAD, lead) }) {
            if (pos is not Vector2 q || a.cross.ContainsKey(id)) continue;
            double v = q.X - Djose.PRIEST.X + q.Y - Djose.PRIEST.Y;
            if (a.side.GetValueOrDefault(id, 0) < 0 && v >= 0) a.cross[id] = field;
            a.side[id] = v;
        }
        if (a.gap != null || !a.cross.TryGetValue(Djose.CHOCO, out long c) || !a.cross.TryGetValue(Djose.LEAD, out long l)) return;
        int g = (int)(c - l);
        a.gap = g;
        // the numbers only: the Hold and the result say which way it failed, and this must not seem to disagree
        Say(step, $"Pincer: chocobo {Math.Abs(g)} frames {(g < 0 ? "before" : "after")} Clasko (needs {Djose.GAP_OK.lo}-{Djose.GAP_OK.hi} after)",
            Djose.GapVerdict(g) == Kind.Success ? EvKind.Good : EvKind.Bad);
    }

    /// <summary>W3: when Clasko passes it, how far behind is the chocobo?</summary>
    private void AtW3(Attempt a, long step, Vector2? choco, Vector2? lead) {
        double? choco_prev = a.w3d.TryGetValue(Djose.CHOCO, out double cp) ? cp : null;
        foreach ((ushort id, Vector2? pos) in new[] { (Djose.CHOCO, choco), (Djose.LEAD, lead) }) {
            if (pos is not Vector2 q || a.w3_done) continue;
            double dist = Vector2.Distance(q, Djose.W3);
            if (a.w3d.TryGetValue(id, out double old) && old < 12 && dist > old && a.passed.Add(id)) {
                if (id == Djose.CHOCO && !a.passed.Contains(Djose.LEAD)) a.w3_done = a.w3_choco_first = true;
                else if (id == Djose.LEAD && choco_prev is double c) { a.w3_done = true; a.w3_behind = Math.Round(c, 1); }
                if (a.w3_done) {
                    a.w3_battle = step - (a.resumed ?? -999) < 30;   // the field only just came back from a battle
                    Say(step, "W3: " + (a.w3_choco_first ? "chocobo there before Clasko" : $"chocobo {Num(a.w3_behind)} u behind Clasko")
                              + (Djose.W3_EXACT.TryGetValue(a.spot, out double need) ? $" ({a.spot} needs {Num(need, "F1")})" : "")
                              + (a.w3_battle ? ", may be off: a battle had just ended" : ""),
                        W3Exact(a) ? EvKind.Good : EvKind.Info);
                }
            }
            a.w3d[id] = dist;
        }
    }

    private static Kind? W3Kind(Attempt a) => !a.w3_done ? null : a.w3_choco_first ? Kind.HoldShort : Djose.W3Verdict(a.w3_behind);
    /// <summary>Green in the log only for the right Hold and the exact distance it gives; the rest is grey, as W3 alone proves nothing.</summary>
    private static bool W3Exact(Attempt a) => !a.w3_choco_first && !a.w3_battle && a.n is long n && Djose.Result(a.spot, n)?.Kind == Kind.Success
                                              && Djose.W3_EXACT.TryGetValue(a.spot, out double need) && Math.Abs(a.w3_behind - need) < 0.15;
    private static string Num(double v, string format = "") => v.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Elma comes by first.  If Tidus is already talking to the Priest he cannot step back, so she decides where the
    ///     pincer finds him, and what counts is where he stood before.  If he runs on afterwards, her push did not matter.
    /// </summary>
    private void ElmaPush(Attempt a, Vector2 was, Frame cur, Vector2? choco, Vector2? lead, Vector2? elma) {
        if (a.stand != null) return;
        bool moved = Vector2.Distance(was, cur.tid) > 0.02f;
        // touching distance is both sizes added; a little more, as they are pushed apart within the frame
        bool Near(Vector2? who, float touch) => who is Vector2 w && Math.Min(Vector2.Distance(w, was), Vector2.Distance(w, cur.tid)) < touch + 1.5f;
        if (moved && a.pushed_from == null && a.quiet >= 3 && Near(elma, 6.5f) && Vector2.Distance(was, Djose.PRIEST) <= Djose.TALK_RANGE + 0.5)
            a.pushed_from = Djose.StandCoords(was - Djose.PRIEST);
        else if (moved && a.pushed_from != null && !Near(elma, 6.5f) && !Near(lead, 7f) && !Near(choco, 15f)) a.pushed_from = null;
        // in front of the Priest the pincer reaches him well before Clasko passes the Priest
        bool caught = Near(lead, 7f) || Near(choco, 15f);
        if (moved && a.caught_from == null && a.quiet >= 3 && caught && Vector2.Distance(was, Djose.PRIEST) <= Djose.TALK_RANGE + 0.5)
            a.caught_from = Djose.StandCoords(was - Djose.PRIEST);
        else if (moved && a.caught_from != null && !caught) a.caught_from = null;
        a.quiet = moved ? 0 : a.quiet + 1;
    }

    /// <summary>The Priest: where Tidus stood when Clasko and the chocobo caught him.</summary>
    private void PriestStand(Attempt a, long step, long field, Vector2 dp) {
        a.hist.Add((field, dp.X, dp.Y));
        if (a.hist.Count > 12) a.hist.RemoveAt(0);
        if (a.stand != null || !a.cross.TryGetValue(Djose.LEAD, out long clasko)) return;

        static double Along((long ff, double dx, double dz) q) => Djose.StandCoords(new((float)q.dx, (float)q.dz)).X;
        var stand = a.hist.LastOrDefault(q => q.ff <= clasko - Djose.SPOT_FRAMES_BEFORE, a.hist[0]);
        // follow a late walk-in up to the frame before the carry pushes him along the route
        foreach (var q in a.hist.Where(q => q.ff > stand.ff).ToList()) {
            if (Along(q) - Along(stand) > 0.4) break;
            stand = q;
        }
        a.before_elma = a.pushed_from != null;
        Vector2 at = a.pushed_from ?? a.caught_from ?? Djose.StandCoords(new((float)stand.dx, (float)stand.dz));
        a.stand = at;
        if (a.before_elma) Say(step, $"Elma pushed Tidus: he stood {Djose.StandText(at)}", EvKind.Info);
        if (a.cross.TryGetValue(Djose.CHOCO, out long choco) && choco <= clasko)
            Say(step, "Priest position: the chocobo got there first and shoved Tidus", EvKind.Bad);
        else {
            (string text, bool works, bool edge) = Djose.Stand(at, a.before_elma);
            Say(step, $"Priest position: {text} ({(a.before_elma ? "there before Elma" : Djose.StandText(at))})", works ? EvKind.Good : edge ? EvKind.Warn : EvKind.Bad);
        }
    }

    private void Shift(long k) {
        _shift_total += k;
        if (_talk_step != null) _talk_step += k;
        if (_trig_step != null) _trig_step += k;
        if (_att != null) _att.trig += k;
    }

    /// <summary>"right", or how far off and what that does.</summary>
    private static string HoldText(string spot, long n) {
        HoldResult? known = Djose.Result(spot, n);
        if (known is { Kind: Kind.Success } ok) return ok.Text;
        if (!Djose.SUCCESS_N.TryGetValue(spot, out int target)) return $"{known?.Text ?? "no data"} {On(spot)}";
        return $"{OffBy(n, target)} ({spot} needs {target}){(known is { Kind: Kind.Other } k ? $", {k.Text}" : "")}";
    }
    private static string OffBy(long n, int target) => $"{Math.Abs(n - target)} too {(n > target ? "long" : "short")}";

    /// <param name="text">the log's line</param>
    /// <param name="brief">the short form for the bars</param>
    /// <param name="kind">for the session chart; null: not counted</param>
    private void Outcome(long step, string text, string brief, Kind? kind) {
        _att = null; _recorded = true;
        _bar_result = brief; _bar_good = kind == Kind.Success;
        Say(step, "RESULT: " + text, _bar_good ? EvKind.Good : EvKind.Bad);
        if (kind is Kind k) Result?.Invoke(k);
    }

    private void Fail(long step, Vector2 tid) {
        Attempt a = _att!;
        if (a.near_tid is Vector2 nt && Vector2.Distance(tid, Djose.PRIEST) > 200) tid = nt;
        float d = Vector2.Distance(tid, Djose.PRIEST);
        // The reason, most trusted first: an encounter in his prayer, the Hold, W3, the pincer, where Tidus stood at the
        // Priest, then where he ended up.
        HoldResult? hold  = a.n is long n ? Djose.Result(a.spot, n) : null;
        bool        right = hold?.Kind == Kind.Success;
        Kind?       gap   = Djose.GapVerdict(a.gap), w3 = W3Kind(a);
        string?     stand = a.stand is Vector2 at && a.gap > 0 && Djose.Stand(at, a.before_elma) is (string off, false, _)
                            ? off + (a.before_elma ? " (there before Elma)" : "") : null;
        // the race went wrong with the right Hold: something else got in the way, so the Hold is not to blame
        (Kind kind, string why, string more) Race(Kind k, string how) => right ? (Kind.Other, "the race went wrong", $"Hold {a.n} was right, but {how}") : (k, Djose.WrongHoldText(k), how);
        (Kind kind, string why, string more) =
            a.enc_prayer ? (Kind.Encounter, "encounter during his prayer", "it released him early, so the Hold was too short")
            : a.battle_rel is int br && right ? (Kind.Encounter, "encounter after his release", $"Hold {a.n} was right, but it came {br} frames after his release and shifted the race")
            : a.corner != null && right && gap != Kind.Success ? (Kind.Encounter, $"encounter in the corner at {a.corner}", $"Hold {a.n} was right, but the encounter disturbed their turn and shifted the race")
            : hold is HoldResult h && Djose.WrongHold(h.Kind) ? (h.Kind, h.Text, Djose.SUCCESS_N.TryGetValue(a.spot, out int t) ? $"{a.n}, {a.spot} needs {t}" : $"{a.n} from {a.spot}")
            : w3 is Kind wk && Djose.WrongHold(wk) && !a.w3_battle ? Race(wk, a.w3_choco_first ? "the chocobo reached W3 first" : $"the chocobo was {Num(a.w3_behind)} u behind Clasko at W3")
            : gap is Kind gk && Djose.WrongHold(gk) ? Race(gk, $"the chocobo passed the Priest {Math.Abs(a.gap!.Value)} frames {(a.gap < 0 ? "before" : "after")} Clasko")
            : stand != null ? (Kind.PriestPosition, "Priest position", stand + (gap == Kind.Success ? "; the pincer was timed right" : ""))
            : gap == Kind.Success && right ? (Kind.PriestPosition, "Priest position", $"Hold {a.n} and the pincer were right, but Tidus was pushed out of it")
            : d > 26 ? (Kind.HoldLong, "Hold too long?", "a guess from where Tidus ended up")
            : (Kind.HoldShort, "Hold too short?", "a guess from where Tidus ended up");
        if (a.battle && kind != Kind.Encounter && a.battle_rel == null) more += "; there was an encounter after the trigger";
        Outcome(step, $"FAIL, {why}: {more} (ended {d:F0} u from the Priest)", $"FAIL: {why}", kind);
    }

    /// <summary>Close the current attempt, at a reset.</summary>
    /// <param name="why">what ended it, for the log</param>
    public void Finish(string why) {
        if (_att != null) {
            if (_att.enc_prayer || (_att.stance is long st && Now - st > 30)) Fail(Now, _att.near_tid ?? _last_tid);
            else {
                // a reset after the release usually means the Hold already showed the attempt was lost: say what it said
                HoldResult? hold = _att.n is long n ? Djose.Result(_att.spot, n) : null;
                if (hold is HoldResult h && h.Kind != Kind.Success)
                    Outcome(Now, $"FAIL, {h.Text}: {_att.n}{(Djose.SUCCESS_N.TryGetValue(_att.spot, out int t) ? $", {_att.spot} needs {t}" : $" from {_att.spot}")} ({why} before the pincer)", $"FAIL: {h.Text}", h.Kind);
                else Outcome(Now, $"none, {why} before the pincer" + (hold != null ? $" (Hold {_att.n} was right)" : ""), "no result", null);
            }
        }
        else if (_talk_s is double s && !_recorded) {
            Say(Now, $"No trigger: {why} (last talk {On(Djose.SpotName(s))})", EvKind.Info);
            _recorded = true;
        }
    }

    /// <summary>Called when the battle-state byte changes (0 = field).</summary>
    public void Battle(int state) {
        if (state != 0 && !_in_battle) {
            _in_battle = true;
            Frame? p = _prev;
            _pre_battle_step = p?.step;
            string where;
            EvKind kind = EvKind.Warn;
            if (_att != null && p != null) {
                where = $"{p.step - _att.trig} frames after the trigger";
                long? since_rel = p.step - _att.rel;
                if (since_rel is long sr && sr >= 0 && sr <= 12) {
                    _att.battle_rel = (int)sr;
                    where += $", only {sr} after his release: likely ruined"; kind = EvKind.Bad;
                }
                else if (_att.n is long held && Djose.Result(_att.spot, held)?.Kind == Kind.Success
                         && Djose.Corner(_att.spot, p.step - _att.trig + _att.battles) is string corner) {
                    _att.corner = corner;
                    where += $", in the corner at {corner}: likely ruined"; kind = EvKind.Bad;
                }
                _att.battles++;
                if (_trig_step != null) {
                    _att.enc_prayer = true;
                    where += ", during his prayer: skip ruined"; kind = EvKind.Bad;
                }
            }
            else if (_talk_step is long tk && p != null) {
                long k = p.step - tk;
                if (p.prio == 7 && k < 193) { where = $"{k} frames into his prayer: likely ruined"; kind = EvKind.Bad; }
                else where = $"{k} frames after the last talk";
            }
            else where = "before the first talk";
            Say(Now, $"Encounter {where}", kind);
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
