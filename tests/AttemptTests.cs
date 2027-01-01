namespace DjoseHud.Tests;

/// <summary>Every way an attempt can end, and what the log says on the way.</summary>
public class AttemptTests {
    private static void Ends(Sim s, Outcome kind, string result) {
        Assert.Equal([(Outcome)kind], s.Results);
        Assert.Equal("RESULT: " + result, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(0, 25, 132, 12.8)]
    [InlineData(-1, 26, 136, 13.8)]
    public void Success(int stop, int run, int hold, double w3) {
        Sim s = Sim.Setup(stop, run: run).Hold(hold, w3).Carried();
        Ends(s, Outcome.Success, "SUCCESS");
        string spot = stop == 0 ? "X" : "X-1";
        Assert.Equal([
            "--- attempt 1 ---",
            $"Talk on {spot}: 20° left, 7.0 u away, 1-line text, Talk 26",
            $"Trigger: Talk 26, Run {run}",
            $"Hold {hold}: right  (Spin {26 + run + hold - Holds.PRAY}, Stay 0)",
            FormattableString.Invariant($"W3: chocobo {w3} u behind Clasko ({spot} needs {w3})"),
            "At the Priest 440 frames after the trigger",
            "Priest position: good (2.0 u past the Priest, 8.5 u right)",
            "Pincer: chocobo 7 frames after Clasko (needs 6-7 after)",
            "RESULT: SUCCESS"], s.Log.Select(l => l.Text));
        Assert.All(s.Log.Where(l => l.Text.StartsWith("Hold") || l.Text.StartsWith("W3") || l.Text.StartsWith("P") || l.Text.StartsWith("RESULT")), l => Assert.Equal(LogKind.Good, l.Kind));
    }

    [Theory]
    [InlineData(0, 132, 12.8, true)]
    [InlineData(-1, 136, 13.8, true)]
    [InlineData(0, 133, 13.2, false)]    // a frame too long, though close to the right distance
    [InlineData(0, 133, 12.8, false)]    // the right distance, but not the right Hold
    [InlineData(0, 132, 13.8, false)]    // right from X-1, not from X
    [InlineData(-1, 135, 10.5, false)]
    [InlineData(0, 131, -3.0, false)]
    [InlineData(-2, 133, 12.8, false)]   // no Hold is known to work from X-2
    public void W3_is_green_only_for_the_exact_formation(int stop, int hold, double w3, bool green) {
        Sim s = Sim.Setup(stop).Hold(hold, w3).Stuck();
        Assert.Equal(green ? LogKind.Good : LogKind.Info, s.Log.Last(l => l.Text.StartsWith("W3")).Kind);
    }

    [Theory]
    [InlineData(0, 120, "12 too short")]
    [InlineData(0, 130, "2 too short")]
    [InlineData(0, 131, "1 too short")]
    [InlineData(-1, 135, "1 too short")]
    public void Hold_too_short(int stop, int hold, string off) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([Outcome.HoldShort], s.Results);
        Assert.StartsWith($"RESULT: FAIL, Hold too short: {hold}, {(stop == 0 ? "X needs 132" : "X-1 needs 136")} (ended ", s.Last("RESULT"));
        Assert.Contains($"Hold {hold}: {off} ({(stop == 0 ? "X needs 132" : "X-1 needs 136")})", s.Text);
    }

    [Theory]
    [InlineData(0, 133, "1 too long")]
    [InlineData(0, 134, "2 too long")]
    [InlineData(0, 135, "3 too long")]
    [InlineData(-1, 137, "1 too long")]
    [InlineData(-1, 150, "14 too long")]
    public void Hold_too_long(int stop, int hold, string off) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([Outcome.HoldLong], s.Results);
        Assert.StartsWith($"RESULT: FAIL, Hold too long: {hold}, {(stop == 0 ? "X needs 132" : "X-1 needs 136")} (ended ", s.Last("RESULT"));
        Assert.Contains($"Hold {hold}: {off} (", s.Text);
        Assert.Equal("FAIL: Hold too long", s.Det.Bars!.Value.Result);
    }

    [Theory]
    [InlineData(-2, 132, Outcome.HoldShort, "Hold too short: 132 from X-2")]
    [InlineData(-2, 134, Outcome.HoldLong, "Hold probably too long: 134 from X-2")]
    public void Holds_from_X_minus_2(int stop, int hold, object kind, string why) {
        Sim s = Sim.Setup(stop).Hold(hold).Stuck();
        Assert.Equal([(Outcome)kind], s.Results);
        Assert.Contains(why, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(10.0, 7, "the chocobo was 10 u behind Clasko at W3")]
    [InlineData(-3.0, 7, "the chocobo reached W3 first")]
    [InlineData(15.5, 7, "the chocobo was 15.5 u behind Clasko at W3")]
    [InlineData(13.0, 3, "the chocobo passed the Priest 3 frames after Clasko")]
    [InlineData(13.0, -4, "the chocobo passed the Priest 4 frames before Clasko")]
    [InlineData(13.0, 10, "the chocobo passed the Priest 10 frames after Clasko")]
    public void Right_Hold_but_the_race_went_wrong(double w3, int gap, string how) {
        Sim s = Sim.Setup(0).Hold(132, w3, gap).Stuck();
        Assert.Equal([Outcome.Other], s.Results);   // the Hold is not to blame
        Assert.Contains("FAIL, the race went wrong: Hold 132 was right, but " + how, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(10.0, 7, Outcome.HoldShort, "Hold too short: the chocobo was 10 u behind Clasko at W3")]
    [InlineData(13.0, 10, Outcome.HoldLong, "Hold too long: the chocobo passed the Priest 10 frames after Clasko")]
    public void Untested_Hold_is_judged_by_the_race(double w3, int gap, object kind, string why) {
        Sim s = Sim.Setup(-2).Hold(133, w3, gap).Stuck();
        Assert.Equal([(Outcome)kind], s.Results);
        Assert.Contains("FAIL, " + why, s.Last("RESULT"));
    }

    [Theory]
    [InlineData(10.5f, -8f, "2.3 u too far right")]
    [InlineData(5f, 2f, "2.8 u too far left")]
    [InlineData(13f, 2f, "2.7 u too far right, 1.2 u not far enough past the Priest")]
    [InlineData(10.1f, 2f, "on the edge, a little too far right")]
    [InlineData(-3f, 22.3f, "not talking to the Priest, too far away")]
    public void Priest_position(float side, float along, string wrong) {
        Sim s = Sim.Setup(0).Hold(132, side: side, along: along).Stuck();
        Assert.Equal([Outcome.PriestPosition], s.Results);
        Assert.Contains($"FAIL, Priest position: {wrong}; the pincer was timed right", s.Last("RESULT"));
        Assert.Equal(wrong.StartsWith("on the edge") ? LogKind.Warn : LogKind.Bad, s.Log.Single(l => l.Text.StartsWith("Priest position: " + wrong)).Kind);
    }

    [Fact]
    public void In_front_of_the_Priest_his_place_is_read_before_the_first_push() {
        Sim s = Sim.Setup(0).Hold(132, side: 7.8f, along: -11f).Carried(493);
        Assert.Contains("(11.0 u before the Priest, 7.8 u right)", s.Last("Priest position"));
        Ends(s, Outcome.Success, "SUCCESS");
    }

    // ---- there before Elma ----
    [Fact]
    public void Elma_pushes_him_from_a_good_place() {
        Sim s = Sim.Setup(0).Hold(132, side: 5f, along: 9f).ElmaPushes(7f).Carried();
        Assert.Contains("Elma pushed Tidus: he stood 9.0 u past the Priest, 5.0 u right", s.Text);
        Assert.Contains(s.Log, l => l.Text == "Priest position: good (there before Elma)" && l.Kind == LogKind.Good);
        Ends(s, Outcome.Success, "SUCCESS");
    }

    [Fact]
    public void Elma_pushes_him_from_the_usual_place_which_fails() {
        Sim s = Sim.Setup(0).Hold(132, side: 8.5f, along: 0f).ElmaPushes(3f).Stuck();
        Assert.Equal([Outcome.PriestPosition], s.Results);
        Assert.Contains("2.2 u too far right, 2.0 u not far enough past the Priest (there before Elma)", s.Last("RESULT"));
    }

    [Fact]
    public void Elma_pushes_him_but_he_runs_on_so_only_his_last_place_counts() {
        Sim s = Sim.Setup(0).Hold(132, side: 5f, along: 9f).ElmaPushes(3f).RunTo(8.5f, 2f).Carried();
        Assert.DoesNotContain("Elma pushed", s.Text);
        Assert.Contains("Priest position: good (2.0 u past the Priest, 8.5 u right)", s.Text);
    }

    [Theory]
    [InlineData(9f, 9.5f, true, true)] [InlineData(0f, 8.5f, false, true)] [InlineData(12f, 3f, true, false)]
    [InlineData(9f, 4.55f, false, false)]      // the thin line that fails, right through the area before Elma
    [InlineData(9f, -3.95f, true, true)]       // the thin strip on the left
    public void Stands_that_work(float along, float side, bool before, bool after) {
        Assert.Equal(before, PriestAreas.Judge(new(along, side), true).Works);
        Assert.Equal(after, PriestAreas.Judge(new(along, side), false).Works);
    }

    [Theory]       // the way to the nearest area that works
    [InlineData(-9.7f, 4f, "0.4 u too far right, 0.4 u too far before the Priest")]      // between the two areas in front of him
    [InlineData(-2.6f, 8.1f, "0.9 u too far right, 1.9 u too close to the Priest")]
    [InlineData(-0.1f, 8.5f, "2.3 u too far right, 2.1 u not far enough past the Priest")]
    public void Early_advice_points_to_the_nearest_area(float along, float side, string text) => Assert.Equal(text, PriestAreas.Judge(new(along, side), true).Text);

    [Fact]
    public void Works_whenever_you_get_there() {
        foreach (bool early in new[] { true, false }) Assert.Equal("good, works whenever you get there", PriestAreas.Judge(new(9f, 9.5f), early).Text);
        // the filled area is inside the outline shown, before and after Elma
        foreach (Vector2 p in StandData.ANY[0].Select(p => Vector2.Lerp(p, new(9f, 9.5f), 0.1f)))
            foreach (bool early in new[] { true, false }) Assert.True(PriestAreas.Judge(p, early).Works);
        Vector2 q = new(3f, -7f);
        Assert.Equal(0, Vector2.Distance(q, PriestAreas.ToStand(PriestAreas.FromStand(q))), 4);
    }

    [Fact]
    public void Zones_drawn_say_what_works() {
        int[] seen = new int[3];
        for (float along = -14; along <= 14; along += 0.35f) for (float side = -2; side <= 14; side += 0.35f) {
            Vector2 p = new(along, side);
            bool any = StandData.ANY.Any(a => Geometry.Inside(a, p)), elma = StandData.ZONE_ELMA.Any(a => Geometry.Inside(a, p)), after = StandData.ZONE_AFTER.Any(a => Geometry.Inside(a, p));
            bool Near(bool early) => PriestAreas.Judge(p, early) is var s && (s.Works || s.Edge);   // the outlines are simplified a little
            if (any) { seen[0]++; Assert.True(Near(true) && Near(false)); }
            if (elma) { seen[1]++; Assert.True(Near(true)); }
            if (after) { seen[2]++; Assert.True(Near(false)); }
        }
        Assert.All(seen, n => Assert.True(n > 50, string.Join(" ", seen)));
        Assert.DoesNotContain(StandData.ZONE_ELMA.Concat(StandData.ZONE_AFTER), a => Geometry.Inside(a, new(9f, 9.5f)));   // no overlap
    }

    [Fact]
    public void Everything_right_but_pushed_out() {
        Sim s = Sim.Setup(0).Hold(132).Stuck();
        Assert.Equal([Outcome.PriestPosition], s.Results);
        Assert.Contains("Hold 132 and the pincer were right, but Tidus was pushed out of it", s.Last("RESULT"));
    }

    [Fact]
    public void Chocobo_there_first_shoves_Tidus() =>
        Assert.Contains("Priest position: the chocobo got there first and shoved Tidus", Sim.Setup(0).Hold(120, gap: 0).Stuck().Text);

    [Theory]
    [InlineData(8.5f, Outcome.HoldShort, "Hold too short?")]
    [InlineData(28f, Outcome.HoldLong, "Hold too long?")]
    public void Nothing_known_so_it_guesses_from_where_Tidus_ended(float side, object kind, string why) {
        // an untested Hold, a borderline W3 and a gap just outside the working one
        Sim s = Sim.Setup(-2).Hold(133, 11.5, side == 28f ? 5 : 8, side: 8.5f).To(600);
        s.StartRace(11.5, 5, side).To(1210);
        Assert.Equal([(Outcome)kind], s.Results);
        Assert.Contains($"FAIL, {why}: a guess from where Tidus ended up", s.Last("RESULT"));
    }

    [Fact]
    public void Over_the_line_too_late_is_no_success() {
        Sim s = Sim.Setup(0).Hold(132).To(620).Carried(640);
        Assert.Equal([Outcome.PriestPosition], s.Results);
    }

    // ---- encounters ----
    [Fact]
    public void Encounter_during_his_prayer() {
        Sim s = Sim.Setup(0).StartRace().To(60).Encounter().Hold(90).Stuck();
        Assert.Equal([Outcome.Encounter], s.Results);
        Assert.Contains("Encounter 60 frames after the trigger, during his prayer: skip ruined", s.Text);
        Assert.Contains("Hold 90: cut short by the encounter", s.Text);
        Assert.DoesNotContain("Spin", s.Text);
        Assert.StartsWith("RESULT: FAIL, encounter during his prayer: it released him early", s.Last("RESULT"));
    }

    [Fact]
    public void Encounter_just_after_his_release() {
        Sim s = Sim.Setup(0).Hold(132).To(137).Encounter().Stuck();
        Assert.Equal([Outcome.Encounter], s.Results);
        Assert.Contains("only 5 after his release: likely ruined", s.Text);
        Assert.Contains("Hold 132 was right, but it came 5 frames after his release and shifted the race", s.Last("RESULT"));
    }

    [Theory]
    [InlineData(0, 132, 141, 7, true)] [InlineData(0, 132, 142, 7, false)] [InlineData(-1, 136, 144, 6, true)] [InlineData(-1, 136, 145, 6, false)]
    public void Encounter_after_the_chocobo_turned_at_W1_is_harmless(int stop, int hold, int at, int gap, bool ruined) {
        Sim s = Sim.Setup(stop).Hold(hold, gap: gap).To(at).Encounter().Carried();
        Assert.Equal(ruined, s.Last("Encounter").Contains("likely ruined"));
        Ends(s, Outcome.Success, "SUCCESS");
    }

    [Theory]
    [InlineData(388, false)] [InlineData(389, true)] [InlineData(396, true)] [InlineData(397, false)]
    public void A_pause_in_the_Hold_moves_the_corners_a_frame(int at, bool corner) {
        Sim s = new Sim().WalkTo(0).Talk().Cross(25);
        s.Det.Paused();
        s.Hold(133).To(at).Encounter().Stuck();   // 133 frames after the trigger, one lost to the pause: Hold 132
        Assert.Contains("Hold 132: right", s.Text);
        Assert.Equal(corner, s.Text.Contains("in the corner at W3"));
    }

    /// <summary>Logged on 28 December: an encounter at 217 put everyone a frame behind, so the one at 387 came just before the turn at W3.</summary>
    [Theory]
    [InlineData(387, false)] [InlineData(388, true)] [InlineData(394, true)] [InlineData(395, false)]
    public void An_earlier_encounter_moves_the_corners_a_frame(int at, bool corner) {
        Sim s = Sim.Setup(-1).Hold(136, gap: 6).To(217).Encounter().To(at).Encounter().Carried();
        Assert.Equal(corner, s.Text.Contains("in the corner at W3"));
    }

    // ---- talking to the Priest, as his script says ----
    /// <summary>He runs in late: still 15 u away when Clasko passes, and talks 3 frames later.</summary>
    [Fact]
    public void Priest_position_is_where_he_starts_to_talk() {
        Sim s = Sim.Setup(0).Hold(132, side: 20, along: 2);
        s.PriestTalks = false;
        s.To(495).RunTo(8.5f, 2);
        s.To(503);
        Assert.DoesNotContain("Priest position", s.Text);
        s.PriestTalks = true;
        s.Carried(510);
        Assert.Contains("Priest position: good (2.0 u past the Priest, 8.5 u right)", s.Text);
        Assert.Equal([Outcome.Success], s.Results);
    }

    [Fact]
    public void Never_talking_to_the_Priest_is_the_reason() {
        Sim s = Sim.Setup(0).Hold(132);   // stands in a good place, but no text
        s.PriestTalks = false;
        s.Stuck();
        Assert.Single(s.Log, l => l.Text == "Priest position: not talking to the Priest when they came" && l.Kind == LogKind.Bad);
        Assert.Contains("FAIL, Priest position: Tidus was not talking to the Priest when they came; the pincer was timed right", s.Last("RESULT"));
        Assert.Equal([Outcome.PriestPosition], s.Results);
    }

    /// <summary>Talking when Elma pushes him, or only after she has: her push changes which places work only in the first case.</summary>
    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void Elma_counts_only_when_he_is_already_talking(bool before) {
        Sim s = Sim.Setup(0).Hold(132).To(470);
        s.PriestTalks = before;
        s.ElmaPushes(1);
        s.PriestTalks = true;
        s.Stuck();
        Assert.Equal(before, s.Text.Contains("Elma pushed Tidus"));
        Assert.Equal(before, s.Last("Priest position").Contains("there before Elma"));
    }

    /// <summary>Logged on 31 December, at 23:36 (a pause, W2 and nearly W3) and 23:50 (W2 alone): the chocobo came 3 frames after Clasko both times.</summary>
    [Theory]
    [InlineData(1, 182, 399)] [InlineData(0, 181, 297)]
    public void Encounter_at_W2_from_X(int pauses, int first, int second) {
        Sim s = new Sim().WalkTo(0).Talk().Cross(25);
        for (int i = 0; i < pauses; i++) s.Det.Paused();
        s.Hold(132 + pauses, gap: 3).To(first).Encounter().To(second).Encounter().Stuck();
        Assert.Equal([Outcome.Encounter], s.Results);
        Assert.Contains("W2", s.Last("RESULT"));
        Assert.Contains("likely ruined", s.Text);
    }

    [Theory]
    [InlineData(3)] [InlineData(5)]
    public void Right_Hold_and_a_wrong_race_is_probably_an_encounter(int gap) {
        Sim s = Sim.Setup(0).Hold(132, gap: gap).To(179).Encounter().To(399).Encounter().Stuck();   // both just beside the frames known to do harm
        Assert.Equal([Outcome.Encounter], s.Results);
        Assert.StartsWith($"RESULT: FAIL, probably an encounter: Hold 132 was right, but the chocobo passed the Priest {gap} frames after Clasko; they came 179 (near W2) and 399 (near W3) frames after the trigger (ended", s.Last("RESULT"));
    }

    [Fact]
    public void One_encounter_far_from_a_corner_and_none_at_all() {
        Assert.Contains("; it came 250 frames after the trigger", Sim.Setup(0).Hold(132, gap: 3).To(250).Encounter().Stuck().Last("RESULT"));
        Assert.Contains("the race went wrong", Sim.Setup(0).Hold(132, gap: 3).Stuck().Last("RESULT"));
    }

    [Fact]
    public void Later_encounter_does_not_stop_a_success_or_change_the_counts() {
        Sim s = Sim.Setup(0).Hold(132).To(200).Encounter().Carried();
        Ends(s, Outcome.Success, "SUCCESS");
        Assert.Contains("Encounter 200 frames after the trigger", s.Text);
        Assert.Contains("At the Priest 440 frames after the trigger", s.Text);
    }

    [Theory]
    [InlineData(0, 132, 392, 9, true)] [InlineData(-1, 136, 389, 3, true)]
    [InlineData(0, 132, 387, 9, false)] [InlineData(0, 132, 396, 9, false)] [InlineData(-1, 136, 394, 3, false)]
    public void Encounter_in_the_corner_at_W3(int stop, int hold, int at, int gap, bool corner) {
        Sim s = Sim.Setup(stop).Hold(hold, gap: gap).To(at).Encounter().Stuck();
        Assert.Equal(corner, s.Text.Contains("in the corner at W3: likely ruined"));
        Assert.Equal(corner, s.Last("RESULT").StartsWith("RESULT: FAIL, encounter in the corner at W3"));
        if (corner) Assert.Equal([Outcome.Encounter], s.Results);
    }

    [Fact]
    public void Encounter_in_a_corner_does_not_stop_a_success_or_hide_a_bad_position() {
        Ends(Sim.Setup(0).Hold(132).To(392).Encounter().Carried(), Outcome.Success, "SUCCESS");
        Assert.Equal([Outcome.PriestPosition], Sim.Setup(0).Hold(132, side: 12f).To(392).Encounter().Stuck().Results);
    }

    [Fact]
    public void An_earlier_encounter_moves_the_corner_a_frame() =>
        Assert.Contains("in the corner at W3", Sim.Setup(0).Hold(132).To(200).Encounter().To(389).Encounter().Stuck().Text);

    [Fact]
    public void Later_encounter_is_mentioned_in_a_fail() =>
        Assert.Contains("Hold too long: 134, X needs 132; there was an encounter after the trigger", Sim.Setup(0).Hold(134).To(200).Encounter().Stuck().Last("RESULT"));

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
        Ends(s, Outcome.Overstep, "overstep, he reached X+1 before the trigger (last talk on X)");
        Assert.Equal(s.Step, s.Log[^1].Frame);
        s.Talk().WalkTo(3).Reset();   // carrying on, and the reset, do not count it again
        Assert.Equal([Outcome.Overstep], s.Results);
        Assert.DoesNotContain("No trigger", s.Text);
    }

    [Fact]
    public void Overstep_when_he_walks_out_of_range() =>
        Assert.Equal([Outcome.Overstep], new Sim().WalkTo(-6).Talk().WalkTo(20).Results);

    [Fact]
    public void Overstep_then_the_trigger_is_still_one_overstep() {
        Sim s = new Sim().WalkTo(1).Talk();   // his first talk already on X+1
        s.Cross(26).Hold(132).Carried().Reset();
        Assert.Equal([Outcome.Overstep], s.Results);
        Assert.DoesNotContain("Trigger", s.Text);
    }

    [Fact]
    public void Walking_past_without_a_talk_is_not_an_attempt() => Assert.Empty(new Sim().WalkTo(20).Reset().Results);

    [Fact]
    public void Walking_on_after_the_trigger_is_not_an_overstep() {
        Sim s = Sim.Setup(0).Hold(132).WalkTo(5).Carried().Reset();
        Assert.Equal([Outcome.Success], s.Results);
    }

    [Fact]
    public void Reset_before_the_trigger_is_not_counted() {
        Sim s = new Sim().WalkTo(-1).Talk().Reset();
        Assert.Empty(s.Results);
        Assert.Contains("No trigger: reset (last talk on X-1)", s.Text);
    }

    [Theory]
    [InlineData(132, null, "none, reset before the pincer (Hold 132 was right)")]
    [InlineData(136, Outcome.HoldLong, "FAIL, Hold too long: 136, X needs 132 (reset before the pincer)")]
    [InlineData(128, Outcome.HoldShort, "FAIL, Hold too short: 128, X needs 132 (reset before the pincer)")]
    public void Reset_after_his_release(int hold, object? kind, string result) {
        Sim s = Sim.Setup(0).Hold(hold).To(200).Reset();
        Assert.Equal(kind is Outcome k ? [k] : [], s.Results);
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
        Assert.Equal([Outcome.HoldLong], Sim.Setup(0).Hold(134).To(560).Reset().Results);

    [Fact]
    public void Loading_a_save_is_not_an_attempt() {
        Sim s = new Sim().WalkTo(-10).Reset().WalkTo(-5).Reset().WalkTo(-1).Talk();
        Assert.Equal(1, s.Det.Number);
        Assert.Single(s.Log, l => l.Text.StartsWith("---"));
        s.Reset();
        Assert.Equal(2, s.Det.Number);
        Assert.Equal("--- attempt 2 ---", s.Log[^1].Text);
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
        Assert.Single(s.Log, l => l.Text.StartsWith("No trigger"));
    }

    [Fact]
    public void Two_attempts_do_not_mix() {
        Sim s = Sim.Setup(0).Hold(134).Stuck().Reset().WalkTo(-1).Talk().Cross(26).Hold(136).Carried();
        Assert.Equal([Outcome.HoldLong, Outcome.Success], s.Results);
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
        Assert.Contains(s.Log, l => l.Text.StartsWith("Talk on X-1") && l.Text.EndsWith("u away"));
    }

    [Fact]
    public void Steps_between_talks() {
        Sim s = new Sim().WalkTo(-5).Talk(); s.Wait(150);
        s.Talk(); s.Wait(150);                  // did not move
        s.WalkTo(-4).Talk(); s.Wait(150);       // one stop
        s.WalkTo(-2).Talk(); s.Wait(400);       // a double step
        s.WalkTo(-1).Talk();                    // too long after: he was let go on purpose
        Assert.Equal([1, 1, 1], s.Det.Steps);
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
    /// <summary>The same attempt at normal speed and sped up from some point: every number and verdict must be the same.</summary>
    [Theory]
    [InlineData(1, 0)] [InlineData(1, 1)] [InlineData(1, 2)] [InlineData(1, 3)]
    [InlineData(2, 0)] [InlineData(2, 1)] [InlineData(2, 2)] [InlineData(2, 3)]
    public void Speed_up_changes_no_number(int speed, int from) {
        foreach ((int stop, int hold, double w3, int gap) in new[] { (0, 132, 12.8, 7), (-1, 136, 13.8, 6), (0, 133, 13.2, 5), (-1, 137, 14.5, 11), (-1, 135, 10.5, -9) }) {
            Sim Play(int sp) {
                Sim s = new Sim().WalkTo(stop);
                if (from == 0) s.Speed = sp;                                     // before the talk
                s.Talk().Cross(stop == 0 ? 25 : 26);
                if (from == 1) s.Speed = sp;                                     // just after the trigger
                s.StartRace(w3, gap).To(61);
                if (from == 2) s.Speed = sp;                                     // while the chocobo is held
                s.Hold(hold, w3, gap).To(hold + 7);
                if (from == 3) s.Speed = sp;                                     // after he lets go
                return s.Stuck();
            }
            Sim normal = Play(0), fast = Play(speed);
            Assert.Equal(normal.Log, fast.Log);
            Assert.Equal(normal.Results, fast.Results);
            Assert.True(fast.Clock.Extra > 100);
        }
    }

    // ---- the pause and the menus ----
    /// <summary>Paused at every stage of an attempt: no number may change, however long it takes and whatever the speed.</summary>
    [Theory]
    [InlineData(0, true, true)] [InlineData(2, true, true)]
    [InlineData(0, true, false)]     // the main loop stands still meanwhile
    [InlineData(0, false, false)]    // and nothing says it is a pause
    public void Pausing_changes_no_number(int speed, bool flag, bool loop) {
        foreach ((int stop, int hold, double w3, int gap) in new[] { (0, 132, 12.8, 7), (-1, 137, 14.5, 11) }) {
            Sim Play(bool pause) {
                Sim s = new Sim().WalkTo(stop).Talk().Cross(stop == 0 ? 25 : 26);
                s.Speed = speed;
                s.StartRace(w3, gap);
                void Hold(int until) { while (s.Step < s.TrigAt + until) s.Tick(7, 1.3f); }
                foreach (int at in new[] { 60, 100 }) { Hold(at); if (pause) s.Pause(300, 1.3f, flag, loop); }
                Hold(104);
                s.Hold(hold, w3, gap);
                foreach (int at in new[] { 170, 355, 450, 495, 600 }) { s.To(at); if (pause) s.Pause(300, flag: flag, loop: loop); }
                return s.Stuck();
            }
            Sim straight = Play(false), paused = Play(true);
            Assert.Equal(straight.Log, paused.Log);
            Assert.Equal(straight.Results, paused.Results);
            Assert.Equal(7 * 300, paused.Clock.Paused);
        }
    }

    [Theory]
    [InlineData(132, 1, "Hold 131: 1 too short (X needs 132)")]
    [InlineData(133, 1, "Hold 132: right")]
    [InlineData(134, 2, "Hold 132: right")]
    public void A_pause_in_the_Hold_costs_a_frame(int hold, int pauses, string says) {
        Sim s = new Sim().WalkTo(0).Talk();
        s.Det.Paused();                                   // before the trigger: nothing
        s.Cross(25);
        for (int i = 0; i < pauses; i++) s.Det.Paused();
        s.Hold(hold);
        s.Det.Paused();                                   // after his release: nothing
        s.To(700);
        Assert.StartsWith(says, s.Last("Hold"));
        Assert.EndsWith($", Pause {pauses})", s.Last("Hold"));
        Assert.Equal(pauses, s.Det.Bars!.Value.Pauses);
        Sim t = s.Stuck();
        if (says.EndsWith("right")) Assert.DoesNotContain(Outcome.HoldShort, t.Results);
        else { Assert.Equal([Outcome.HoldShort], t.Results); Assert.Contains("Hold too short: 131, X needs 132", t.Text); }
    }

    [Fact]
    public void A_menu_flag_is_not_believed_while_someone_moves() {
        StepClock<Positions> c = new();
        for (uint i = 1; i <= 50; i++) Assert.True(c.Step(i, 0, 0, true, new(new(i, 0), default, 0, null, null, null)));
        Assert.Equal((0L, 0L), (c.Extra, c.Paused));
    }

    // ---- what the frame bars are told ----
    [Fact]
    public void Bars_follow_the_attempt() {
        Sim s = new();
        Assert.Null(s.Det.Bars);
        s.WalkTo(-1).Talk();
        BarsState b = s.Det.Bars!.Value;
        Assert.Equal(("X-1", 26L, null, true), (b.Spot, b.Talk, b.Run, b.Still));
        s.Cross(26); b = s.Det.Bars!.Value;
        Assert.Equal((26L, 26L, null, false), (b.Talk, b.Run, b.Hold, b.Still));
        s.Hold(136); b = s.Det.Bars!.Value;
        Assert.Equal((136L, 188L, null), (b.Hold, b.ToRelease, b.Result));
        s.Carried(); b = s.Det.Bars!.Value;
        Assert.Equal(("SUCCESS", true), (b.Result, b.ResultGood));
        Assert.Null(s.Reset().Det.Bars);
    }

    [Fact]
    public void Bars_do_not_take_an_early_press_for_the_text_closing() {
        Sim s = new Sim().WalkTo(-1);
        s.Tick(7, 1.3f); long t = s.Step - 1;
        for (int i = 2; i < 24; i++) s.Tick(7, 1.3f, i == 16 ? 1 : 0);
        Assert.Null(s.Det.Bars!.Value.Talk);
        s.Det.TextClosed(1, t - 500, 30);   // an old talk's
        Assert.Null(s.Det.Bars!.Value.Talk);
        s.Det.TextClosed(1, t, 26);
        Assert.Equal(26, s.Det.Bars!.Value.Talk);
    }

    [Fact]
    public void Bars_without_the_script_guess_from_the_button_or_give_up() {
        Sim s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        s.Tick(7, 1.3f);
        Assert.StartsWith("Talk on X-1", s.Log[^1].Text);   // nothing to wait for: logged at once
        for (int i = 2; i < 30; i++) s.Tick(7, 1.3f, i >= 24 ? 1 : 0);
        Assert.Equal((24L, false), (s.Det.Bars!.Value.Talk, s.Det.Bars!.Value.TalkUnknown));
        s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        for (int i = 1; i < 60; i++) s.Tick(7, 1.3f);
        Assert.Equal((45L, true), (s.Det.Bars!.Value.Talk, s.Det.Bars!.Value.TalkUnknown));
        s = new Sim().WalkTo(-1); s.Det.ExactText = false;
        s.Talk().Cross(26);
        Assert.Equal(26L, s.Det.Bars!.Value.Talk);
    }

    // ---- other languages ----
    [Fact]
    public void Chinese_has_its_own_Run() {
        Language.Current = "ch";
        try {
            Assert.Contains("(usually 26 from X)", Sim.Setup(0, run: 25).Text);
        }
        finally { Language.Current = null; }
    }

    [Fact]
    public void Only_the_Hold_the_spot_needs_is_right_in_every_language() {
        try {
            foreach (string? lang in new[] { null, "jp", "en", "ch" })
                foreach (string spot in new[] { "X", "X-1", "X-2" })
                    for (int hold = 90; hold < 180; hold++) {
                        Language.Current = lang;
                        bool right = Holds.NEEDED.TryGetValue(spot, out int need) && hold == need;
                        Assert.True(right == (Holds.Result(spot, hold)?.Outcome == Outcome.Success), $"{lang} {spot} {hold}");
                    }
            Language.Current = "ch";
            Assert.Contains("Hold 131: 1 too short (X needs 132)", Sim.Setup(0).Hold(131).Text);
        }
        finally { Language.Current = null; }
    }
}
