// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>
///     Measures the turbo on the pad.  One meter for each of the four face buttons, so it does not matter which one talks
///     (Japanese and Western copies differ).
/// </summary>
internal sealed class TurboPad {
    private readonly TurboMeter[] _buttons = [.. Enumerable.Range(0, GameMemory.FACE_BUTTONS).Select(_ => new TurboMeter())];

    /// <summary>All four added up.</summary>
    public TurboCount Total => _buttons.Aggregate(default(TurboCount), (sum, b) => sum + b.Total);

    /// <summary>The pad cannot be followed for a moment: a battle, a pause.</summary>
    public void Break() { foreach (TurboMeter b in _buttons) b.Break(); }

    /// <summary>One game step.</summary>
    /// <param name="speed">the PC Booster's speed-up: with it on, several steps run in a frame but the pad is read once</param>
    public void Step(long step, int speed) {
        if (speed != 0) { Break(); return; }
        ushort held = FhUtil.get_at<ushort>(GameMemory.PAD_HELD);
        for (int i = 0; i < _buttons.Length; i++) _buttons[i].Step(step, (held & (GameMemory.FACE_BUTTON << i)) != 0);
    }
}
