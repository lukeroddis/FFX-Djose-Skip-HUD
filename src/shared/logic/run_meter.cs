// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>How far Tidus has run since the last encounter.  Only running counts towards the next one: standing still adds nothing.</summary>
internal sealed class RunMeter {
    private const float STILL = 0.05f;      // u in a step: less is not moving
    private const float TELEPORT = 6f;      // more than anyone runs in a step: a load

    /// <summary>In game units (u).</summary>
    public double Distance { get; private set; }
    private Vector2? _last;

    /// <returns>True if he moved.</returns>
    public bool Step(Vector2 at) {
        float moved = _last is Vector2 from ? Vector2.Distance(from, at) : 0f;
        _last = at;
        if (moved > TELEPORT) { Distance = 0; return true; }
        if (moved <= STILL) return false;
        Distance += moved;
        return true;
    }

    /// <summary>Someone pushes him while a text is open: he moves, but no encounter can come.</summary>
    public void Pushed(Vector2 at) => _last = at;

    /// <summary>An encounter, a load, another map: from the start.</summary>
    public void Reset() { Distance = 0; _last = null; }
}
