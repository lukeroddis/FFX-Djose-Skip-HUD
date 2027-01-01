// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>Why an attempt failed: for the chart, in a few words, and in full.</summary>
internal readonly record struct FailReason(Outcome Outcome, string Why, string Details);

/// <summary>One attempt, from the trigger on: what is known about its Hold, its race and its encounters.</summary>
/// <param name="trigger">the step Tidus crossed the trigger</param>
/// <param name="field">the same in field frames, which leave battles out</param>
/// <param name="spot">the stop the Crusader was last talked to on</param>
internal sealed class Attempt(long trigger, long field, string spot) {
    private const double CARRIED_ON = 26;   // u from the Priest: further than this at the end hints at a Hold that was too long

    public readonly string Spot = spot;
    public readonly long   TriggerField = field;
    public long  Trigger = trigger;   // moves up after a battle, whose frames do not count
    public long? Release;
    public int     PausesInHold;         // the runners set off this many frames later than the Hold says
    /// <summary>The Hold as the race feels it: a frame less for each pause.</summary>
    public long? Hold;

    // ---- the race ----
    public readonly W3Pass     W3     = new();
    public readonly Pincer     Pincer = new();
    public readonly PriestSpot Stand  = new();
    /// <summary>When Tidus had stood still by the Priest long enough to count as arrived.</summary>
    public long?    Arrived;
    public int      Still;
    /// <summary>His last place within 200 u of the Priest: a reset teleports him away.</summary>
    public Vector2? LastNearPriest;

    // ---- encounters ----
    public int     Battles;              // each one puts everyone back a frame, which the count does not show
    public long?   ResumedAt;            // when the field moved again after the last one
    public bool    EncounterInPrayer;
    public int?    EncounterAfterRelease;   // this many frames after his release, if that is when the chocobo turns at W1
    /// <summary>Every encounter after his release: frames after the trigger, and the corner it was near.</summary>
    public readonly List<(long after, string? near)> LaterEncounters = [];
    public string? EncounterInCorner;       // the corner they were in, if any

    public HoldResult? HoldResult => Hold is long h ? Holds.Result(Spot, h) : null;
    public bool        HoldIsRight => Holds.IsRight(Spot, Hold);
    /// <summary>"134, X needs 132".</summary>
    public string HoldAndNeed => Holds.NEEDED.TryGetValue(Spot, out int need) ? $"{Hold}, {Spot} needs {need}" : $"{Hold} from {Spot}";

    /// <summary>The reason it failed, most trusted first: an encounter, the Hold, W3, the pincer, where Tidus stood at the Priest, where he ended up.</summary>
    /// <param name="end_distance">how far from the Priest Tidus ended up</param>
    public FailReason WhyFailed(double end_distance) {
        FailReason reason = Reason(end_distance);
        bool unexplained_encounter = ResumedAt != null && reason.Outcome != Outcome.Encounter && EncounterAfterRelease == null;
        return unexplained_encounter ? reason with { Details = reason.Details + "; there was an encounter after the trigger" } : reason;
    }

    private FailReason Reason(double end_distance) {
        bool right = HoldIsRight, pincer_right = Pincer.Verdict == Outcome.Success;

        if (EncounterInPrayer)
            return new(Outcome.Encounter, "encounter during his prayer", "it released him early, so the Hold was too short");
        if (EncounterAfterRelease is int after && right)
            return new(Outcome.Encounter, "encounter after his release", $"Hold {Hold} was right, but it came {after} frames after his release and shifted the race");
        if (EncounterInCorner is string corner && right && !pincer_right)
            return new(Outcome.Encounter, $"encounter in the corner at {corner}", $"Hold {Hold} was right, but the encounter disturbed their turn and shifted the race");

        if (WrongHold() is FailReason hold) return hold;
        if (right && LaterEncounters.Count > 0 && !pincer_right && Pincer.Gap is int off)   // even a frame off: without an encounter it is always right
            return RaceWentWrong(Outcome.Other, $"the chocobo passed the Priest {Pincer.Order(off)} Clasko");
        if (W3.Verdict is Outcome w3 && Outcomes.IsWrongHold(w3) && !W3.JustAfterBattle)
            return RaceWentWrong(w3, W3.ChocoboFirst ? "the chocobo reached W3 first" : FormattableString.Invariant($"the chocobo was {W3.Behind} u behind Clasko at W3"));
        if (Pincer.Verdict is Outcome pincer && Outcomes.IsWrongHold(pincer))
            return RaceWentWrong(pincer, $"the chocobo passed the Priest {Pincer.Order(Pincer.Gap!.Value)} Clasko");

        if (Stand.NotTalking && Pincer.Gap > 0)
            return new(Outcome.PriestPosition, "Priest position", "Tidus was not talking to the Priest when they came" + (pincer_right ? "; the pincer was timed right" : ""));
        if (Stand.At is Vector2 at && Pincer.Gap > 0 && PriestAreas.Judge(at, Stand.BeforeElma) is { Works: false } stand)
            return new(Outcome.PriestPosition, "Priest position", stand.Text + (Stand.BeforeElma ? " (there before Elma)" : "") + (pincer_right ? "; the pincer was timed right" : ""));
        if (pincer_right && right)
            return new(Outcome.PriestPosition, "Priest position", $"Hold {Hold} and the pincer were right, but Tidus was pushed out of it");

        const string GUESS = "a guess from where Tidus ended up";
        return end_distance > CARRIED_ON ? new(Outcome.HoldLong, "Hold too long?", GUESS) : new(Outcome.HoldShort, "Hold too short?", GUESS);
    }

    /// <summary>The Hold's own verdict, if it was wrong.</summary>
    public FailReason? WrongHold() => HoldResult is HoldResult h && Outcomes.IsWrongHold(h.Outcome) ? new(h.Outcome, h.Text, HoldAndNeed) : null;

    /// <summary>The race went as if the Hold was wrong.  If it was right, something else got in the way.</summary>
    private FailReason RaceWentWrong(Outcome looks_like, string how) {
        if (!HoldIsRight) return new(looks_like, Holds.WrongHoldText(looks_like), how);
        if (LaterEncounters.Count == 0) return new(Outcome.Other, "the race went wrong", $"Hold {Hold} was right, but {how}");
        string when = string.Join(" and ", LaterEncounters.Select(e => $"{e.after}{(e.near is string w ? $" (near {w})" : "")}"));
        return new(Outcome.Encounter, "probably an encounter", $"Hold {Hold} was right, but {how}; {(LaterEncounters.Count == 1 ? "it" : "they")} came {when} frames after the trigger");
    }
}
