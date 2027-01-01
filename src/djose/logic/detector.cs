// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Follows the attempt step by step and says what happens: talks, the trigger, his release and the Hold, soft resets,
 * battles, the race, and the result with its reason.
 *
 *   talk.cs     the last talk and what came after it (Talk, Run, Hold)
 *   attempt.cs  the attempt since the trigger, and why it failed
 *   race.cs     W3 and the pincer;  priest.cs  where Tidus stands;  holds.cs  what each Hold gives
 *
 * No game access here: tools/replay runs it on recorded sessions and tests/ on made-up ones.
 *
 * Times are in game steps: the frame counter, plus any extra step the game ran on a count it did not advance
 * (step_clock.cs).  A battle's steps are taken out again: see Shift. */
/// <param name="emit">takes each line for the log</param>
internal sealed class Detector(Action<LogLine> emit) {
    private const int    TALK_PRIORITY  = 7;      // his script's, while he talks and prays
    private const double ROAD_START     = -500;   // his place after a load: before this on his road
    private const int    NEXT_TALK      = 200;    // a talk this soon after the last came straight after his prayer (180-195 in the logs)
    private const int    CARRIED_BY     = 700;    // field frames after the trigger: carried successes cross the line at 589-590
    private const int    GIVE_UP        = 1200;   // steps after the trigger with no success = fail
    private const int    STUCK          = 250;    // still not carried this many steps after arriving = fail
    private const int    ARRIVED_AFTER  = 8;      // standing still this long within 30 u of the Priest = arrived
    private const int    PRAYER_END     = 193;    // an encounter this soon after a talk still falls into his prayer

    /// <summary>Everyone at one step.</summary>
    /// <param name="Along">the Crusader's place on his road</param>
    private bool? _priest_talks;   // null: not known

    private sealed record Frame(long Step, Positions At, double Along, int Priority);

    private Frame?   _prev;             // the last step; null after a gap (a battle, a map change, a load)
    private double?  _along_before_gap; // to still see a reset across it
    private long     _now;              // the last step and Tidus's place then, kept across gaps
    private Vector2  _tidus;
    private double?  _heading;          // the way the Crusader last walked: he turns away from it when talked to

    private Talk?    _talk;             // since the last reset
    private Attempt? _attempt;          // from the trigger to the result
    private long?    _holding_since;    // the trigger's step, until his release
    private bool     _ended;            // this attempt already has its result

    /// <summary>The attempt's number.  It goes up at a reset, but only if there was a talk, so loading the save is not attempt 1.</summary>
    public int   Number   { get; private set; } = 1;
    /// <summary>The last talk's step; null: none yet.</summary>
    public long? TalkStep => _talk?.Step;
    /// <summary>For the frame bars, from the last talk until the next talk or reset.</summary>
    public BarsState? Bars => _talk?.Bars(_now, ExactText);
    /// <summary>The script says when a text closes (<see cref="TextClosed"/>).  False: it has to be guessed.</summary>
    public bool  ExactText { get; set; }

    /// <summary>How far he has run since the last encounter, and what that means for this attempt.</summary>
    public readonly EncounterWatch Encounters = new();
    public EncounterState EncounterState => Encounters.State(_talk?.Spot);

    /// <summary>Called with an attempt's result, for the session chart.  Not for resets that say nothing.</summary>
    public Action<Outcome>? Result;

    // How many stops he walked on between two talks: none, one, two or more.  Only when the next talk came straight
    // after his prayer, so letting him walk on purpose does not count.
    private readonly int[] _steps = new int[3];
    public int[] Steps => [.. _steps];

    // ---- what the game tells it ----
    /// <summary>One game step.</summary>
    /// <param name="priority">the priority the Crusader's script runs at</param>
    /// <param name="button">the talk button as the game reads it; 0 while a text box is up</param>
    /// <param name="priest">the Priest's text is open; null: not known (a recording)</param>
    public void Update(long step, in Positions at, int priority = 0, int button = 0, bool? priest = null) {
        double along = Highroad.OnRoad(at.Crusader).along;
        long? after_trigger = _resume_pending ? null : step - _attempt?.Trigger - _attempt?.Pauses;   // just after a battle its steps are still in there
        if (Encounters.Step(at.Tidus, after_trigger, priest == true || _talk is { ResultGood: true }) is int wait) SayWait(step, wait);
        if (_attempt != null && Vector2.Distance(at.Tidus, Highroad.PRIEST) < 200) _attempt.LastNearPriest = at.Tidus;
        if (priest == true && _priest_talks != true && _attempt is Attempt t) Say(step, $"Talking to the Priest {step - t.Trigger} frames after the trigger", LogKind.Info);
        _priest_talks = priest;
        Frame now = new(step, at, along, priority);

        double? before = _prev?.Along ?? _along_before_gap;
        bool back_at_start = along <= ROAD_START, jumped_back = along < before - 50;
        _along_before_gap = null;
        if (jumped_back && back_at_start) { Reset(now); return; }
        if (jumped_back && _prev != null) {   // during a soft reset he shows up mid-road for a frame: wait for the real one
            _prev = _prev with { Along = along, Step = step };
            return;
        }

        Frame? last = _prev;
        _prev = now; _now = step; _tidus = at.Tidus;
        if (_resume_pending && !FieldMovesAgain(last, now)) return;
        if (last == null) return;

        if (Math.Abs(along - last.Along) > 0.5) { WatchRelease(now); _heading = at.CrusaderFacing; }
        WatchTalk(last, now);
        if (_attempt == null) _talk?.WatchTidus(step, last.At.Tidus, at.Tidus, button, ExactText);
        WatchTrigger(last, now);
        WatchOverstep(now);
        FollowRace(last, now);
    }

    /// <summary>The Crusader or Tidus is not there (another map, a load): forget the last step.</summary>
    public void Lost() {
        if (_prev != null) _along_before_gap = _prev.Along;
        Encounters.Lost();
        _prev = null;
    }

    /// <summary>The Crusader's text closed.</summary>
    /// <param name="lines">how many lines it had</param>
    /// <param name="talk_step">the talk it belongs to</param>
    /// <param name="length">Talk: steps from the talk to the first one Tidus can move</param>
    public void TextClosed(int lines, long talk_step, long length) {
        if (_talk == null || talk_step != _talk.Step) return;
        _talk.TextClosed = length;
        FlushTalkLine(length > TalkMeter.MAX_TALK ? $"text closed after {length} frames" : $"{lines}-line text, Talk {length}");
    }

    /// <summary>
    ///     The game was paused (not the triangle or Escape menu).  In the frame a pause starts nobody walks, but his prayer and turn
    ///     still go on, so the race runs as if the Hold were a frame shorter, for each pause.  (Seen 2026-12-30 in six attempts: 133
    ///     from X with one pause raced exactly like 132, 136 from X-1 with four like 132.)  After the release it changed nothing.
    /// </summary>
    public void Paused() {
        if (_holding_since != null) _talk!.Pauses++;
        if (_attempt != null) _attempt.Pauses++;
        Encounters.Paused();
    }

    // ---- writing to the log ----
    // A talk is one line, written when its text closes and the length is known; anything else that happens first (a
    // reset, a battle) writes it out as it stands.
    private LogLine? _talk_line;
    private void FlushTalkLine(string? ending = null) {
        if (_talk_line is not LogLine line) return;
        _talk_line = null;
        emit(ending == null ? line : line with { Text = $"{line.Text}, {ending}" });
    }
    private void Say(long step, string text, LogKind kind) { FlushTalkLine(); emit(new(step, text, kind)); }

    private int _announced;
    private void Announce(long step) {
        if (_announced == Number) return;
        _announced = Number;
        Say(step, $"--- attempt {Number} ---", LogKind.Info);
    }

    // ---- before the trigger ----
    /// <summary>A soft reset: the Crusader is back at his start.</summary>
    private void Reset(Frame now) {
        Finish("reset");
        if (_talk != null) Number++;
        Announce(now.Step);
        _now = now.Step; _tidus = now.At.Tidus; _prev = now;
        _heading = null; _talk = null; _attempt = null; _holding_since = null; _ended = false;
        Encounters.Restart();
    }

    /// <summary>A talk: his talk script runs and he starts turning from his walking heading.</summary>
    private void WatchTalk(Frame last, Frame now) {
        const double SAME_WAY = 0.003;   // radians
        if (now.Priority != TALK_PRIORITY || Math.Abs(now.Along) >= 30 || _heading is not double heading) return;
        if (Math.Abs(last.At.CrusaderFacing - heading) >= SAME_WAY || Math.Abs(now.At.CrusaderFacing - heading) <= SAME_WAY) return;

        int? stops = _talk != null ? (int)Math.Round((now.Along - _talk.Along) / Highroad.GRID_STEP) : null;   // since the last talk
        if (stops is int walked && last.Step - _talk!.Step <= NEXT_TALK) _steps[Math.Clamp(walked, 0, 2)]++;
        _talk = new(last.Step, now.Along, stay: stops == 0 ? 1 : 0, now.At.Tidus);

        Announce(last.Step);
        FlushTalkLine();
        string again = stops == 0 ? " (again)" : stops > 1 ? $" (moved {stops} stops)" : "";
        _talk_line = new(last.Step, $"Talk {Highroad.On(_talk.Spot)}{again}: {FromHisSide(now.At, heading)}", LogKind.Talk);
        if (!ExactText) FlushTalkLine();   // no text length to wait for
    }

    /// <summary>Where Tidus stands, seen from the Crusader: "20° left, 7.0 u away".</summary>
    private static string FromHisSide(in Positions at, double heading) {
        Vector2 to_tidus = at.Tidus - at.Crusader;
        double facing = Geometry.Mod(90 - heading * 180 / Math.PI, 360);   // as a compass bearing
        double off    = Geometry.Mod(facing - Geometry.Bearing(to_tidus.X, to_tidus.Y) + 540, 360) - 180;
        return FormattableString.Invariant($"{Math.Abs(off):F0}\u00b0 {(off > 0 ? "left" : "right")}, {to_tidus.Length():F1} u away");
    }

    /// <summary>Tidus crosses the chocobo's trigger: the attempt is on.</summary>
    private void WatchTrigger(Frame last, Frame now) {
        if (_attempt != null || _ended || _talk == null) return;
        if (Highroad.TriggerSide(last.At.Tidus) >= 0 || Highroad.TriggerSide(now.At.Tidus) < 0) return;
        string spot = _talk.Spot, txt = "Trigger";
        _holding_since = now.Step; _talk.Pauses = 0;
        _attempt = new(now.Step, now.Step - _battle_steps, spot);
        if (_talk.FirstMove is long talk) {
            long run = now.Step - _talk.Step - talk;
            _talk.Run = run;
            txt += $": Talk {talk}, Run {run}";
            if (Holds.UsualRun(spot) is int usual && run != usual) txt += $" (usually {usual} from {spot})";
        }
        if (Encounters.On) txt += $", {Encounters.Run:F0} u without an encounter";
        Encounters.Trigger(spot);
        Say(now.Step, txt, LogKind.Trigger);
    }

    private void SayWait(long step, int wait) {
        if (wait >= EncounterRisk.A_WAIT) Say(step, $"Waited {wait} frames after the trigger", LogKind.Info);
    }

    /// <summary>He reached X+1 and the trigger is not crossed: the skip is no longer possible, so the attempt ends here.</summary>
    private void WatchOverstep(Frame now) {
        if (_attempt != null || _ended || _talk == null || now.Along is <= Highroad.OVERSTEP_AT or >= 150) return;
        _ended = true;
        Say(now.Step, $"RESULT: overstep, he reached X+1 before the trigger (last talk {Highroad.On(_talk.Spot)})", LogKind.Bad);
        Result?.Invoke(Outcome.Overstep);
    }

    // ---- after the trigger ----
    /// <summary>His release: he walks on near the X-spot after the trigger.</summary>
    private void WatchRelease(Frame now) {
        if (_holding_since is not long since || now.Along is <= -15 or >= 15) return;
        Talk talk = _talk!;
        long hold = now.Step - since - talk.Pauses, to_release = now.Step - talk.Step, spin = to_release - Holds.PRAY - talk.Stay;
        bool cut = _attempt is { EncounterInPrayer: true };

        string txt = $"Hold {hold}: {(cut ? "cut short by the encounter" : Holds.Describe(talk.Spot, hold))}";
        List<string> parts = [];
        if (!cut && spin >= 1) parts.AddRange([$"Spin {spin}", $"Stay {talk.Stay}"]);   // under 1 cannot be: a battle upset the count
        if (talk.Pauses > 0) parts.Add($"Pause {talk.Pauses}");
        if (parts.Count > 0) txt += $"  ({string.Join(", ", parts)})";
        if (!cut && _attempt is { ResumedAt: not null }) txt += ", count approximate (battle in between)";
        Say(now.Step, txt, !cut && Holds.IsRight(talk.Spot, hold) ? LogKind.Good : LogKind.Bad);

        if (_attempt != null) { _attempt.Hold = hold; _attempt.Release = now.Step; _attempt.PausesInHold = talk.Pauses; }
        talk.Hold = hold; talk.ToRelease = to_release;
        _holding_since = null;
    }

    /// <summary>The race, and how the attempt ends.</summary>
    private void FollowRace(Frame last, Frame now) {
        if (_attempt is not Attempt a) return;
        long    step  = now.Step, field = step - _battle_steps;
        Vector2 tidus = now.At.Tidus, from_priest = tidus - Highroad.PRIEST;

        a.Stand.WatchPushes(last.At.Tidus, now.At, _priest_talks);
        if (a.Pincer.Step(field, now.At.Chocobo, now.At.Clasko))
            Say(step, Pincer.Describe(a.Pincer.Gap!.Value), a.Pincer.Verdict == Outcome.Success ? LogKind.Good : LogKind.Bad);
        if (a.W3.Step(now.At.Chocobo, now.At.Clasko)) {
            a.W3.JustAfterBattle = step - a.ResumedAt < 30;
            Say(step, a.W3.Describe(a.Spot), a.W3.IsExact(a.Spot, a.Hold) ? LogKind.Good : LogKind.Info);
        }
        if (a.Stand.Step(field, from_priest, a.Pincer.ClaskoAt, a.Pincer.ChocoboAt != null, _priest_talks)) SayWhereHeStood(a, step);

        if (Geometry.SegmentsCross(last.At.Tidus, tidus, Highroad.CUTSCENE[0], Highroad.CUTSCENE[1])) {
            if (field - a.TriggerField <= CARRIED_BY) End(step, "SUCCESS", "SUCCESS", Outcome.Success);
            else Fail(a, step, tidus);
            return;
        }
        if (from_priest.X + from_priest.Y > 0 && from_priest.Length() > 120) return;   // being carried: wait for the line
        if (step - a.Arrived > STUCK || step - a.Trigger > GIVE_UP) { Fail(a, step, tidus); return; }

        bool still = from_priest.Length() < 30 && Vector2.Distance(tidus, last.At.Tidus) < 0.15f;
        a.Still = still ? a.Still + 1 : 0;
        if (a.Still == ARRIVED_AFTER && a.Arrived == null) {
            a.Arrived = step;
            Say(step, $"At the Priest {step - ARRIVED_AFTER - a.Trigger} frames after the trigger", LogKind.Info);
        }
    }

    private void SayWhereHeStood(Attempt a, long step) {
        bool before_elma = a.Stand.BeforeElma;
        if (before_elma) Say(step, $"Elma pushed Tidus: he stood {PriestAreas.Describe(a.Stand.At!.Value)}", LogKind.Info);
        if (a.Pincer.ChocoboAt <= a.Pincer.ClaskoAt) {
            Say(step, "Priest position: the chocobo got there first and shoved Tidus", LogKind.Bad);
            return;
        }
        if (a.Stand.At is not Vector2 at) { Say(step, "Priest position: not talking to the Priest when they came", LogKind.Bad); return; }
        StandVerdict stand = PriestAreas.Judge(at, before_elma);
        Say(step, $"Priest position: {stand.Text} ({(before_elma ? "there before Elma" : PriestAreas.Describe(at))})",
            stand.Works ? LogKind.Good : stand.Edge ? LogKind.Warn : LogKind.Bad);
    }

    // ---- how it ends ----
    /// <summary>Close the current attempt, at a reset.</summary>
    /// <param name="why">what ended it, for the log</param>
    public void Finish(string why) {
        if (_attempt is Attempt a) {
            if (a.EncounterInPrayer || _now - a.Arrived > 30) Fail(a, _now, a.LastNearPriest ?? _tidus);
            // a reset after the release usually means the Hold already showed the attempt was lost: say what it said
            else if (a.HoldResult is HoldResult h && h.Outcome != Outcome.Success)
                End(_now, $"FAIL, {h.Text}: {a.HoldAndNeed} ({why} before the pincer)", $"FAIL: {h.Text}", h.Outcome);
            else End(_now, $"none, {why} before the pincer" + (a.HoldIsRight ? $" (Hold {a.Hold} was right)" : ""), "no result", null);
        }
        else if (_talk != null && !_ended) {
            Say(_now, $"No trigger: {why} (last talk {Highroad.On(_talk.Spot)})", LogKind.Info);
            _ended = true;
        }
    }

    /// <param name="tidus">where he ended up</param>
    private void Fail(Attempt a, long step, Vector2 tidus) {
        if (a.LastNearPriest is Vector2 near && Vector2.Distance(tidus, Highroad.PRIEST) > 200) tidus = near;
        float distance = Vector2.Distance(tidus, Highroad.PRIEST);
        FailReason r = a.WhyFailed(distance);
        End(step, $"FAIL, {r.Why}: {r.Details} (ended {distance:F0} u from the Priest)", $"FAIL: {r.Why}", r.Outcome);
    }

    /// <param name="text">the log's line</param>
    /// <param name="brief">the short form for the bars</param>
    /// <param name="outcome">for the session chart; null: not counted</param>
    private void End(long step, string text, string brief, Outcome? outcome) {
        bool good = outcome == Outcome.Success;
        _attempt = null; _ended = true;
        if (_talk != null) { _talk.Result = brief; _talk.ResultGood = good; }
        Say(step, "RESULT: " + text, good ? LogKind.Good : LogKind.Bad);
        if (outcome is Outcome o) Result?.Invoke(o);
    }

    // ---- battles ----
    private bool  _in_battle, _resume_pending;   // pending: the battle is over, but the field does not move yet
    private long? _battle_from, _back_since;
    private long  _battle_steps;                 // steps spent in battles so far: field frame = step - this

    /// <summary>Called when the battle-state byte changes (0 = field).</summary>
    public void Battle(int state) {
        if (state != 0 && !_in_battle) {
            _in_battle = true;
            _battle_from = _prev?.Step;
            (string when, bool ruined) = JudgeEncounter();
            string run = Encounters.On ? $"  ({Encounters.Run:F0} u after the last one)" : "";
            if (Encounters.Encounter() is int wait) SayWait(_now, wait);
            Say(_now, $"Encounter {when}{run}", ruined ? LogKind.Bad : LogKind.Warn);
        }
        else if (state == 0 && _in_battle) {
            _in_battle = false;
            _resume_pending = true;
            _prev = null;   // positions and frames jump across a battle: don't read it as a reset or a move
        }
    }

    /// <summary>When the encounter came, and whether it likely ruins the skip.  Notes it on the attempt.</summary>
    private (string when, bool ruined) JudgeEncounter() {
        if (_prev == null || _talk == null) return ("before the first talk", false);
        long step = _prev.Step;
        if (_attempt is not Attempt a) {
            long since_talk = step - _talk.Step;
            return _prev.Priority == TALK_PRIORITY && since_talk < PRAYER_END ? ($"{since_talk} frames into his prayer: likely ruined", true)
                                                                              : ($"{since_talk} frames after the last talk", false);
        }

        long after = step - a.Trigger, in_race = after - a.Pauses - a.LaterEncounters.Count;   // a pause or an earlier encounter puts everyone a frame behind
        Encounters.Came(in_race);
        string when = $"{after} frames after the trigger";
        bool ruined = false;
        if (step - a.Release - (a.Pauses - a.PausesInHold) is long since && Corners.AtW1(a.Spot, since)) {
            a.EncounterAfterRelease = (int)since;
            when += $", only {since} after his release: likely ruined"; ruined = true;
        }
        else if (a.HoldIsRight && Corners.At(a.Spot, in_race) is string corner) {
            a.EncounterInCorner = corner;
            when += $", in the corner at {corner}: likely ruined"; ruined = true;
        }
        if (a.Release != null) a.LaterEncounters.Add((after, Corners.Near(a.Spot, in_race)));
        if (_holding_since != null) {
            a.EncounterInPrayer = true;
            when += ", during his prayer: skip ruined"; ruined = true;
        }
        return (when, ruined);
    }

    /// <summary>After a battle: waits until the field moves again, then takes the battle out of every count.</summary>
    private bool FieldMovesAgain(Frame? last, Frame now) {
        if (last == null) { _back_since = now.Step; return false; }
        bool stirred = Vector2.Distance(now.At.Tidus, last.At.Tidus) > 0.05f || Math.Abs(now.Along - last.Along) > 0.05;
        long since   = now.Step - (_back_since ?? now.Step);
        if ((!stirred || since < 5) && since < 300) return false;

        _resume_pending = false;
        if (_battle_from is long from) Shift(now.Step - from - 1);
        if (_attempt != null) { _attempt.Still = 0; _attempt.ResumedAt = now.Step; }
        return true;
    }

    /// <summary>These steps did not count: moves everything that is measured from up by as many.</summary>
    private void Shift(long steps) {
        _battle_steps += steps;
        if (_talk != null) _talk.Step += steps;
        if (_holding_since != null) _holding_since += steps;
        if (_attempt != null) _attempt.Trigger += steps;
    }
}
