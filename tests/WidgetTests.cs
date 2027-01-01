namespace DjoseHud.Tests;

/// <summary>What each widget shows.  (The drawing itself: tools/drawtest.)</summary>
public class WidgetTests {
    // ---- frame bars ----
    private static BarsState Bars(long now, long? start = 26, long? run = 25, long? hold = null, long? script = null, int stay = 0,
                                  string spot = "X", string? result = null, bool good = false, bool unknown = false, bool still = false) =>
        new(1000, 1000 + now, start, run, hold, script, stay, spot, result, good, unknown, still);
    private static string Labels(Segment[] s) => string.Join(" | ", s.Select(x => $"{x.Label}={x.Frames}"));

    [Fact]
    public void Bars_grow_frame_by_frame() {
        Assert.Equal("Talk 10=10 | Run 0=0 | Hold 0=0", Labels(BarsView.From(Bars(10, null, null, still: true))!.Tidus));
        Assert.Equal("Talk 26=26 | Run 4=4 | Hold 0=0", Labels(BarsView.From(Bars(30, 26, null))!.Tidus));
        Assert.Equal("Talk 26=26 | Run 0=0 | Hold 0=0", Labels(BarsView.From(Bars(30, 26, null, still: true))!.Tidus));   // a nudge, not the run
        BarsView v = BarsView.From(Bars(100))!;
        Assert.Equal("Talk 26=26 | Run 25=25 | Hold 49=49", Labels(v.Tidus));
        Assert.Equal("Pray 100=100 | Spin 0=0 | =0", Labels(v.Crusader));
        Assert.Equal((100L, "X", (183L, "X needs Hold 132")), (v.Frames, v.Spot, v.Target!.Value));
        Assert.Empty(v.Verdict);
    }

    [Fact]
    public void Bars_stop_at_his_release_and_give_the_verdict() {
        BarsView v = BarsView.From(Bars(400, hold: 132, script: 183, stay: 1, result: "SUCCESS", good: true))!;
        Assert.Equal("Talk 26=26 | Run 25=25 | Hold 132=132", Labels(v.Tidus));
        Assert.Equal("Pray 181=181 | =1 | Spin 1 + Stay 1=1", Labels(v.Crusader));
        Assert.Equal(v.Tidus.Sum(s => s.Frames), v.Crusader.Sum(s => s.Frames));
        Assert.Equal(["Chocobo held 132 frames (X needs 132)", "Correct Hold", "Result: SUCCESS"], v.Verdict.Select(l => l.Text));
        Assert.All(v.Verdict, l => Assert.Equal(Col.GREEN, l.Col));
    }

    [Theory]
    [InlineData("X", 133, "Hold too long")]
    [InlineData("X", 125, "Hold too short")]
    [InlineData("X-1", 137, "Hold too long")]
    [InlineData("X-1", 135, "Hold too short")]
    public void Bars_verdict_for_a_wrong_Hold(string spot, int hold, string says) {
        BarsView v = BarsView.From(Bars(400, hold: hold, spot: spot, result: "FAIL: x"))!;
        Assert.Equal(says, v.Verdict[1].Text);
        Assert.All(v.Verdict, l => Assert.Equal(Col.RED, l.Col));
    }

    [Fact]
    public void Bars_after_a_pause_in_the_Hold() {
        BarsState s = Bars(400, 23, 26, 132, 183, 1) with { Pauses = 1 };
        BarsView  v = BarsView.From(s)!;
        Assert.Equal("Talk 23=23 | Run 26=26 | Pause 1=1 | Hold 132=132", Labels(v.Tidus));
        Assert.Equal((182L, "X needs Hold 132"), v.Target!.Value);
        Assert.Equal(["Chocobo held 132 frames (X needs 132)", "Correct Hold"], v.Verdict.Select(l => l.Text));
        v = BarsView.From(s with { Now = 1100, Hold = null, ToRelease = null, Pauses = 2 })!;   // while it grows
        Assert.Equal("Talk 23=23 | Run 26=26 | Pause 2=2 | Hold 49=49", Labels(v.Tidus));
    }

    [Fact]
    public void Bars_right_Hold_can_still_fail_at_the_Priest() {
        BarsView v = BarsView.From(Bars(700, hold: 132, result: "FAIL: Priest position"))!;
        Assert.Equal([Col.GREEN, Col.GREEN, Col.RED], v.Verdict.Select(l => l.Col));
    }

    [Fact]
    public void Bars_from_a_spot_nothing_is_known_about() {
        BarsView v = BarsView.From(Bars(400, hold: 140, spot: "X-4"))!;
        Assert.Null(v.Target);
        Assert.Equal(["Chocobo held 140 frames"], v.Verdict.Select(l => l.Text));
        Assert.Null(BarsView.From(Bars(50, spot: "near X-9"))!.Spot);
    }

    [Fact]
    public void Bars_when_they_hide() {
        Assert.Null(BarsView.From(null));
        Assert.Null(BarsView.From(Bars(301, 26, null)));       // never reached the trigger
        Assert.NotNull(BarsView.From(Bars(300, 26, null)));
        Assert.NotNull(BarsView.From(Bars(301)));
        Segment talk = BarsView.From(Bars(60, 45, null, unknown: true, still: true))!.Tidus[0];
        Assert.Equal(("Talk ?", Col.TIDUS_DIM), (talk.Label, talk.Col));
    }

    // ---- session chart ----
    private static ChartView Chart(params int[] results) => ChartView.From(results, Outcomes.NAMES, Cast.OUTCOMES);

    [Fact]
    public void Chart_shows_every_kind() {
        ChartView v = Chart(5, 3, 3, 2, 1, 1, 1);
        Assert.Equal(("This session: 5/16 successes (31%)", Col.GREEN), (v.Head, v.HeadCol));
        Assert.Equal(["Success 5 (31%)", "Hold too short 3 (19%)", "Hold too long 3 (19%)", "Priest position 2 (12%)", "Encounter 1 (6%)", "Overstep 1 (6%)", "Other 1 (6%)"],
                     v.Slices.Select(s => s.Label));
        Assert.Equal(-MathF.PI / 2, v.Slices[0].From);
        for (int i = 1; i < v.Slices.Length; i++) Assert.Equal(v.Slices[i - 1].To, v.Slices[i].From);
        Assert.Equal(3 * MathF.PI / 2, v.Slices[^1].To, 0.001f);
    }

    [Fact]
    public void Chart_when_empty_or_without_a_success() {
        Assert.Equal("This session: no results yet", Chart(new int[7]).Head);
        ChartView v = Chart(0, 0, 0, 0, 2, 0, 0);
        Assert.Equal(("This session: 0/2 successes (0%)", Col.WHITE), (v.Head, v.HeadCol));
        Assert.Equal(Cast.OUTCOMES[(int)Outcome.Encounter], Assert.Single(v.Slices).Col);
    }

    [Fact]
    public void Every_kind_has_a_name_and_a_colour() {
        int n = Enum.GetValues<Outcome>().Length;
        Assert.Equal((n, n), (Outcomes.NAMES.Length, Cast.OUTCOMES.Length));
        Assert.Equal(n, Cast.OUTCOMES.Distinct().Count());
    }

    // ---- turbo, dialogue and steps ----
    private static string Row(TurboRow r) => $"{r.Name}: {string.Join(", ", r.Cells.Select(c => c.text))} {r.Count}".TrimEnd();

    [Fact]
    public void Turbo_widget() {
        TurboRow[] r = TurboRows.From(new(74.35, 21.6, 0.9, [(25, 1), (26, 5), (27, 32), (28, 4)], [(39, 11), (40, 26)], [40, 33, 6]));
        Assert.Equal(["Turbo: 74.3 ms   (13.4 presses/s)", "Beats: ok 78%, skip 22%, miss 0.9%", "1-line: 26: 12%, 27: 76%, 28: 10% (42)",
                      "2-line: 39: 30%, 40: 70% (37)", "Steps: 0: 51%, 1: 42%, 2+: 8% (79)"], r.Select(Row).Select(s => s.Replace("74.4", "74.3")));
        Assert.Equal([Col.WHITE, Col.TIDUS, Col.WHITE], r[2].Cells.Select(c => c.col));   // the commonest stands out
        Assert.Equal(Col.YELLOW, r[4].Cells[2].col);
    }

    [Fact]
    public void Turbo_widget_before_anything_and_at_the_games_limit() {
        Assert.Equal(["Turbo: none seen yet", "Beats: none seen yet", "1-line: no talks yet", "2-line: no talks yet", "Steps: no talks yet"],
                     TurboRows.From(new(null, 0, 0, [], [], [0, 0, 0])).Select(Row));
        TurboRow[] r = TurboRows.From(new(66.8, 0, 1, [], [], [3, 0, 0]));
        Assert.Equal("Turbo: 67 ms or faster", Row(r[0]));
        Assert.Equal(Col.WHITE, r[4].Cells[2].col);
    }

    // ---- log ----
    [Fact]
    public void Log_keeps_the_newest_and_wraps() {
        Assert.Equal(["one two", "  three", "  four"], LogView.Wrap("one two three four", 8, s => s.Length));
        Assert.Equal(["unbreakable"], LogView.Wrap("unbreakable", 3, s => s.Length));
        List<LogLine> log = [new(1, "old", LogKind.Info), new(2, "aaaa bbbb", LogKind.Good), new(3, "new", LogKind.Bad)];
        Assert.Equal([("  bbbb", Col.GREEN), ("f3  new", Col.RED)], LogView.Lines(log, 2, 9, s => s.Length));
        Assert.Equal(["", "", "f1  old"], LogView.Lines(log[..1], 3, 99, s => s.Length).Select(l => l.text));
    }

    [Fact]
    public void Log_colours() {
        Assert.Equal(6, Enum.GetValues<LogKind>().Select(Col.Of).Distinct().Count());
        Assert.Equal(0x80123456u, Col.Fade(0xFF123456, 0.503f));
        Assert.Equal(0x00123456u, Col.Fade(0xFF123456, -1f));
    }

    // ---- close-ups ----
    [Fact]
    public void Closeups_open_and_close_through_an_attempt() {
        CloseupTimer timer = new(); List<Positions> snaps = [];
        Vector2 dir = Vector2.Normalize(Highroad.PRIEST - Highroad.W3);
        Closeup[] At(long step, BarsState? b, int attempt = 1, float? clasko = null) {   // Clasko so far past W3, the chocobo 13 u behind
            snaps.Add(new(new(step, 0), new(-96, -32), 0, clasko - 13 is float h ? Highroad.W3 + dir * h : null, clasko is float c ? Highroad.W3 + dir * c : null, null));
            return timer.Step(attempt, step, snaps, b);
        }
        static string Open(Closeup[] c) => string.Join(", ", c.Select(x => x.Title));
        BarsState talk = new(100, 100, null, null, null, null, 0, "X", null, false, false, true), ran = talk with { Talk = 26, Run = 25 }, held = ran with { Hold = 132, ToRelease = 183 };

        Assert.Empty(At(99, null));
        Assert.Equal(0.1f, Assert.Single(At(100, talk)).Alpha, 3);      // fading in
        Assert.Equal(1f, Assert.Single(At(120, talk)).Alpha);
        Assert.Empty(At(400, talk));                                    // walked away from
        Assert.Equal("at the Crusader", Open(At(401, ran)));            // the trigger crossed: open until his release
        Assert.Equal("at the Crusader", Open(At(402, held with { ToRelease = 260 })));
        Assert.Equal("", Open(At(403, held, clasko: -60)));
        for (int i = 0; i < 25; i++) At(410 + i, held, clasko: -44 + 2 * i);
        Assert.Equal("at W3", Open(At(440, held, clasko: 10)));
        for (int i = 0; i < 70; i++) At(441 + i, held, clasko: 12 + 2 * i);
        Assert.Equal("", Open(At(520, held, clasko: 160)));             // the chocobo is well past it
        At(521, held, clasko: 240);
        Closeup end = Assert.Single(At(540, held, clasko: 250));
        Assert.Equal((Area.Tidus, "following Tidus"), (end.Area, end.Title));
        Assert.Equal(snaps.TakeLast(7).Average(s => s.Tidus.X), end.Centre.X, 0.01f);
        Assert.Empty(At(541, null, 2));                                 // the next attempt starts clean
    }

    // ---- where they go ----
    [Fact]
    public void Left_side_at_normal_size_is_in_the_middle() {
        LeftSide l = LeftSide.From(1080, 60, 1f, 176, 0, 128, 340);
        Assert.Equal((1f, 398f, 582f), (l.K, l.ChartTop, l.TurboTop));
    }

    [Theory]
    [InlineData(720)] [InlineData(1080)] [InlineData(1440)]
    public void Left_side_never_overlaps(int height) {
        for (float k = 0.6f; k < 1.8f; k += 0.05f)
            foreach ((float chart, float turbo, float bars) in new[] { (196f, 128f, 350f), (176f, 0f, 350f), (0f, 128f, 350f), (196f, 128f, 0f), (0f, 0f, 350f), (196f, 128f, 500f) }) {
                LeftSide l = LeftSide.From(height, 60, k, chart, 0, turbo, bars);
                float bars_top = height - 16 - bars * l.K, turbo_end = l.TurboTop + turbo * l.K, chart_end = l.ChartTop + chart * l.K;
                Assert.InRange(l.K, 0.5f, k);
                if (chart > 0) { Assert.True(l.ChartTop >= 59.9f); Assert.True(chart_end <= (turbo > 0 ? l.TurboTop : bars_top) + 0.1f); }
                if (turbo > 0) { Assert.True(l.TurboTop >= 59.9f); Assert.True(turbo_end <= bars_top + 0.1f); }
            }
    }

    [Fact]
    public void The_encounter_widget_is_between_the_chart_and_the_turbo() {
        foreach (int height in new[] { 720, 1080, 1440 })
            for (float k = 0.6f; k < 1.8f; k += 0.05f) {
                LeftSide l = LeftSide.From(height, 80, k, 196, 120, 128, 350);
                Assert.True(l.ChartTop >= 79.9f);
                Assert.Equal(l.ChartTop + (196 + LeftSide.GAP) * l.K, l.EncountersTop, 0.1f);
                Assert.Equal(l.EncountersTop + (120 + LeftSide.GAP) * l.K, l.TurboTop, 0.1f);
                Assert.True(l.TurboTop + 128 * l.K <= height - 16 - 350 * l.K + 0.1f);
            }
    }

    [Fact]
    public void Close_ups_make_room_for_each_other() {
        Assert.Equal([400f], LeftSide.Stack([500], 200, 8, 0, 1000));
        Assert.Equal([0f, 208f], LeftSide.Stack([0, 100], 200, 8, 0, 1000));      // both at the top
        Assert.Equal([800f, 592f], LeftSide.Stack([990, 900], 200, 8, 0, 1000));  // both at the bottom, the order kept
    }
}
