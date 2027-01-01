namespace DjoseHud.Tests;

/// <summary>
///     Plays a made-up attempt to the Detector, one game step at a time: the Crusader walks his road, Tidus talks, runs over
///     the trigger, and Clasko and the chocobo race to the Priest.  Every timing can be chosen, so every outcome can be made.
/// </summary>
internal sealed class Sim {
    private const float H = 1.2f;               // his walking heading
    private const int   W3_AT = 360, PRIEST_AT = 500, ARRIVE = 440;   // frames after the trigger: Clasko at W3 and at the Priest, Tidus there
    private const float SPEED = 2f;             // the racers', u per frame

    public readonly List<LogLine> Log = [];
    public readonly List<Outcome> Results = [];
    public readonly Detector Det;

    public long Step = 1000, TalkAt, TrigAt;
    public bool? PriestTalks;                   // his text is open; null: not known
    public Action? OnTick;
    public int  Speed;                          // the PC Booster's: 0 off, 1 = x2, 2 = x4
    public readonly StepClock<Positions> Clock = new();
    private int  _left, _burst, _skip;
    private long _counter;
    private float    _cs = START;
    private Vector2  _tid;
    private Vector2? _choco, _clasko, _elma;
    private double   _w3 = 13; private int _gap = 7;
    private Vector2  _stand;
    private bool     _racing;
    private Vector2? _run_from, _run_to; private int _run_start, _run_len;

    private const float START = -503.4f;

    public Sim() {
        Det = new Detector(Log.Add) { ExactText = true, Result = k => Results.Add(k) };
        _tid = Crusader + new Vector2(5, -5);
        Tick();
    }

    public Vector2 Crusader => Highroad.X_SPOT + Highroad.HEAD * _cs;
    public string  Text     => string.Join("\n", Log.Select(l => l.Text));
    public string  Last(string start) => Log.Last(l => l.Text.StartsWith(start)).Text;

    public void Tick(int prio = 0, float crot = H, int btn = 0) {
        Step++;
        if (_racing) Race((int)(Step - TrigAt));
        // as the game runs it: the frame counter goes up on the first step of a burst, and the mod counts the rest
        if (_left == 0) { _burst = 1 << Speed; _left = _burst; _counter = Step - Clock.Extra + _skip; _skip = 0; }
        _left--;
        if (!Clock.Step((uint)_counter, _left, Speed, false, Now(crot))) return;
        Det.Update(_counter + Clock.Extra, Now(crot), prio, btn, PriestTalks);
        OnTick?.Invoke();
    }
    private Positions Now(float crot) => new(_tid, Crusader, crot, _choco, _clasko, _elma);

    /// <summary>The game is paused: the counter goes on, nobody moves.  flag: the game says so; loop: the main loop still runs.</summary>
    public Sim Pause(int frames, float crot = H, bool flag = true, bool loop = true) {
        while (_left > 0) Tick();   // a pause starts between two bursts
        long at = Step - Clock.Extra;
        if (loop) for (int i = 1; i <= frames; i++) Assert.False(Clock.Step((uint)(at + i), 0, Speed, flag, Now(crot)));
        else _skip = frames;
        return this;
    }
    public void Wait(int frames, int prio = 0) { for (int i = 0; i < frames; i++) Tick(prio); }

    /// <summary>He walks on to a stop: 0 = X, -1 = X-1 ...</summary>
    public Sim WalkTo(int stop) {
        float to = (float)(Highroad.GRID0 + (stop + 1) * Highroad.GRID_STEP);
        while (_cs < to) { float d = Math.Min((float)Highroad.GRID_STEP, to - _cs); _cs += d; _tid += Highroad.HEAD * d; Tick(); }
        return this;
    }

    /// <summary>Talk to him from 7 u away, so many degrees to his left; the text closes after <paramref name="talk"/> frames.</summary>
    public Sim Talk(int lines = 1, int talk = 26, double left = 20) {
        double b = (90 - H * 180 / Math.PI - left) * Math.PI / 180;
        _tid = Crusader + 7f * new Vector2((float)Math.Sin(b), (float)Math.Cos(b));
        Tick(); Tick();
        TalkAt = Step;
        for (int i = 1; i < talk; i++) {
            Tick(7, H + 0.1f);
            if (i == talk - 2 && Det.ExactText) Det.TextClosed(lines, TalkAt, talk);
        }
        return this;
    }

    /// <summary>Tidus runs off as the text closes and crosses the trigger <paramref name="run"/> frames later.</summary>
    public Sim Cross(int run) {
        Vector2 from = _tid, to = (Highroad.TRIGGER[0] + Highroad.TRIGGER[1]) / 2f + new Vector2(0, 0.5f);
        for (int i = 1; i <= run + 1; i++) {
            _tid = Vector2.Lerp(from, to, i / (run + 1f));
            if (i == run + 1) TrigAt = Step + 1;
            Tick(7, H + 0.1f);
        }
        return this;
    }

    /// <summary>He lets the chocobo go <paramref name="hold"/> frames after the trigger.  The race goes on from here.</summary>
    /// <param name="w3">the chocobo's distance behind Clasko at W3 (below 0: it is there first)</param>
    /// <param name="gap">frames between Clasko and the chocobo at the Priest</param>
    /// <param name="side">where Tidus stands by the Priest: to the side of the route</param>
    /// <param name="along">and along it</param>
    /// <param name="pauses">so many pauses on the way, each with its frame in which nobody moves</param>
    public Sim Hold(int hold, double w3 = 12.8, int gap = 7, float side = 8.5f, float along = 2f, int pauses = 0) {
        StartRace(w3, gap, side, along);
        while (Step < TrigAt + hold - 1) {
            Tick(7, H + 0.1f);
            if (pauses > 0 && (Step - TrigAt) % 10 == 0) { PauseOnce(7, H + 0.1f); pauses--; }
        }
        _cs += (float)Highroad.GRID_STEP; Tick();
        return this;
    }

    /// <summary>A pause as the race sees it: one frame counts, but nobody moves in it.</summary>
    public Sim PauseOnce(int prio = 0, float crot = H) { TrigAt++; Tick(prio, crot); Det.Paused(); return this; }

    public Sim StartRace(double w3 = 12.8, int gap = 7, float side = 8.5f, float along = 2f) {
        double r = PriestAreas.ROUTE_BEARING * Math.PI / 180;
        float sa = (float)Math.Sin(r), ca = (float)Math.Cos(r);
        _w3 = w3; _gap = gap; _racing = true;
        _stand = Highroad.PRIEST + new Vector2(along * sa + side * ca, along * ca - side * sa);
        _run_from = _tid; _run_to = _stand; _run_start = 0; _run_len = ARRIVE;
        return this;
    }

    private void Race(int f) {
        Vector2 dir = Vector2.Normalize(Highroad.PRIEST - Highroad.W3);
        float   lead = SPEED * (f - W3_AT), t = Math.Clamp((f - W3_AT - 1) / 100f, 0f, 1f);
        _clasko = Highroad.W3 + dir * lead;
        _choco  = Highroad.W3 + dir * (lead - (float)(_w3 + (_gap * SPEED - _w3) * t));
        if (_run_from is Vector2 a && _run_to is Vector2 b) _tid = Vector2.Lerp(a, b, Math.Clamp((f - _run_start) / (float)_run_len, 0f, 1f));
    }

    /// <summary>Elma walks past him at +480 and shoves him along the route.</summary>
    public Sim ElmaPushes(float by) {
        To(480);
        Vector2 at = _tid, on = PriestAreas.FromStand(new(1, 0));
        for (int i = 0; i <= 10; i++) {
            _elma = at + on * (by * i / 10f - 6.4f); _run_from = _run_to = at + on * (by * i / 10f);
            Tick();
        }
        _elma = at + on * 60f; Tick();
        return this;
    }
    /// <summary>He runs to another place by the Priest in 8 frames.</summary>
    public Sim RunTo(float side, float along) {
        _run_from = _tid; _run_to = Highroad.PRIEST + PriestAreas.FromStand(new(along, side)); _run_start = (int)(Step - TrigAt); _run_len = 8;
        return this;
    }

    public Sim To(int frame) { while (Step < TrigAt + frame) Tick(); return this; }

    /// <summary>The pincer carries Tidus over the cutscene line, starting so many frames after the trigger.</summary>
    public Sim Carried(int from = 510) {
        To(from);
        _run_from = _tid; _run_to = new(560, 830); _run_start = from; _run_len = 80;
        return To(from + 85);
    }
    /// <summary>Tidus stays stuck at the Priest until the attempt is given up as failed.</summary>
    public Sim Stuck() => To(720);

    /// <summary>A soft reset and the save loaded again: he is back at the start of his road.</summary>
    public Sim Reset() {
        _racing = false; _choco = _clasko = _elma = null; _cs = START; _tid = Crusader + new Vector2(5, -5);
        Tick();
        return this;
    }

    /// <summary>During a soft reset he can show up mid-road for a frame before he is back at the start.</summary>
    public Sim MidRoad() { _cs = -200; Tick(); return this; }

    /// <summary>An encounter here.  The field takes 5 frames to move again; none of the battle counts.</summary>
    public Sim Encounter(int frames = 300) {
        long before = Step; bool racing = _racing;
        Det.Battle(1); Step += frames; Det.Battle(0); Det.Lost();   // the road loads again after a battle
        _racing = false; Wait(5); _racing = racing;
        long lost = Step - before; TalkAt += lost; TrigAt += lost;
        return this;
    }

    /// <summary>A whole setup: walk to the stop, talk, cross the trigger.</summary>
    public static Sim Setup(int stop, int talk = 26, int? run = null) => new Sim().WalkTo(stop).Talk(talk: talk).Cross(run ?? (stop == 0 ? 25 : 26));
}
