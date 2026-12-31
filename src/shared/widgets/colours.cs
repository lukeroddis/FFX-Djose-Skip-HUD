// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>The HUD's colours that mean the same for every skip.  ImGui wants them as 0xAABBGGRR: blue and red swapped.</summary>
internal static class Col {
    // Tidus is cyan everywhere, and what the runner did best stands out in it
    public const uint TIDUS = 0xFFFFE03F, TIDUS_RUN = 0x99FFE03F, TIDUS_DIM = 0x66FFE03F;
    // good, bad, careful
    public const uint GREEN = 0xFF8AE04B, RED = 0xFF5B5BFF, YELLOW = 0xFF4AD2FF;
    // text, from bright to faint
    public const uint WHITE = 0xCCFFFFFF, GREY = 0xFFC0C0C0, DIM = 0xFF808080;
    // boxes: dark, see-through, with a light edge
    public const uint INK = 0xFF1A0D0B, BOX = 0xB01A0D0B, EDGE = 0x99FFFFFF, TRACK = 0x14FFFFFF, LOG_BOX = 0xC02A1311;

    /// <summary>A log line's colour.</summary>
    public static uint Of(LogKind k) => k switch {
        LogKind.Talk    => 0xFFFFFFFF,
        LogKind.Trigger => TIDUS,
        LogKind.Good    => GREEN,
        LogKind.Bad     => RED,
        LogKind.Warn    => YELLOW,
        _               => GREY,
    };

    /// <summary>The same colour, more see-through: a = 1 as it is, 0 gone.</summary>
    public static uint Fade(uint col, float a) => (uint)((col >> 24) * Math.Clamp(a, 0f, 1f)) << 24 | (col & 0xFFFFFF);
}

/// <summary>A piece of text: its size (before the HUD's scale) and colour.</summary>
internal readonly record struct Line(string Text, float Size, uint Col);
