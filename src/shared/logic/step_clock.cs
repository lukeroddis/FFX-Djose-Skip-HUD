// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Everyone's places at one step, as the step clock needs them.  Each skip has its own characters.</summary>
internal interface IMoment<T> : IEquatable<T> where T : struct {
    /// <summary>Someone who walks before and during the skip has moved.</summary>
    bool Stirred(in T before);
    /// <summary>Nobody is further on than one step takes them.</summary>
    bool WithinOneStep(in T before);
}

/// <summary>
///     Counts the steps the field really runs.  The game's frame counter goes up once a frame, which is not the same:
///     the main loop can run more than one step in it, now and then when it catches up and always with the PC Booster's
///     speed-up (2 or 4 steps a frame), and the counter keeps going while the game is paused or a menu is open.
///     The mod is called after every run of the main loop, and the game says how many are still to come in the same burst.
/// </summary>
internal sealed class StepClock<T> where T : struct, IMoment<T> {
    /// <summary>What to add to the frame counter to get the step: up for steps it did not count, down for paused frames.</summary>
    public long Extra { get; private set; }
    /// <summary>Times the counter went up by more than one.</summary>
    public long Jumps { get; private set; }
    /// <summary>Frames left out because of a pause or a menu.</summary>
    public long Paused { get; private set; }

    private uint? _last;
    private int   _left, _speed;
    private bool  _fast, _live;   // this burst: the speed-up made it; the field is running (not paused)
    private int   _waiting;       // calls in this burst before anything showed that the field is running
    private T     _was;

    /// <summary>The field is not there (a battle, another map): start afresh.</summary>
    public void Lost() { _last = null; _left = _waiting = 0; _fast = _live = false; }

    /// <summary>A pause or a menu: these frames do not count.</summary>
    public void Pause(uint counter) {
        if (_last is uint last) LeaveOut(counter - last);
        _last = _last == null ? null : counter;
        _left = _waiting = 0; _fast = _live = false;
    }
    private void LeaveOut(uint frames) { if (frames < 1u << 30) { Extra -= frames; Paused += frames; } }   // more: the counter was set back

    /// <summary>After each run of the main loop.  False: the field did not move on (paused, a menu, waiting for the next frame).</summary>
    /// <param name="left">the steps still to come in this burst</param>
    /// <param name="speed">the speed-up: 0 off, 1 = x2, 2 = x4</param>
    /// <param name="menu">the game says it is paused or in a menu; believed only while nobody moves</param>
    public bool Step(uint counter, int left, int speed, bool menu, in T now) {
        bool frozen = now.Equals(_was);
        if (menu && frozen && _last != null) { Pause(counter); return false; }

        if (left is < 0 or > 64) left = 0;
        bool inside = _left > 0;
        if (!inside) { _live = _fast = false; _waiting = 0; }
        _fast |= speed != 0 || _speed != 0;   // switched off in the middle of a burst: the rest of it still runs
        _left = left; _speed = speed;

        if (_last is uint last) {
            uint d = counter - last;
            if (d == 0) {
                // with the speed-up a step counts even if nobody moved, but only in a burst that is not paused
                bool stirred = now.Stirred(_was);
                if (!stirred && !(_fast && (inside || left > 0))) return false;
                if (!stirred && !_live) { _waiting++; return false; }
                Extra++;
            }
            else if (d > 1) {
                Jumps++;
                if (d > 3 && now.WithinOneStep(_was)) LeaveOut(d - 1);   // the main loop stood still, and so did everyone: a pause too
            }
        }
        Extra += _waiting; _waiting = 0;
        _live = true; _last = counter; _was = now;
        return true;
    }
}
