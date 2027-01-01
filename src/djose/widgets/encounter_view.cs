// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What the Encounter Widget shows.</summary>
/// <param name="Fill">how much of the bar is full, 0 to 1</param>
/// <param name="Word">how likely the next one is, in its colour</param>
/// <param name="Cells">the line under the bar</param>
internal sealed record EncounterView(string Head, float Fill, string Word, uint Col, (string text, uint col)[] Cells) {
    /// <summary>The bar's end, in u: hardly any encounter takes longer.</summary>
    public const double FULL = 500;
    /// <summary>The bar's parts, from 0 to 1: where each ends, and its colour.</summary>
    public static readonly (float to, uint col)[] ZONES =
        [((float)(EncounterRisk.SAFE / FULL), SkipHud.Col.GREEN), ((float)(EncounterRisk.LIKELY / FULL), SkipHud.Col.YELLOW), (1f, SkipHud.Col.RED)];
    private static readonly string[] WORDS = ["safe for now", "possible", "likely"];

    private static readonly int[] WAITS = [15, 30];   // steps: about what people do, and the most there is time for
    private const double NEAR = 150;   // u from the trigger: further away, the risk says nothing yet

    public static EncounterView From(in EncounterState s) {
        if (!s.On) return new("Encounters are off", 0f, "", SkipHud.Col.GREY, [("Switch them on to see your risk", SkipHud.Col.GREY)]);
        float fill = (float)Math.Clamp(s.Run / FULL, 0, 1);
        int zone = s.Run < EncounterRisk.SAFE ? 0 : s.Run < EncounterRisk.LIKELY ? 1 : 2;
        return new($"Since encounter: {s.Run:F0} u", fill, WORDS[zone], ZONES[zone].col, Under(s));
    }

    private static (string, uint)[] Under(in EncounterState s) {
        if (s.AtTrigger is double at) return [($"Trigger at {at:F0} u", SkipHud.Col.WHITE), ($"Wait {s.Wait}", SkipHud.Col.TIDUS), Risk("Risk", at, s.Wait, s.Spot)];
        if (s.ToTrigger > NEAR) return [("Risk: shown near the Crusader", SkipHud.Col.GREY)];
        double then = s.Run + s.ToTrigger;
        string spot = s.Spot;
        return [Risk("Risk", then, 0, spot), .. WAITS.Select(w => Risk($"wait {w}:", then, w, spot))];
    }

    private static (string, uint) Risk(string what, double run, int wait, string spot) {
        double p = EncounterRisk.Ruins(run, wait, spot);
        return ($"{what} {Math.Min(99, 100 * p):F0}%", p < 0.25 ? SkipHud.Col.GREEN : p < 0.45 ? SkipHud.Col.YELLOW : SkipHud.Col.RED);
    }
}
