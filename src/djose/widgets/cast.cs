// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>The Djose characters' colours, the same in every widget (and on the website).  Tidus: Col.TIDUS.</summary>
internal static class Cast {
    public const uint CHOCOBO = Col.YELLOW, CLASKO = Col.GREEN, ELMA = Col.RED, PRIEST = 0xFFC8E6F0,
                      CRUSADER = 0xFFFF8BC5, CRUSADER_SPIN = 0x99FF8BC5, CRUSADER_STAY = 0x55FF8BC5,
                      ELMA_PUSH = 0xFFFF9A5B;   // blue: her red would say do not stand here

    /// <summary>The session chart's slices, in the order of Outcome.</summary>
    public static readonly uint[] OUTCOMES = [Col.GREEN, Col.YELLOW, 0xFF3D8AFF /* orange */, PRIEST, 0xFFFF8C5B /* blue */, 0xFFA0A0A0, 0xFF606060];
}
