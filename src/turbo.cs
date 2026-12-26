// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The turbo and dialogue widget's numbers.  No game access here, so tools/replay can run it on logged data. */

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
    private readonly int[] _g = new int[MAX_GAP + 1];   // gaps in the run so far, by length in frames
    private long _frames, _presses, _skips, _misses, _gaps;   // finished runs

    private (long frames, long n, long skips, long misses, long gaps)? run() {
        int gaps = _g[2] + _g[3] + _g[4];
        if (gaps < MIN_GAPS) return null;
        long f = 2L * _g[2] + 3L * _g[3] + 4L * _g[4];
        // at a press every 2 frames, a gap of 4 is a press the game missed: two periods, not one long one
        long n = gaps + (_g[2] > _g[3] ? _g[4] : 0);
        long miss = n - gaps;   // for a turbo nearer to every 3 frames a gap of 4 is a skip too
        return (double)f / n <= MAX_MEAN ? (f, n, _g[3] + _g[4] - miss, miss, gaps) : null;
    }

    public void Break() {
        (_frames, _presses, _skips, _misses, _gaps) = Total;
        Array.Clear(_g);
        _last_press = long.MinValue; _last_step = long.MinValue; _down = false;
    }

    public void Step(long step, bool down) {
        if (step == _last_step) return;
        if (_last_step != long.MinValue && step != _last_step + 1) Break();   // frames not seen: gaps would be wrong
        // the first frame after a break only tells whether the button is down
        bool press = down && !_down && _last_step != long.MinValue;
        if (_last_press != long.MinValue && step - _last_press > MAX_GAP) { Break(); }
        if (press) {
            if (_last_press != long.MinValue) _g[step - _last_press]++;
            _last_press = step;
        }
        _down = down; _last_step = step;
    }

    /// <summary>Everything so far, the run under way included.  Skips and misses are out of gaps.</summary>
    public (long frames, long presses, long skips, long misses, long gaps) Total => run() is var (f, n, s, m, g)
        ? (_frames + f, _presses + n, _skips + s, _misses + m, _gaps + g) : (_frames, _presses, _skips, _misses, _gaps);
    public void Reset() { Array.Clear(_g); _frames = _presses = _skips = _misses = _gaps = 0; _last_press = _last_step = long.MinValue; _down = false; }
}

/// <summary>Which text the purple Crusader's talk is showing, read from where his script is.</summary>
internal enum TalkText { None, OneLine, TwoLine, Closed }

/// <summary>The turbo and dialogue numbers: ms per press (null: no turbo seen yet), skipped and missed beats in percent, how
/// often each Talk length came up, and how often the Crusader walked on none, one, or two or more stops between talks.</summary>
internal readonly record struct TurboStats(double? Ms, double SkipPct, double MissPct, (int talk, int n)[] One, (int talk, int n)[] Two, int[] Steps);

/// <summary>
///     Talk lengths by text.  Talk is counted as everywhere else in the HUD: from the talk to the first frame Tidus can
///     move.  The script gives the frame control comes back; Tidus moves `LEAD` frames later (first real sessions,
///     2026-12-24 and 26: 2 frames in 13 of 14 talks where he moved off, 3 in the other).
/// </summary>
internal sealed class TalkMeter {
    public const int MAX_TALK = 60;    // longer: the item talk (two texts), or nobody was pressing

    private readonly Dictionary<int, int>[] _n = [[], []];   // frames from the talk to control coming back -> count
    private TalkText _text = TalkText.None;

    public const int LEAD = 2;
    /// <summary>A talk's text closed, however long it took: which text (1 or 2 lines), the talk's frame, and Talk.</summary>
    public Action<int, long, long>? Closed;

    /// <param name="talk">the frame of the last talk (null: none)</param>
    public void Step(long step, TalkText text, long? talk) {
        if (text is TalkText.OneLine or TalkText.TwoLine) _text = text;
        else if (text == TalkText.Closed && _text != TalkText.None) {
            int which = _text == TalkText.OneLine ? 0 : 1;
            _text = TalkText.None;
            if (talk is long tc && step > tc) Closed?.Invoke(which + 1, tc, step - tc + LEAD);
            if (talk is long t && step - t is > 0 and <= MAX_TALK) {
                int c = (int)(step - t);
                _n[which][c] = _n[which].GetValueOrDefault(c) + 1;
            }
        }
        else if (text == TalkText.None) _text = TalkText.None;   // his talk ended some other way (a reset)
    }

    public (int talk, int n)[] Lengths(int lines) => [.. _n[lines - 1].OrderBy(p => p.Key).Select(p => (p.Key + LEAD, p.Value))];
    public void Reset() { _n[0].Clear(); _n[1].Clear(); }
}
