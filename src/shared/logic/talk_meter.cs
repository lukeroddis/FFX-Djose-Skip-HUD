// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Which text the purple Crusader's talk is showing, read from where his script is.</summary>
internal enum TalkText { None, OneLine, TwoLine, Closed }

/// <summary>
///     Talk lengths by text.  Talk is counted as everywhere else in the HUD: from the talk to the first frame Tidus can
///     move.  The script gives the frame control comes back; Tidus moves `LEAD` frames later (first real sessions,
///     2026-12-24 and 26: 2 frames in 13 of 14 talks where he moved off, 3 in the other).
/// </summary>
internal sealed class TalkMeter {
    public const int MAX_TALK = 60;    // longer: the item talk (two texts), or nobody was pressing

    private const int LEAD = 2;

    private readonly Dictionary<int, int>[] _counts = [[], []];   // for 1-line and 2-line texts: Talk -> how often
    private TalkText _text = TalkText.None;

    /// <summary>A talk's text closed, however long it took: which text (1 or 2 lines), the talk's frame, and Talk.</summary>
    public Action<int, long, long>? Closed = null;

    /// <summary>Every step.</summary>
    /// <param name="talk">the step of the last talk (null: none)</param>
    public void Step(long step, TalkText text, long? talk) {
        if (text != TalkText.Closed) { _text = text; return; }   // None: his talk ended some other way (a reset)
        if (_text == TalkText.None) return;
        int lines = _text == TalkText.OneLine ? 1 : 2;
        _text = TalkText.None;
        if (talk is not long since || step <= since) return;
        Closed?.Invoke(lines, since, step - since + LEAD);
        if (step - since > MAX_TALK) return;
        Dictionary<int, int> counts = _counts[lines - 1];
        int length = (int)(step - since) + LEAD;
        counts[length] = counts.GetValueOrDefault(length) + 1;
    }

    /// <summary>How often each Talk came up with a text of 1 or 2 lines, shortest first.</summary>
    public (int talk, int n)[] Lengths(int lines) => [.. _counts[lines - 1].OrderBy(p => p.Key).Select(p => (p.Key, p.Value))];
}
