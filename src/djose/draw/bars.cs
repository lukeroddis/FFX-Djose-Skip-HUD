// SPDX-License-Identifier: MIT

namespace DjoseHud;

public sealed unsafe partial class DjoseHudModule {
    private const float VERDICT_Y = 180f;   // under the Crusader bar and its outside labels

    /// <summary>The verdict under the bars, wrapped to the box.</summary>
    private static List<Line> verdict_lines(BarsView view, float k) {
        List<Line> lines = [];
        foreach (Line v in view.Verdict)
            foreach (string l in LogView.Wrap(v.Text, 416f * k, s => Paint.Measure(s, v.Size * k).X)) lines.Add(v with { Text = l });
        return lines;
    }
    private static float verdict_height(List<Line> lines) => VERDICT_Y + lines.Sum(l => l.Size * 1.3f) + 8f;

    /// <summary>The room to keep for the bars, at normal size: four lines of verdict, or more if it is longer.</summary>
    private static float bars_height(BarsView? view) => Math.Max(280f, view == null ? 0f : verdict_height(verdict_lines(view, 1f)));

    /// <summary>The frame bars, 200 frames across, drawn up from the box's bottom-left corner: its height changes.</summary>
    private static void draw_bars(ImDrawListPtr dl, Vector2 at, float k, BarsView view) {
        float w = 440f * k, bx = at.X + 14f * k, bw = w - 28f * k, px = bw / 200f, bh = 26f * k;
        float t_small = 15f * k, t_mid = 17f * k, t_big = 24f * k, t_mark = 13f * k;

        List<Line> lines = verdict_lines(view, k);
        float h = (lines.Count == 0 ? 176f : verdict_height(lines)) * k;
        at = new(at.X, at.Y - h);
        Paint.Panel(dl, at, new(w, h), 14f * k);

        Paint.Text(dl, at + new Vector2(12f * k, 10f * k), $"frames from the talk: {view.Frames}", t_mid, Col.WHITE);
        if (view.Spot is string spot)   // the stop he is on, top right
            Paint.Text(dl, at + new Vector2(w - 14f * k - Paint.Measure(spot, t_big).X, 6f * k), spot, t_big, Cast.CRUSADER);

        // one bar of segments (length, colour, label): the label inside if it fits, else the number alone if that is allowed,
        // else the label under the bar
        void Bar(float y, string title, Segment[] segs, (long at, string lab)? mark, bool number_alone) {
            Paint.Text(dl, new(bx, y - 20f * k), title, t_small, Col.WHITE);
            dl.AddRectFilled(new(bx, y), new(bx + bw, y + bh), Col.TRACK);
            float x = bx;
            foreach ((long len, uint col, string lab) in segs) {
                if (len <= 0) continue;
                float sw = Math.Max(0f, Math.Min(len * px, bx + bw - x));   // 0: past the end of the bar, but its label still counts
                if (sw > 0) {
                    dl.AddRectFilled(new(x, y), new(x + sw, y + bh), col);
                    dl.AddRectFilled(new(x + sw - 1f, y), new(x + sw + 0.5f, y + bh), Col.INK);   // thin gap between segments
                }
                string num = lab.Split(' ')[^1];
                float  tw  = Paint.Measure(lab, t_small).X, nw = Paint.Measure(num, t_small).X;
                string? show = tw + 8f * k <= sw ? lab : number_alone && nw + 6f * k <= sw ? num : null;
                if (show != null) {
                    Vector2 ts = Paint.Measure(show, t_small);
                    Paint.Text(dl, new(x + (sw - ts.X) / 2f, y + (bh - ts.Y) / 2f), show, t_small, Col.INK);
                }
                else if (lab.Length > 0) {   // no room inside: the label just under the bar, kept inside the box
                    Vector2 ls = Paint.Measure(lab, t_mark);
                    float lx = Math.Clamp(x + sw / 2f - ls.X / 2f, bx, bx + bw - ls.X);
                    if (mark == null || lx + ls.X < bx + mark.Value.at * px - Paint.Measure(mark.Value.lab, t_mark).X - 6f * k)
                        Paint.Text(dl, new(lx, y + bh + 3f * k), lab, t_mark, Col.WHITE);
                }
                x += sw;
            }
            if (mark is (long m, string ml)) {   // dashed line: where the Hold has to end
                float mx = bx + m * px;
                for (float yy = y - 4f * k; yy < y + bh + 4f * k; yy += 7f * k)
                    dl.AddLine(new(mx, yy), new(mx, Math.Min(yy + 4f * k, y + bh + 4f * k)), 0xFFFFFFFF, 1.5f);
                Vector2 ms = Paint.Measure(ml, t_mark);
                Paint.Text(dl, new(Math.Max(bx, mx - ms.X), y + bh + 3f * k), ml, t_mark, Col.WHITE);
            }
        }

        Bar(at.Y + 56f * k, view.Tidus.Length > 3 ? "Tidus: Talk + Run + Pause, then the Hold" : "Tidus: Talk + Run, then the chocobo is held", view.Tidus, view.Target, true);
        Bar(at.Y + 120f * k, "Crusader: Pray + Spin + Stay", view.Crusader, null, false);   // a Spin rarely fits: always say so in full

        float ry = at.Y + VERDICT_Y * k;
        foreach (Line l in lines) { Paint.Text(dl, new(at.X + 12f * k, ry), l.Text, l.Size * k, l.Col); ry += l.Size * k * 1.3f; }
    }
}
