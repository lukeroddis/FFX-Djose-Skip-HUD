// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>Draws the log, bottom right, like a terminal: newest at the bottom.</summary>
internal static class LogWidget {
    /// <param name="font">the text size</param>
    /// <param name="most_lines">as the runner set it</param>
    /// <param name="width_pct">of the screen, as the runner set it</param>
    /// <param name="left">the left side's widgets end here: the log stays clear of them</param>
    /// <returns>The first line's top edge.</returns>
    public static float Draw(ImDrawListPtr dl, Vector2 display, float font, LogLine[] log, int most_lines, float width_pct, float left) {
        ImGui.PushFont(null, font);
        float line_h = ImGui.GetTextLineHeightWithSpacing(), width = Math.Min(display.X * width_pct / 100f, display.X - 32f - left);
        int most = Math.Min(most_lines, (int)(display.Y * 0.45f / line_h));   // leaves room for the map
        List<(string text, uint col)> lines = LogView.Lines(log, most, width, s => ImGui.CalcTextSize(s).X);
        Vector2 pos = new(display.X - 24f - width, display.Y - 16f - lines.Count * line_h);
        Vector2 tl = pos - new Vector2(8f, 6f), br = pos + new Vector2(width + 8f, lines.Count * line_h + 6f);
        dl.AddRectFilled(tl, br, Col.LOG_BOX, 6f);
        dl.AddRect      (tl, br, Col.TIDUS, 6f);
        Paint.Boxes?.Add((tl, br));
        for (int i = 0; i < lines.Count; i++) Paint.Text(dl, pos + new Vector2(0f, i * line_h), lines[i].text, font, lines[i].col, true);
        ImGui.PopFont();
        return pos.Y;
    }
}
