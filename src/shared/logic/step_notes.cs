// SPDX-License-Identifier: MIT

namespace SkipHud;

/* Lines for the log file about how the game ran.  They explain the numbers when somebody reports a problem. */

/// <summary>One line for every pause or menu: how long, how much was left out, and which flags were on.</summary>
internal sealed class PauseNote(Action<string> write) {
    /// <summary>The pause's flag.  The others are the triangle menu and one more the game checks with them.</summary>
    public const int PAUSE = 1 << 1;

    private int  _flags;         // seen since it began; 0: not paused
    private uint _since;
    private long _paused_before, _counted;

    /// <summary>Every run of the main loop.</summary>
    /// <param name="flags">one bit for each of the game's menu flags that is on</param>
    /// <param name="counted">the field moved on all the same</param>
    /// <param name="paused">all the frames left out so far</param>
    /// <returns>True when a pause has just ended.  Not for the menus: those cost the race nothing.</returns>
    public bool Step(uint counter, int flags, bool counted, long paused) {
        if (flags != 0) {
            if (_flags == 0) { _since = counter; _paused_before = paused; _counted = 0; }
            _flags |= flags;
            if (counted) _counted++;
            return false;
        }
        if (_flags == 0) return false;
        write($"f{counter}  paused since f{_since}: {paused - _paused_before} frames left out, {_counted} counted (flags {_flags})");
        bool was_pause = (_flags & PAUSE) != 0;
        _flags = 0;
        return was_pause;
    }
}

/// <summary>When the PC Booster's speed-up goes on and off, and how many steps were counted meanwhile.  It should be 2 or 4 a frame.</summary>
internal sealed class SpeedNote(Action<string> write) {
    private int  _speed;
    private long _since_step;
    private uint _since;

    /// <param name="speed">0 off, 1 = x2, 2 = x4</param>
    public void Step(uint counter, long step, int speed) {
        if (speed == _speed) return;
        if (_speed != 0) write($"f{counter}  speed-up x{1 << _speed} until here: {step - _since_step} steps in {counter - _since} frames");
        if (speed != 0) write($"f{counter}  speed-up x{1 << speed} from here");
        _speed = speed; _since_step = step; _since = counter;
    }
}
