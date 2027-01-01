namespace DjoseHud.Tests;

/// <summary>The distance to the next encounter, and the risk to the skip.</summary>
public class EncounterTests {
    private readonly EncounterWatch _watch = new() { On = true };
    private Vector2 _at = new(-100, -40);
    private int? Run(float u, long? after = null) { _at += new Vector2(0, u); return _watch.Step(_at, after); }

    [Fact]
    public void Only_running_counts() {
        RunMeter m = new();
        Assert.False(m.Step(new(0, 0)));
        for (int i = 1; i <= 10; i++) Assert.True(m.Step(new(2 * i, 0)));
        for (int i = 0; i < 50; i++) Assert.False(m.Step(new(20, 0)));
        Assert.Equal(20, m.Distance, 3);
        m.Step(new(500, 0));                       // a load
        Assert.Equal(0, m.Distance);
        m.Step(new(502, 0)); m.Reset(); m.Step(new(505, 0));   // an encounter: where he stands after it is not a run
        Assert.Equal(0, m.Distance);
    }

    [Theory]
    [InlineData(60, 0, 0.40)] [InlineData(120, 0, 0.65)] [InlineData(120, 15, 0.51)] [InlineData(120, 30, 0.38)] [InlineData(400, 0, 0.99)]
    public void Risk(double run, int wait, double expected) {
        Assert.Equal(expected, EncounterRisk.Ruins(run, wait, "X"), 0.01);
        Assert.InRange(EncounterRisk.Ruins(run, wait, "X-1"), expected - 0.01, expected + 0.06);   // a few frames longer in danger
    }

    [Fact]
    public void Risk_falls_with_a_wait_and_never_leaves_0_to_1() {
        double[] waits = [.. Enumerable.Range(0, 200).Select(w => EncounterRisk.Ruins(120, w, "X"))];
        for (int i = 1; i < waits.Length; i++) Assert.True(waits[i] <= waits[i - 1]);
        Assert.Equal(EncounterRisk.AtW2OrW3("X"), waits[^1], 6);   // W2 and W3 are always left
        for (double u = 0; u < 5000; u += 50) Assert.InRange(EncounterRisk.Ruins(u, 0, "X"), 0, 1);
    }

    [Fact]
    public void The_wait_is_counted_until_an_encounter_does_no_more_harm() {
        for (int i = 0; i < 50; i++) Run(2);
        _watch.Trigger("X");
        for (int n = 1; n <= 12; n++) Assert.Null(Run(0, n));
        for (int n = 13; n < 142; n++) Assert.Null(Run(1.8f, n));
        Assert.Equal((98, 12), (Math.Round(_watch.State("X").AtTrigger!.Value), _watch.State("X").Wait));
        Assert.Equal(12, Run(0, 142));
        Assert.Null(Run(0, 143));                  // standing at the Priest is no wait
        Assert.Equal([12], _watch.Waits);
        Assert.Equal(98, Assert.Single(_watch.Runs), 0.1);
    }

    [Fact]
    public void An_encounter_starts_the_distance_again_and_ends_the_wait() {
        Run(2); Run(2); _watch.Trigger("X-1"); Run(0, 1); Run(0, 2);
        Assert.Equal(2, _watch.Encounter());
        Assert.Equal(0, _watch.Run);
        Assert.Null(_watch.Encounter());
        Assert.Equal((2, "X-1"), (_watch.State("X").Wait, _watch.State("X").Spot));   // stays up until the reset
        _watch.Restart();
        Assert.Null(_watch.State("X").AtTrigger);
    }

    [Fact]
    public void Nothing_is_counted_with_encounters_off() {
        _watch.On = false;
        Run(2); Run(2); _watch.Trigger("X"); Run(0, 1);
        Assert.Equal((0d, null, 0), (_watch.Run, _watch.State("X").AtTrigger, _watch.Waits.Count + _watch.Runs.Count));
        Assert.Equal("Encounters are off", EncounterView.From(_watch.State("X")).Head);
    }

    /// <summary>Nobody moves in the frame a pause starts, the chocobo neither: no wait, and the danger ends as much later.</summary>
    [Theory]
    [InlineData(1, 0)] [InlineData(6, 0)] [InlineData(7, 3)]
    public void A_pause_is_no_wait(int in_hold, int after) {
        Sim Play(bool pause) {
            Sim s = new(); s.Det.Encounters.On = true;
            s.WalkTo(0).Talk().Cross(25);
            float before = 0f;
            s.OnTick = () => {
                Assert.Equal(0, s.Det.EncounterState.Wait);   // not for a moment either
                float now = EncounterView.From(s.Det.EncounterState).Race.Now!.Value;
                Assert.InRange(now - before, 0f, 1.5f / RaceStrip.END);
                before = now;
            };
            s.Hold(132, pauses: pause ? in_hold : 0);
            for (int i = 0; i < after; i++) { s.To(150 + 5 * i); if (pause) s.PauseOnce(); }
            return s.To(181);
        }
        Sim a = Play(false), b = Play(true);
        EncounterState x = a.Det.EncounterState, y = b.Det.EncounterState;
        Assert.Contains($"Pause {in_hold})", b.Last("Hold 132: right"));
        Assert.Equal((x.Frame, x.Wait), (y.Frame, y.Wait));
        Assert.Equal(x.Run, y.Run, 0.01);
        Assert.Equal(Under(EncounterView.From(x)), Under(EncounterView.From(y)));
        Assert.DoesNotContain("Waited", b.Text);
        a.Encounter(); b.Encounter();
        Assert.Contains("in the corner at W2", a.Last("Encounter"));
        Assert.Contains("in the corner at W2", b.Last("Encounter"));
        Assert.Equal(a.Det.EncounterState.Came!, b.Det.EncounterState.Came!);
    }

    [Fact]
    public void A_wait_with_pauses_in_it_counts_only_the_wait() {
        Run(2); _watch.Trigger("X");
        for (int n = 1; n <= 10; n++) { Run(0, n); if (n is 4 or 8) { Run(0, n); _watch.Paused(); } }
        for (int n = 11; n < 142; n++) Run(1.8f, n);
        Assert.Equal(10, Run(1.8f, 142));
    }

    // ---- in the log ----
    [Fact]
    public void The_log_has_the_distances() {
        Sim s = new(); s.Det.Encounters.On = true;
        s.WalkTo(0).Talk().Cross(25).Hold(132).To(200).Encounter().Carried();
        Assert.Matches(@"Trigger: Talk 26, Run 25, \d+ u without an encounter", s.Last("Trigger"));
        Assert.Matches(@"Encounter 200 frames after the trigger  \(\d+ u after the last one\)", s.Last("Encounter"));
        Assert.DoesNotContain("Waited", s.Text);
        Assert.Equal([Outcome.Success], s.Results);
        s.Reset();
        Assert.Null(s.Det.EncounterState.AtTrigger);
        Assert.Equal(0, s.Det.EncounterState.Run);
    }

    /// <summary>Tried in the game: pushed by the pincer without talking to the Priest, encounters still come; with his text open they do not.</summary>
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void Being_pushed_counts_unless_the_Priest_talks(bool talks) {
        Sim s = new(); s.Det.Encounters.On = true;
        s.WalkTo(0).Talk().Cross(25).Hold(132).To(470);
        double there = s.Det.EncounterState.Run;
        Assert.True(there > 500);
        s.PriestTalks = talks;
        s.ElmaPushes(4);
        Assert.Equal(talks ? there : there + 4, s.Det.EncounterState.Run, 0.3);
        Assert.Equal(talks, s.Text.Contains("Talking to the Priest 471 frames after the trigger"));
        s.PriestTalks = false;
        s.Stuck(); s.To(1000);
        double after = s.Det.EncounterState.Run;
        s.RunTo(30, 30).To(1020);                               // his text is closed again
        Assert.True(s.Det.EncounterState.Run > after + 20);
    }

    [Fact]
    public void Nothing_counts_after_a_success() {
        Sim s = new(); s.Det.Encounters.On = true;
        s.WalkTo(0).Talk().Cross(25).Hold(132).To(470);
        s.PriestTalks = true;
        double there = s.Det.EncounterState.Run;
        s.Carried();
        Assert.Equal([Outcome.Success], s.Results);
        s.PriestTalks = false; s.RunTo(30, 30).To(800);
        Assert.InRange(s.Det.EncounterState.Run, there, there + 1);
    }

    // ---- the widget ----
    private static EncounterView View(double run, double to = 50, double? at = null, int wait = 0) => EncounterView.From(new(true, run, to, at, wait, "X"));
    private static string Under(EncounterView v) => string.Join(", ", v.Cells.Select(c => c.text));

    [Theory]
    [InlineData(0, "safe for now")] [InlineData(203, "safe for now")] [InlineData(204, "possible")] [InlineData(299, "possible")] [InlineData(300, "likely")] [InlineData(900, "likely")]
    public void Widget_words(double run, string word) {
        EncounterView v = View(run);
        Assert.Equal(word, v.Word);
        Assert.InRange(v.Fill, 0f, 1f);
        Assert.True(v.Fill == 1f || (word == "safe for now") == v.Fill < EncounterView.ZONES[0].to);
    }

    [Theory]
    [InlineData(0)] [InlineData(203)] [InlineData(299)] [InlineData(1999)]
    public void Widget_texts_fit(double run) {
        const float LETTER = 9.1f, GAP = 18f, ROOM = LeftSide.WIDTH - 2 * 12f;   // as EncounterWidget draws them, at normal size
        EncounterView v = View(run), after = View(run, at: 1999, wait: 100);
        Assert.InRange($"{v.Head}{v.Word}".Length * LETTER + GAP, 1, ROOM);
        foreach (EncounterView x in new[] { v, after }) Assert.InRange(x.Cells.Sum(c => c.text.Length * LETTER + GAP) - GAP, 1, ROOM);
    }

    [Fact]
    public void The_race_strip_shows_where_encounters_came() {
        Sim s = new(); s.Det.Encounters.On = true;
        s.WalkTo(0).Talk();
        RaceStrip r = EncounterView.From(s.Det.EncounterState).Race;
        Assert.Null(r.Now); Assert.Empty(r.Came); Assert.Equal(["prayer + W1", "W2", "W3"], r.Dangers.Select(d => d.label));

        s.Cross(25);
        float before = 0f;
        s.OnTick = () => {   // it fills step by step, also through the battles and the loads after them
            float now = EncounterView.From(s.Det.EncounterState).Race.Now!.Value;
            Assert.InRange(now - before, 0f, 2.5f / RaceStrip.END);
            before = now;
        };
        s.Hold(132).To(181).Encounter().To(297).Encounter().To(400);
        s.OnTick = null;
        Assert.NotNull(s.Det.EncounterState.AtTrigger);
        Assert.Equal([181, 296], s.Det.EncounterState.Came!);   // the first put everyone a frame behind, so the second is a frame earlier in the race
        r = EncounterView.From(s.Det.EncounterState).Race;
        Assert.Equal([true, false], r.Came.Select(c => c.bad));
        Assert.InRange(r.Came[0].at, r.Dangers[1].from, r.Dangers[1].to);
        Assert.Equal(400 / RaceStrip.END, r.Now!.Value, 0.01f);

        s.Stuck().Reset();
        r = EncounterView.From(s.Det.EncounterState).Race;
        Assert.Null(r.Now); Assert.Empty(r.Came);
    }

    [Fact]
    public void Widget_line_under_the_bar() {
        Assert.Equal("Risk 40%, wait 15: 26%, wait 30: 16%", Under(View(10, 50)));           // the way to the trigger counts too
        Assert.Equal("Risk: shown near the Crusader", Under(View(10, 400)));
        Assert.Equal("Trigger at 120 u, Wait 0, Risk 65%", Under(View(130, at: 120)));
        Assert.Equal("Trigger at 120 u, Wait 15, Risk 51%", Under(View(130, at: 120, wait: 15)));
        Assert.Equal("Since encounter: 131 u", View(130.6).Head);
        Assert.Equal([Col.GREEN, Col.YELLOW, Col.RED], new[] { -50, 0, 100 }.Select(u => View(u).Cells[0].col));
    }
}
