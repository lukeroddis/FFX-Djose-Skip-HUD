namespace DjoseHud.Tests;

/// <summary>Every way an attempt can end, and what the log says on the way.</summary>
public class AttemptTests {
    private static void Ends(Sim s, Kind kind, string result) {
        Assert.Equal([(Kind)kind], s.Results);
        Assert.Equal("RESULT: " + result, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(0, 25, 132)]
    [InlineData(-1, 26, 136)]
    public void Success(int stop, int run, int hold) {
        Sim s = Sim.Setup(stop, run: run).Hold(hold).Carried();
        Ends(s, Kind.Success, "SUCCESS");
        string spot = stop == 0 ? "X" : "X-1";
        Assert.Equal([
            "--- attempt 1 ---",
            $"Talk on {spot}: 20° left, 7.0 u away, 1-line text, Talk 26",
            $"Trigger: Talk 26, Run {run}",
            $"Hold {hold}: right  (Spin {26 + run + hold - Djose.PRAY}, Stay 0)",
            "W3: chocobo 13 u behind Clasko (needs 12.0-14.2 behind)",
            "At the Priest 440 frames after the trigger",
            "Priest position: good (8.7 u)",
            "Pincer: chocobo 7 frames after Clasko (needs 6-7 after)",
            "RESULT: SUCCESS"], s.Log.Select(l => l.t));
        Assert.All(s.Log.Where(l => l.t.StartsWith("Hold") || l.t.StartsWith("W3") || l.t.StartsWith("P") || l.t.StartsWith("RESULT")), l => Assert.Equal(EvKind.Good, l.k));
    }

    [Theory]
    [InlineData(0, 120, "12 too short")]
    [InlineData(0, 130, "2 too short")]
    [InlineData(0, 131, "1 too short")]
    [InlineData(-1, 135, "1 too short")]
    public void Chocobo_too_fast_from_the_Hold(int stop, int hold, string off) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([Kind.ChocoFast], s.Results);
        Assert.StartsWith($"RESULT: FAIL, chocobo too fast: Hold {hold} was {off} (ended ", s.Last("RESULT"));
        Assert.Contains($"Hold {hold}: {off} ({(stop == 0 ? "X needs 132" : "X-1 needs 136")}), chocobo too fast", s.Text);
    }

    [Theory]
    [InlineData(0, 133, "1 too long")]   // 133 and 134: "lined up behind Clasko" counts as Clasko too fast
    [InlineData(0, 134, "2 too long")]
    [InlineData(0, 135, "3 too long")]
    [InlineData(-1, 137, "1 too long")]
    [InlineData(-1, 150, "14 too long")]
    public void Clasko_too_fast_from_the_Hold(int stop, int hold, string off) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([Kind.ClaskoFast], s.Results);
        Assert.StartsWith($"RESULT: FAIL, Clasko too fast: Hold {hold} was {off} (ended ", s.Last("RESULT"));
        Assert.Equal("FAIL: Clasko too fast", s.Det.Bars!.Value.Result);
    }

    [Theory]
    [InlineData(-2, 132, Kind.ChocoFast, "chocobo too fast: Hold 132 from X-2")]
    [InlineData(-2, 134, Kind.ClaskoFast, "probably Clasko too fast: Hold 134 from X-2")]
    public void Holds_from_X_minus_2(int stop, int hold, object kind, string why) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([(Kind)kind], s.Results);
        Assert.Contains(why, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(10.0, 7, Kind.ChocoFast, "chocobo too fast: the chocobo was 10 u behind Clasko at W3")]
    [InlineData(-3.0, 7, Kind.ChocoFast, "chocobo too fast: the chocobo reached W3 first")]
    [InlineData(15.5, 7, Kind.ClaskoFast, "Clasko too fast: the chocobo was 15.5 u behind Clasko at W3")]
    [InlineData(13.0, 3, Kind.ChocoFast, "chocobo too fast: the chocobo passed the Priest 3 frames after Clasko")]
    [InlineData(13.0, -4, Kind.ChocoFast, "chocobo too fast: the chocobo passed the Priest 4 frames before Clasko")]
    [InlineData(13.0, 10, Kind.ClaskoFast, "Clasko too fast: the chocobo passed the Priest 10 frames after Clasko")]
    public void Right_Hold_but_the_race_went_wrong(double w3, int gap, object kind, string why) {
        Sim s = Sim.Setup(0).Hold(132, w3, gap).Stuck();
        Assert.Equal([(Kind)kind], s.Results);
        Assert.Contains("FAIL, " + why, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(8.5f, -8f, "too far back (8.0 u behind the Priest)")]
    [InlineData(10f, 13f, "too far ahead (13.0 u past the Priest)")]
    [InlineData(5f, 2f, "too close to the route (5.0 u, needs 7.9-9.8)")]
    [InlineData(13f, 2f, "too far out (13.0 u, needs 7.9-9.8)")]
    [InlineData(10.1f, 2f, "on the edge (0.3 u outside the strip, about 1 in 6 work)")]
    public void Priest_position(float side, float along, string wrong) {
        Sim s = Sim.Setup(0).Hold(132, side: side, along: along).Stuck();
        Assert.Equal([Kind.PriestPosition], s.Results);
        Assert.Contains($"FAIL, Priest position: {wrong}; the pincer was timed right", s.Last("RESULT"));
        Assert.Equal(wrong.StartsWith("on the edge") ? EvKind.Warn : EvKind.Bad, s.Log.Single(l => l.t == "Priest position: " + wrong).k);
    }

    [Fact]
    public void Everything_right_but_pushed_out() {
        Sim s = Sim.Setup(0).Hold(132).Stuck();
        Assert.Equal([Kind.PriestPosition], s.Results);
        Assert.Contains("Hold 132 and the pincer were right, but Tidus was pushed out of it", s.Last("RESULT"));
    }

    [Fact]
    public void Chocobo_there_first_shoves_Tidus() =>
        Assert.Contains("Priest position: the chocobo got there first and shoved Tidus", Sim.Setup(0).Hold(120, gap: 0).Stuck().Text);

    [Theory]
    [InlineData(8.5f, Kind.ChocoFast, "chocobo too fast?")]
    [InlineData(28f, Kind.ClaskoFast, "Clasko too fast?")]
    public void Nothing_known_so_it_guesses_from_where_Tidus_ended(float side, object kind, string why) {
        // an untested Hold, a borderline W3 and a gap just outside the working one
        Sim s = Sim.Setup(-2).Hold(133, 11.5, side == 28f ? 5 : 8, side: 8.5f).To(600);
        s.StartRace(11.5, 5, side).To(1210);
        Assert.Equal([(Kind)kind], s.Results);
        Assert.Contains($"FAIL, {why}: a guess from where Tidus ended up", s.Last("RESULT"));
    }

    [Fact]
    public void Over_the_line_too_late_is_no_success() {
        Sim s = Sim.Setup(0).Hold(132).To(620).Carried(640);
        Assert.Equal([Kind.PriestPosition], s.Results);
    }

    // ---- encounters ----
    [Fact]
    public void Encounter_during_his_prayer() {
        Sim s = Sim.Setup(0).StartRace().To(60).Encounter().Hold(90).Stuck();
        Assert.Equal([Kind.Encounter], s.Results);
        Assert.Contains("Encounter 60 frames after the trigger, during his prayer: skip ruined", s.Text);
        Assert.Contains("Hold 90: cut short by the encounter", s.Text);
        Assert.DoesNotContain("Spin", s.Text);
        Assert.StartsWith("RESULT: FAIL, encounter during his prayer: it released him early", s.Last("RESULT"));
    }

    [Fact]
    public void Encounter_just_after_his_release() {
        Sim s = Sim.Setup(0).Hold(132).To(137).Encounter().Stuck();
        Assert.Equal([Kind.ChocoFast], s.Results);
        Assert.Contains("only 5 after his release: likely ruined", s.Text);
        Assert.Contains("Hold 132 was right, but an encounter 5 frames after his release shifted the race", s.Last("RESULT"));
    }

    [Fact]
    public void Later_encounter_does_not_stop_a_success_or_change_the_counts() {
        Sim s = Sim.Setup(0).Hold(132).To(200).Encounter().Carried();
        Ends(s, Kind.Success, "SUCCESS");
        Assert.Contains("Encounter 200 frames after the trigger", s.Text);
        Assert.Contains("At the Priest 440 frames after the trigger", s.Text);
    }

    [Fact]
    public void Later_encounter_is_mentioned_in_a_fail() =>
        Assert.Contains("Hold 134 was 2 too long; there was an encounter after the trigger", Sim.Setup(0).Hold(134).To(200).Encounter().Stuck().Last("RESULT"));

    [Fact]
    public void Encounter_just_before_W3_may_upset_its_reading() =>
        Assert.Contains("may be off: a battle had just ended", Sim.Setup(0).Hold(132).To(345).Encounter().Carried().Last("W3"));

    [Fact]
    public void Encounters_before_the_trigger() {
        Sim s = new Sim().WalkTo(-3);
        s.Encounter();
        Assert.Contains("Encounter before the first talk", s.Text);
        s.Tick(); s.WalkTo(-2).Talk();
        s.Encounter();
        Assert.Contains("Encounter 25 frames into his prayer: likely ruined", s.Text);
        s = new Sim().WalkTo(-2).Talk(); s.Wait(200); s.Encounter();
        Assert.Contains("frames after the last talk", s.Last("Encounter"));
        Assert.Empty(s.Results);
    }

    // ---- resets and oversteps ----
    [Fact]
    public void Overstep_counts_as_soon_as_he_reaches_X_plus_1() {
        Sim s = new Sim().WalkTo(0).Talk(); s.Wait(200);
        Assert.Empty(s.Results);
        s.WalkTo(1);
        Ends(s, Kind.Overstep, "overstep, he reached X+1 before the trigger (last talk on X)");
        Assert.Equal(s.Step, s.Log[^1].f);
        s.Talk().WalkTo(3).Reset();   // carrying on, and the reset, do not count it again
        Assert.Equal([Kind.Overstep], s.Results);
        Assert.DoesNotContain("No trigger", s.Text);
    }

    [Fact]
    public void Overstep_when_he_walks_out_of_range() =>
        Assert.Equal([Kind.Overstep], new Sim().WalkTo(-6).Talk().WalkTo(20).Results);

    [Fact]
    public void Overstep_then_the_trigger_is_still_one_overstep() {
        Sim s = new Sim().WalkTo(1).Talk();   // his first talk already on X+1
        s.Cross(26).Hold(132).Carried().Reset();
        Assert.Equal([Kind.Overstep], s.Results);
        Assert.DoesNotContain("Trigger", s.Text);
    }

    [Fact]
    public void Walking_past_without_a_talk_is_not_an_attempt() => Assert.Empty(new Sim().WalkTo(20).Reset().Results);

    [Fact]
    public void Walking_on_after_the_trigger_is_not_an_overstep() {
        Sim s = Sim.Setup(0).Hold(132).WalkTo(5).Carried().Reset();
        Assert.Equal([Kind.Success], s.Results);
    }

    [Fact]
    public void Reset_before_the_trigger_is_not_counted() {
        Sim s = new Sim().WalkTo(-1).Talk().Reset();
        Assert.Empty(s.Results);
        Assert.Contains("No trigger: reset (last talk on X-1)", s.Text);
    }

    [Theory]
    [InlineData(132, null, "none, reset before the pincer (Hold 132 was right)")]
    [InlineData(136, Kind.ClaskoFast, "FAIL, Clasko too fast: reset before the pincer, Hold 136: 4 too long (X needs 132)")]
    [InlineData(128, Kind.ChocoFast, "FAIL, chocobo too fast: reset before the pincer, Hold 128: 4 too short (X needs 132)")]
    public void Reset_after_his_release(int hold, object? kind, string result) {
        Sim s = Sim.Setup(0).Hold(hold).To(200).Reset();
        Assert.Equal(kind is Kind k ? [k] : [], s.Results);
        Assert.Contains("RESULT: " + result, s.Text);
    }

    [Fact]
    public void Reset_before_his_release_says_nothing() {
        Sim s = Sim.Setup(0).StartRace().To(50).Reset();
        Assert.Empty(s.Results);
        Assert.Contains("RESULT: none, reset before the pincer", s.Text);
    }

    [Fact]
    public void Reset_once_stuck_at_the_Priest_counts_as_the_fail() =>
        Assert.Equal([Kind.ClaskoFast], Sim.Setup(0).Hold(134).To(560).Reset().Results);

    [Fact]
    public void Loading_a_save_is_not_an_attempt() {
        Sim s = new Sim().WalkTo(-10).Reset().WalkTo(-5).Reset().WalkTo(-1).Talk();
        Assert.Equal(1, s.Det.Number);
        Assert.Single(s.Log, l => l.t.StartsWith("---"));
        s.Reset();
        Assert.Equal(2, s.Det.Number);
        Assert.Equal("--- attempt 2 ---", s.Log[^1].t);
    }

    [Fact]
    public void Reset_is_seen_across_a_loading_screen() {
        Sim s = new Sim().WalkTo(-1).Talk();
        s.Det.Lost(); s.Reset();
        Assert.Contains("No trigger: reset", s.Text);
        Assert.Equal(2, s.Det.Number);
    }

    [Fact]
    public void Reset_that_shows_him_mid_road_for_a_frame() {
        Sim s = new Sim().WalkTo(-1).Talk().MidRoad();
        Assert.Equal(1, s.Det.Number);
        s.Reset();
        Assert.Equal(2, s.Det.Number);
        Assert.Single(s.Log, l => l.t.StartsWith("No trigger"));
    }

    [Fact]
    public void Two_attempts_do_not_mix() {
        Sim s = Sim.Setup(0).Hold(134).Stuck().Reset().WalkTo(-1).Talk().Cross(26).Hold(136).Carried();
        Assert.Equal([Kind.ClaskoFast, Kind.Success], s.Results);
    }

    // ---- talks ----
    [Fact]
    public void Talk_lines() {
        Sim s = new Sim().WalkTo(-3).Talk(2, 39, -15); s.Wait(150, 7);
        s.Talk(); s.Wait(150); s.WalkTo(-1).Talk(1, 70);
        Assert.Contains("Talk on X-3: 15° right, 7.0 u away, 2-line text, Talk 39", s.Text);
        Assert.Contains("Talk on X-3 (again): 20° left, 7.0 u away, 1-line text, Talk 26", s.Text);
        Assert.Contains("Talk on X-1 (moved 2 stops): 20° left, 7.0 u away, text closed after 70 frames", s.Text);
    }

    [Fact]
    public void Talk_far_from_his_usual_stops() => Assert.Contains("Talk near X-10: ", new Sim().WalkTo(-10).Talk().Text);

    [Fact]
    public void Talk_cut_off_by_a_reset_is_still_logged() {
        Sim s = new Sim().WalkTo(-1);
        s.Tick(7, 1.3f); s.Reset();
        Assert.Contains(s.Log, l => l.t.StartsWith("Talk on X-1") && l.t.EndsWith("u away"));
    }

    [Fact]
    public void Steps_between_talks() {
        Sim s = new Sim().WalkTo(-5).Talk(); s.Wait(150);
        s.Talk(); s.Wait(150);                  // did not move
        s.WalkTo(-4).Talk(); s.Wait(150);       // one stop
        s.WalkTo(-2).Talk(); s.Wait(400);       // a double step
        s.WalkTo(-1).Talk();                    // too long after: he was let go on purpose
        Assert.Equal([1, 1, 1], s.Det.Steps);
        s.Det.ResetSteps();
        Assert.Equal([0, 0, 0], s.Det.Steps);
    }

    [Fact]
    public void Staying_adds_a_frame() {
        Sim s = new Sim().WalkTo(0).Talk(); s.Wait(150, 7);
        s.Talk().Cross(25).Hold(132);
        Assert.Contains("(Spin 1, Stay 1)", s.Last("Hold"));
    }

    [Fact]
    public void Unusual_Run_is_pointed_out() => Assert.Contains("Trigger: Talk 26, Run 28 (usually 25 from X)", Sim.Setup(0, run: 28).Text);

    // ---- the PC Booster's speed-up ----
    [Fact]
    public void Speed_up_after_the_trigger() {
        Sim s = Sim.Setup(0); s.Det.GameSpeed(0); s.Det.GameSpeed(1); s.Det.GameSpeed(1);
        s.Hold(132).Carried();
        Assert.Single(s.Log, l => l.t == "Game speed x2: this attempt's Hold count is not valid");
        Assert.Equal("RESULT: SUCCESS [speed-up on: Hold not valid]", s.Last("RESULT"));
        Assert.Equal("SUCCESS [speed-up]", s.Det.Bars!.Value.Result);
    }

    [Fact]
    public void Speed_up_before_the_trigger() {
        Sim s = new Sim().WalkTo(0).Talk(); s.Det.GameSpeed(2);
        s.Cross(25).Hold(132).Carried();
        Assert.Contains("[speed-up on: counts not valid]", s.Last("Trigger"));
        Assert.Equal("RESULT: SUCCESS [speed-up on: Talk, Run and Hold not valid]", s.Last("RESULT"));
    }

    // ---- what the frame bars are told ----
    [Fact]
    public void Bars_follow_the_attempt() {
        Sim s = new();
        Assert.Null(s.Det.Bars);
        s.WalkTo(-1).Talk();
        BarsState b = s.Det.Bars!.Value;
        Assert.Equal(("X-1", 26L, null, true), (b.Spot, b.Start, b.Run, b.Still));
        s.Cross(26); b = s.Det.Bars!.Value;
        Assert.Equal((26L, 26L, null, false), (b.Start, b.Run, b.Hold, b.Still));
        s.Hold(136); b = s.Det.Bars!.Value;
        Assert.Equal((136L, 188L, null), (b.Hold, b.Script, b.Result));
        s.Carried(); b = s.Det.Bars!.Value;
        Assert.Equal(("SUCCESS", true), (b.Result, b.ResultGood));
        Assert.Null(s.Reset().Det.Bars);
    }

    [Fact]
    public void Bars_do_not_take_an_early_press_for_the_text_closing() {
        Sim s = new Sim().WalkTo(-1);
        s.Tick(7, 1.3f); long t = s.Step - 1;
        for (int i = 2; i < 24; i++) s.Tick(7, 1.3f, i == 16 ? 1 : 0);
        Assert.Null(s.Det.Bars!.Value.Start);
        s.Det.TextClosed(1, t - 500, 30);   // an old talk's
        Assert.Null(s.Det.Bars!.Value.Start);
        s.Det.TextClosed(1, t, 26);
        Assert.Equal(26, s.Det.Bars!.Value.Start);
    }

    [Fact]
    public void Bars_without_the_script_guess_from_the_button_or_give_up() {
        Sim s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        s.Tick(7, 1.3f);
        Assert.StartsWith("Talk on X-1", s.Log[^1].t);   // nothing to wait for: logged at once
        for (int i = 2; i < 30; i++) s.Tick(7, 1.3f, i >= 24 ? 1 : 0);
        Assert.Equal((24L, false), (s.Det.Bars!.Value.Start, s.Det.Bars!.Value.Unknown));
        s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        for (int i = 1; i < 60; i++) s.Tick(7, 1.3f);
        Assert.Equal((45L, true), (s.Det.Bars!.Value.Start, s.Det.Bars!.Value.Unknown));
        s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        s.Talk().Cross(26);
        Assert.Equal(26L, s.Det.Bars!.Value.Start);
    }

    // ---- other languages ----
    [Fact]
    public void Chinese_has_its_own_Holds() {
        Djose.Lang = "ch";
        try {
            Assert.Contains("Hold 131: right (tentative)", Sim.Setup(0).Hold(131).Text);
            Assert.Contains("(usually 26 from X)", Sim.Setup(0, run: 25).Text);
            Assert.Equal([Kind.Other], Sim.Setup(0).Hold(130).To(200).Reset().Results);
        }
        finally { Djose.Lang = null; }
    }
}
