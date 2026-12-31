// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>
///     Where the parts of the Crusader's talk script are, looked up in the loaded script itself, and from that which text
///     his talk is showing.  All places are byte offsets into the script's code.
/// </summary>
/// <param name="Control">just past the call that gives Tidus back to the player</param>
internal readonly record struct TalkScript(uint TwoLines, uint OneLine, uint OneLineEnd, uint Control, uint Stop) {
    public const int ENTRY = 2;   // his talk script, in the table of entry points
    private const int J_CHOICE = 0, J_END = 1, J_TWO = 2, J_ONE = 0xC;   // the places it jumps to, in the jump table
    private const uint LONGEST = 0x1000;

    /// <summary>The tables are long enough to hold a talk script.  False: another map's script.</summary>
    public static bool Fits(ReadOnlySpan<uint> entries, ReadOnlySpan<uint> jumps) => entries.Length > ENTRY + 1 && jumps.Length > J_ONE;

    /// <summary>Null if the script does not look as expected.</summary>
    /// <param name="code">reads one byte of the script's code; only asked for places inside the talk script</param>
    public static TalkScript? Find(ReadOnlySpan<uint> entries, ReadOnlySpan<uint> jumps, Func<uint, byte> code) {
        uint start = entries[ENTRY], stop = entries[ENTRY + 1];
        uint two = jumps[J_TWO], one = jumps[J_ONE], choice = jumps[J_CHOICE], end = jumps[J_END];
        bool in_order = start < two && two < one && one < choice && choice < end && end < stop && stop - start < LONGEST;
        if (!in_order) return null;
        for (uint p = end; p + 3 <= stop; p++)   // the call: D8 5D 00
            if (code(p) == 0xD8 && code(p + 1) == 0x5D && code(p + 2) == 0) return new(two, one, choice, p + 3, stop);
        return null;
    }

    /// <summary>Which text shows while the script stands here.</summary>
    public TalkText At(long place) =>
        place >= Control  && place < Stop       ? TalkText.Closed
      : place >= OneLine  && place < OneLineEnd ? TalkText.OneLine
      : place >= TwoLines && place < OneLine    ? TalkText.TwoLine
      : TalkText.None;
}
