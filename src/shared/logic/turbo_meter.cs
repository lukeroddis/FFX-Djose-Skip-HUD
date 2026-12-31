// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>What a turbo did.  Skips and misses are out of the gaps between presses.</summary>
internal readonly record struct TurboCount(long Frames, long Presses, long Skips, long Misses, long Gaps) {
    public static TurboCount operator +(TurboCount a, TurboCount b) =>
        new(a.Frames + b.Frames, a.Presses + b.Presses, a.Skips + b.Skips, a.Misses + b.Misses, a.Gaps + b.Gaps);

    /// <summary>Milliseconds per press; null: no turbo seen.</summary>
    public double? Ms      => Presses > 0 ? Frames * TurboMeter.FRAME_MS / Presses : null;
    public double  SkipPct => 100.0 * Skips  / Math.Max(1, Gaps);
    public double  MissPct => 100.0 * Misses / Math.Max(1, Gaps);
}

/// <summary>
///     The turbo's real speed as the game sees it: the average time between presses of one button, counted in game frames.
///     Only steady rapid presses count (12 or more in a row, at most 4 frames apart, about 9 a second or faster), so
///     single presses and ordinary mashing stay out.
///
///     The game looks at the button once a frame and needs it up on the frame before, so it never sees more than a press
///     every 2 frames (66.7 ms): any turbo at that speed or faster looks the same.
///
///     Each press is on time (2 frames after the last), skipped a beat (3 frames: the turbo is a little slower than every
///     2 frames, so it slips a frame now and then) or came after a missed one (4 frames: a press fell between two looks
///     and the game never saw it).  Skips follow from the speed; misses mean an uneven turbo.
/// </summary>
internal sealed class TurboMeter {
    public  const double FRAME_MS  = 1001.0 / 30.0;
    private const int    MIN_GAPS  = 11, MAX_GAP = 4;
    private const double MAX_MEAN  = 3.2;      // frames per press: slower than this is a person, not a turbo

    private bool _down;
    private long _last_step = long.MinValue, _last_press = long.MinValue;
    private readonly int[] _by_length = new int[MAX_GAP + 1];   // the run under way: how many gaps were 2, 3 and 4 frames long
    private TurboCount _finished;                                // the runs before it

    /// <summary>The run under way; nothing if it does not look like a turbo (yet).</summary>
    private TurboCount Run() {
        int on_time = _by_length[2], late = _by_length[3], long_gaps = _by_length[4], gaps = on_time + late + long_gaps;
        if (gaps < MIN_GAPS) return default;
        long frames = 2L * on_time + 3L * late + 4L * long_gaps;
        // at a press every 2 frames, a gap of 4 is a press the game missed: two periods, not one long one
        // for a turbo nearer to every 3 frames it is a skip too
        long missed = on_time > late ? long_gaps : 0, presses = gaps + missed;
        return (double)frames / presses <= MAX_MEAN ? new(frames, presses, late + long_gaps - missed, missed, gaps) : default;
    }

    /// <summary>The button cannot be followed for a moment (a battle, a pause): ends the run under way, keeping its count.</summary>
    public void Break() {
        _finished = Total;
        Array.Clear(_by_length);
        _last_press = long.MinValue; _last_step = long.MinValue; _down = false;
    }

    /// <summary>Every step: is the button down?</summary>
    public void Step(long step, bool down) {
        if (step == _last_step) return;
        if (_last_step != long.MinValue && step != _last_step + 1) Break();   // frames not seen: gaps would be wrong
        // the first frame after a break only tells whether the button is down
        bool press = down && !_down && _last_step != long.MinValue;
        if (_last_press != long.MinValue && step - _last_press > MAX_GAP) { Break(); }
        if (press) {
            if (_last_press != long.MinValue) _by_length[step - _last_press]++;
            _last_press = step;
        }
        _down = down; _last_step = step;
    }

    /// <summary>Everything so far, the run under way included.</summary>
    public TurboCount Total => _finished + Run();
}
