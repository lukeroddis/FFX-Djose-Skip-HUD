// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>The game's ids for the characters that matter here.</summary>
internal static class Characters {
    public const ushort TIDUS    = 0x0001;
    public const ushort CRUSADER = 0x2082;   // the purple Crusader, who holds the chocobo
    public const ushort CHOCOBO  = 0x5033;
    public const ushort CLASKO   = 0x20E5;
    public const ushort ELMA     = 0x20E4;
    public const ushort PRIEST   = 0x206E;
}

/// <summary>Everyone's place at one game step, as (x, z) on the ground.  Null: not on the road at the moment.</summary>
/// <param name="CrusaderFacing">which way the Crusader faces, in radians as the game counts them</param>
internal readonly record struct Positions(Vector2 Tidus, Vector2 Crusader, float CrusaderFacing,
                                          Vector2? Chocobo, Vector2? Clasko, Vector2? Elma) : IMoment<Positions> {
    private const float A_STEP = 3f;   // the chocobo is the fastest, 2.6 u

    public bool Stirred(in Positions before) =>
        Vector2.Distance(Tidus, before.Tidus) > 0.05f || Vector2.Distance(Crusader, before.Crusader) > 0.05f;

    public bool WithinOneStep(in Positions before) =>
        Near(Tidus, before.Tidus) && Near(Crusader, before.Crusader) && Near(Chocobo, before.Chocobo) && Near(Clasko, before.Clasko) && Near(Elma, before.Elma);
    private static bool Near(Vector2? p, Vector2? q) => p is Vector2 a && q is Vector2 b ? Vector2.Distance(a, b) < A_STEP : p == q;
}
