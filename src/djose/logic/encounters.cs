// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>
///     How likely an encounter is on the Djose Highroad.  Only the distance run since the last one counts: how many came
///     before it, or how long the last one took, makes no difference (879 logged encounters, 2026-12-31).
/// </summary>
internal static class EncounterRisk {
    // Fitted to those: none before SAFE, then the chance per u grows steadily.  Within 4 % of the logs everywhere
    public const double SAFE = 204;
    private const double GROWTH = 5.83e-5;
    /// <summary>One in four has come by now, and half of them by 360.</summary>
    public const double LIKELY = 300;

    private const double SPEED = 1.88;    // u Tidus runs in a step
    private const int    STOPPING = 4;    // steps a stop costs on top of the wait: slowing down and setting off again
    /// <summary>He stopped on purpose, or long enough to look like it.</summary>
    public const int     A_WAIT = 3;

    /// <summary>The first step after the trigger when an encounter no longer hits his prayer or the chocobo at W1.</summary>
    public static int ClearAt(string spot) => Corners.Dangers(spot)[0].to + 1;

    /// <summary>
    ///     The chance that a later one comes while they turn at W2 or W3.  It is about the same however far he had run and
    ///     however long he waited: the distance has started again by then, or is long enough for one at any moment.
    /// </summary>
    public static double AtW2OrW3(string spot) => spot == "X-1" ? 0.097 : 0.07;

    /// <summary>
    ///     The chance that an encounter ruins the skip with the right Hold: during his prayer, or while they turn at W1, W2 or W3.
    ///     The prayer and W1, checked against 198 logged attempts, people and automated tests: it said 47 % on average, and 48 % were hit.
    /// </summary>
    /// <param name="run">u since the last encounter, at the trigger</param>
    /// <param name="wait">steps he stands still after it</param>
    public static double Ruins(double run, int wait, string spot) {
        double more = Math.Max(0, ClearAt(spot) - wait - (wait >= A_WAIT ? STOPPING : 0)) * SPEED;
        static double Sum(double u) => GROWTH * Math.Pow(Math.Max(0, u - SAFE), 2) / 2;
        return 1 - Math.Exp(Sum(run) - Sum(run + more)) * (1 - AtW2OrW3(spot));
    }
}

/// <summary>What the Encounter Widget draws from.</summary>
/// <param name="On">encounters are switched on in the game</param>
/// <param name="Run">u run since the last encounter, or since the save was loaded</param>
/// <param name="ToTrigger">u from Tidus to the trigger</param>
/// <param name="AtTrigger">Run when he crossed the trigger; null: not yet</param>
/// <param name="Wait">steps he stood still after it, while an encounter could still ruin the Hold or W1</param>
/// <param name="Frame">frames since the trigger; null: not yet</param>
/// <param name="Came">when encounters came, in frames after the trigger</param>
internal readonly record struct EncounterState(bool On, double Run, double ToTrigger, double? AtTrigger, int Wait, string Spot, long? Frame = null, long[]? Came = null);

/// <summary>Follows the distance to the next encounter through an attempt.</summary>
internal sealed class EncounterWatch {
    /// <summary>The game's own switch (the PC Booster).  Nothing is counted while they are off.</summary>
    public bool On;
    /// <summary>For the sessions file: u at each trigger, and the wait after it.</summary>
    public readonly List<double> Runs = [];
    public readonly List<int>    Waits = [];

    private readonly RunMeter _run = new();
    private Vector2 _tidus;
    private double? _at_trigger;
    private int     _wait;
    private bool    _stood;      // in the last step: counted once the next one shows that it was not a pause
    private string  _spot = "X";
    private long?   _frame;
    private readonly List<long> _came = [];
    private bool    _waiting;    // between the trigger and the moment an encounter no longer hits the Hold or W1

    public double Run => _run.Distance;
    public EncounterState State(string? spot) =>
        new(On, Run, Vector2.Distance(_tidus, Geometry.Nearest(Highroad.TRIGGER, _tidus)), _at_trigger, _wait, _at_trigger == null ? spot ?? "X" : _spot, _frame, [.. _came]);

    /// <summary>One game step.</summary>
    /// <param name="after_trigger">steps since the trigger, without one for each pause; null: before it</param>
    /// <param name="talking">the Priest's text is open: he can be pushed along, but no encounter can come</param>
    /// <returns>The wait in steps, once, when it is over.</returns>
    public int? Step(Vector2 tidus, long? after_trigger, bool talking = false) {
        _tidus = tidus;
        CountStood();
        if (!On) { _run.Reset(); _waiting = false; return null; }
        if (after_trigger is long f && _at_trigger != null) _frame = f;
        if (talking) { _run.Pushed(tidus); return null; }
        bool moved = _run.Step(tidus);
        if (!_waiting || after_trigger is not long n || n < 1) return null;
        if (n >= EncounterRisk.ClearAt(_spot)) return WaitOver();
        _stood = !moved;
        return null;
    }

    /// <summary>
    ///     The game was paused.  Nobody moved in the step before it, the chocobo neither, so it was no wait: the danger ends a
    ///     step later, and Tidus has run just as far by then.
    /// </summary>
    public void Paused() => _stood = false;
    private void CountStood() { if (_stood) _wait++; _stood = false; }

    public void Trigger(string spot) {
        _spot = spot; _wait = 0; _stood = false; _at_trigger = null; _frame = null; _came.Clear();
        if (!On) return;
        _at_trigger = Run; _waiting = true;
        Runs.Add(Run);
    }

    /// <summary>When an encounter came, in frames after the trigger.</summary>
    public void Came(long frame) { if (_at_trigger != null) _came.Add(frame); }

    /// <summary>An encounter: the distance starts again.</summary>
    /// <returns>The wait in steps, if it was still going.</returns>
    public int? Encounter() { _run.Reset(); return _waiting ? WaitOver() : null; }

    /// <summary>The map is gone, or loads again, as after every battle: only the distance starts again.</summary>
    public void Lost() => _run.Reset();

    /// <summary>A new attempt.</summary>
    public void Restart() { _run.Reset(); _at_trigger = null; _wait = 0; _stood = false; _waiting = false; _frame = null; _came.Clear(); }

    private int WaitOver() { CountStood(); _waiting = false; Waits.Add(_wait); return _wait; }
}
