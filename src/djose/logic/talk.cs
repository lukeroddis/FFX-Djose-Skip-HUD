// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What the frame bars need, from the last talk: everything in game steps, null while not known yet.</summary>
/// <param name="TalkAt">the step of the talk</param>
/// <param name="Talk">how long the Talk was: until Tidus could move</param>
/// <param name="ToRelease">from the talk to his release: Pray + Spin + Stay</param>
/// <param name="TalkUnknown">nothing showed when the text closed: Talk is a guess</param>
/// <param name="Still">Tidus is not on his way to the trigger</param>
internal readonly record struct BarsState(long TalkAt, long Now, long? Talk, long? Run, long? Hold, long? ToRelease, int Stay,
                                          string Spot, string? Result, bool ResultGood, bool TalkUnknown, bool Still, int Pauses = 0);

/// <summary>The last talk to the Crusader, and what came after it.  Lengths are in steps from the talk.</summary>
/// <param name="step">the step he was talked to</param>
/// <param name="along">how far along his road he stood</param>
/// <param name="stay">1 if he had not walked on since the talk before, else 0</param>
/// <param name="tidus">where Tidus stood</param>
internal sealed class Talk(long step, double along, int stay, Vector2 tidus) {
    private const int   GIVE_UP     = 45;     // no sign of the text closing by then: Talk is unknown
    private const int   LONGEST     = 70;     // a sign later than this belongs to something else
    private const int   FIRST_SIGN  = 15;     // no text closes earlier than this
    private const int   MOVE_WITHIN = 3;      // Tidus moving this soon after the text closed: his move is the end of Talk
    private const int   LONGEST_RUN = 40;
    private const float MOVED       = 0.3f;   // u in a step

    public long Step = step;   // moves up after a battle, whose frames do not count
    public readonly double Along = along;
    public readonly string Spot  = Highroad.SpotName(along);
    public readonly int    Stay  = stay;

    public long?   FirstMove;   // Tidus's first move: the Talk the log gives
    public long?   Run, Hold, ToRelease;
    public int     Pauses;      // during this Hold
    public string? Result;
    public bool    ResultGood;

    // The signs that the text has closed.  In the game the Crusader's script says it exactly (TextClosed).  Without the
    // script (old recordings, or it could not be read) it is a guess: the game reads the talk button again, or Tidus moves.
    public  long? TextClosed;
    private long? _button_read, _moved_off;

    /// <summary>Until the trigger, every step: looks for Tidus's first move and for signs that the text has closed.</summary>
    /// <param name="exact">the script says when the text closes, so there is no guessing</param>
    public void WatchTidus(long now, Vector2 was, Vector2 at, int button, bool exact) {
        long since = now - Step;
        if (since >= FIRST_SIGN) {
            if (button != 0) _button_read ??= since;
            if ((!exact || TextClosed != null) && Vector2.Distance(at, tidus) > MOVED) _moved_off ??= since;
        }
        if (Vector2.Distance(at, was) > MOVED) FirstMove ??= since;
    }

    public BarsState Bars(long now, bool exact) {
        long since = now - Step;
        long? length = Run != null ? FirstMove : exact ? Length(TextClosed) : Length(_button_read <= LONGEST ? _button_read : null)
                                                                             ?? (_moved_off <= LONGEST ? _moved_off : null);
        bool unknown = Run == null && !exact && length == null && since > GIVE_UP;
        if (unknown) length = GIVE_UP;
        // off to the trigger, not just shuffling (a nudge to the next stop leaves the Run segment empty)
        bool running = !unknown && _moved_off <= length + MOVE_WITHIN && since - _moved_off <= LONGEST_RUN;
        return new(Step, now, length, Run, Hold, ToRelease, Stay, Spot, Result, ResultGood, unknown, Run == null && !running, Pauses);
    }
    /// <summary>Talk from the frame the text closed: up to Tidus's move if he moved at once, else that frame.</summary>
    private long? Length(long? closed) => _moved_off <= closed + MOVE_WITHIN ? _moved_off : closed;
}
