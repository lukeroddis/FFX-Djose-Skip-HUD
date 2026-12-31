// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>What the Log Widget shows.</summary>
internal static class LogView {
    /// <summary>The newest lines that fit in <paramref name="rows"/> rows, oldest first, padded at the top to a fixed height.</summary>
    public static List<(string text, uint col)> Lines(IReadOnlyList<LogLine> log, int rows, float width, Func<string, float> measure) {
        List<(string, uint)> lines = [];
        for (int i = log.Count - 1; i >= 0 && lines.Count < rows; i--) {
            List<string> wrapped = Wrap($"f{log[i].Frame}  {log[i].Text}", width, measure);
            for (int j = wrapped.Count - 1; j >= 0 && lines.Count < rows; j--) lines.Add((wrapped[j], Col.Of(log[i].Kind)));
        }
        while (lines.Count < rows) lines.Add(("", Col.GREY));
        lines.Reverse();
        return lines;
    }

    /// <summary>Word-wraps to a width; later lines are indented.</summary>
    public static List<string> Wrap(string text, float width, Func<string, float> measure) {
        List<string> lines = [];
        string cur = "";
        foreach (string word in text.Split(' ')) {
            string next = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && measure(next) > width) { lines.Add(cur); cur = "  " + word; }
            else cur = next;
        }
        lines.Add(cur);
        return lines;
    }
}
