// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What the Encounter Widget shows.</summary>
/// <param name="Fill">how much of the bar is full, 0 to 1</param>
/// <param name="Word">how likely the next one is, in its colour</param>
/// <param name="Cells">the line under the bar</param>
/// <param name="Race">the strip from the trigger to the Priest</param>
internal sealed record EncounterView(string Head, float Fill, string Word, uint Col, (string text, uint col)[] Cells, RaceStrip Race) {
    /// <summary>The bar's end, in u: hardly any encounter takes longer.</summary>
    public const double FULL = 500;
    /// <summary>The bar's parts, from 0 to 1: where each ends, and its colour.</summary>
    public static readonly (float to, uint col)[] ZONES =
        [((float)(EncounterRisk.SAFE / FULL), SkipHud.Col.GREEN), ((float)(EncounterRisk.LIKELY / FULL), SkipHud.Col.YELLOW), (1f, SkipHud.Col.RED)];
    private static readonly string[] WORDS = ["safe for now", "possible", "likely"];

    private static readonly int[] WAITS = [15, 30];   // steps: about what people do, and the most there is time for
    private const double NEAR = 150;   // u from the trigger: further away, the risk says nothing yet

    public static EncounterView From(in EncounterState s) {
        if (!s.On) return new("Encounters are off", 0f, "", SkipHud.Col.GREY, [("Switch them on to see your risk", SkipHud.Col.GREY)], RaceStrip.From(s));
        float fill = (float)Math.Clamp(s.Run / FULL, 0, 1);
        int zone = s.Run < EncounterRisk.SAFE ? 0 : s.Run < EncounterRisk.LIKELY ? 1 : 2;
        return new($"Since encounter: {s.Run:F0} u", fill, WORDS[zone], ZONES[zone].col, Under(s), RaceStrip.From(s));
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

/// <summary>The race from the trigger to the Priest as a strip: where an encounter ruins the skip, and where they came.  All from 0 to 1.</summary>
/// <param name="Dangers">his prayer with W1, W2 and W3</param>
/// <param name="Now">how far the race is; null: not started</param>
/// <param name="Came">the encounters, and whether each came in one of the dangers</param>
internal sealed record RaceStrip((float from, float to, string label)[] Dangers, float? Now, (float at, bool bad)[] Came) {
    /// <summary>Frames after the trigger: Clasko is at the Priest.</summary>
    public const float END = 515;

    public static RaceStrip From(in EncounterState s) {
        static float At(float frame) => Math.Clamp(frame / END, 0f, 1f);
        var dangers = Corners.Dangers(s.Spot);
        return new([.. dangers.Select(d => (At(d.from - 1), At(d.to), d.what))], s.On && s.Frame is long now ? At(now) : null,
                   [.. (s.Came ?? []).Select(c => (At(c - 0.5f), dangers.Any(d => c >= d.from && c <= d.to)))]);
    }
}
