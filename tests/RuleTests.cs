namespace DjoseHud.Tests;

/// <summary>The skip's rules one at a time.  (AttemptTests plays whole attempts.)</summary>
public class RuleTests {
    private static Attempt New(string spot = "X", long? hold = 132) => new(1000, 1000, spot) { Hold = hold };

    // ---- the stops on his road ----
    [Theory]
    [InlineData(1.96, "X")] [InlineData(0.30, "X-1")] [InlineData(-1.37, "X-2")] [InlineData(3.63, "X+1")]
    [InlineData(2.3, "X")]                                      // a little off still counts
    [InlineData(2.5, "near X+0")] [InlineData(-20, "near X-13")]
    public void Names_of_the_stops(double along, string name) => Assert.Equal(name, Highroad.SpotName(along));

    [Fact]
    public void Stops_in_a_sentence() => Assert.Equal(("on X-1", "near X-8"), (Highroad.On("X-1"), Highroad.On("near X-8")));

    [Fact]
    public void His_road_is_measured_from_the_X_spot() {
        (double along, double across) = Highroad.OnRoad(Highroad.X_SPOT + 3 * Highroad.HEAD - 2 * Highroad.PERP);
        Assert.Equal((3.0, -2.0), (Math.Round(along, 3), Math.Round(across, 3)));
    }

    [Fact]
    public void Before_and_past_the_trigger() {
        Vector2 middle = (Highroad.TRIGGER[0] + Highroad.TRIGGER[1]) / 2;
        Assert.True(Highroad.TriggerSide(middle - new Vector2(0, 1)) < 0);
        Assert.True(Highroad.TriggerSide(middle + new Vector2(0, 1)) > 0);
    }

    // ---- the Hold ----
    [Theory]
    [InlineData("X", 132, "right")] [InlineData("X", 131, "1 too short (X needs 132)")] [InlineData("X-1", 139, "3 too long (X-1 needs 136)")]
    [InlineData("X-2", 133, "untested on X-2")] [InlineData("X-2", 134, "Hold probably too long on X-2")]
    [InlineData("X-2", 150, "no data on X-2")] [InlineData("near X-8", 132, "no data near X-8")]
    public void Hold_in_words(string spot, int hold, string text) => Assert.Equal(text, Holds.Describe(spot, hold));

    [Fact]
    public void Usual_Run() => Assert.Equal((25, 26, null), (Holds.UsualRun("X"), Holds.UsualRun("X-1"), Holds.UsualRun("X-2")));

    // ---- W3 ----
    /// <summary>Clasko walks past W3 with the chocobo so far behind him.</summary>
    private static W3Pass PassW3(float behind, bool chocobo_there = true) {
        W3Pass w = new();
        for (float f = -30; f < 30 && !w.Done; f++) w.Step(chocobo_there ? Highroad.W3 + new Vector2(f - behind, 0) : null, Highroad.W3 + new Vector2(f, 0));
        return w;
    }

    [Theory]
    [InlineData(12.8f, Outcome.Success)] [InlineData(11.5f, Outcome.Other)] [InlineData(10f, Outcome.HoldShort)] [InlineData(15f, Outcome.HoldLong)]
    public void W3_by_distance(float behind, object verdict) {
        W3Pass w = PassW3(behind);
        Assert.Equal(((Outcome?)(Outcome)verdict, Math.Round(behind, 1)), (w.Verdict, w.Behind));
    }

    [Fact]
    public void W3_when_the_chocobo_is_first_or_missing() {
        Assert.Equal((true, Outcome.HoldShort), (PassW3(-5).ChocoboFirst, PassW3(-5).Verdict!.Value));
        Assert.Equal("W3: chocobo there before Clasko (X needs 12.8)", PassW3(-5).Describe("X"));
        Assert.Null(PassW3(0, chocobo_there: false).Verdict);
        Assert.Null(new W3Pass().Verdict);
    }

    // ---- the pincer ----
    [Theory]
    [InlineData(6, Outcome.Success)] [InlineData(7, Outcome.Success)] [InlineData(5, Outcome.Other)] [InlineData(4, Outcome.Other)] [InlineData(8, Outcome.Other)]
    [InlineData(3, Outcome.HoldShort)] [InlineData(-9, Outcome.HoldShort)] [InlineData(9, Outcome.HoldLong)]
    public void Pincer_by_gap(int gap, object verdict) {
        Pincer p = new();
        static Vector2 At(long frame, long passes) => Highroad.PRIEST + new Vector2(frame - passes + 0.5f, 0);
        int decided = 0;
        for (long f = 0; f < 100; f++) if (p.Step(f, At(f, 50 + gap), At(f, 50))) decided++;
        Assert.Equal((1, gap, (Outcome)verdict), (decided, p.Gap!.Value, p.Verdict!.Value));
    }

    [Theory]
    [InlineData("X", 180, null)] [InlineData("X", 181, "W2")] [InlineData("X", 182, "W2")] [InlineData("X", 183, null)] [InlineData("X", 388, "W3")] [InlineData("X", 396, null)]
    [InlineData("X-1", 181, "W2")] [InlineData("X-1", 185, "W2")] [InlineData("X-1", 186, null)] [InlineData("X-1", 393, "W3")] [InlineData("X-1", 394, null)] [InlineData("X-2", 390, null)]
    public void Corners_a_battle_disturbs(string spot, long frame, string? where) => Assert.Equal(where, Corners.At(spot, frame));

    [Theory]
    [InlineData("X", 0, false)] [InlineData("X", 1, true)] [InlineData("X", 9, true)] [InlineData("X", 10, false)]
    [InlineData("X-1", 0, false)] [InlineData("X-1", 1, true)] [InlineData("X-1", 8, true)] [InlineData("X-1", 9, false)]
    public void The_chocobo_turns_at_W1_just_after_the_release(string spot, long after, bool turns) => Assert.Equal(turns, Corners.AtW1(spot, after));

    [Theory]
    [InlineData("X", 182, "W2")] [InlineData("X", 399, "W3")] [InlineData("X", 142, "W1")] [InlineData("X", 150, null)] [InlineData("X", 194, null)]
    [InlineData("X", 406, null)] [InlineData("X-1", 146, "W1")] [InlineData("X-1", 403, "W3")] [InlineData("X-4", 182, null)]
    public void Corners_an_encounter_is_near(string spot, long frame, string? near) => Assert.Equal(near, Corners.Near(spot, frame));

    [Fact]
    public void Dangers_from_the_trigger_to_the_Priest() {
        Assert.Equal([(1, 141, "prayer + W1"), (181, 182, "W2"), (388, 395, "W3")], Corners.Dangers("X"));
        Assert.Equal([(1, 144, "prayer + W1"), (181, 185, "W2"), (387, 393, "W3")], Corners.Dangers("X-1"));
        Assert.Equal(Corners.Dangers("X"), Corners.Dangers("X-5"));   // on the way: as from X
    }

    // ---- why an attempt failed: the most trusted reason wins ----
    [Fact]
    public void An_encounter_in_the_prayer_comes_before_everything() {
        Attempt a = New(hold: 90);
        a.EncounterInPrayer = true; a.EncounterAfterRelease = 3; a.EncounterInCorner = "W3"; a.ResumedAt = 1100;
        Assert.Equal((Outcome.Encounter, "encounter during his prayer"), (a.WhyFailed(10).Outcome, a.WhyFailed(10).Why));
        Assert.DoesNotContain("there was an encounter", a.WhyFailed(10).Details);
    }

    [Fact]
    public void A_wrong_Hold_is_to_blame_even_if_an_encounter_came_after_the_release() {
        Attempt a = New(hold: 134);
        a.EncounterAfterRelease = 3; a.EncounterInCorner = "W3"; a.ResumedAt = 1200;
        Assert.Equal((Outcome.HoldLong, "134, X needs 132"), (a.WhyFailed(10).Outcome, a.WhyFailed(10).Details));
    }

    [Fact]
    public void An_encounter_in_a_corner_only_counts_with_the_right_Hold() {
        Attempt a = New(); a.EncounterInCorner = "W2"; a.ResumedAt = 1200;
        Assert.Equal("encounter in the corner at W2", a.WhyFailed(10).Why);
    }

    [Fact]
    public void Nothing_known_at_all_is_a_guess() {
        Assert.Equal((Outcome.HoldShort, "Hold too short?"), (New(hold: null).WhyFailed(26).Outcome, New(hold: null).WhyFailed(26).Why));
        Assert.Equal((Outcome.HoldLong, "Hold too long?"), (New(hold: null).WhyFailed(27).Outcome, New(hold: null).WhyFailed(27).Why));
    }

    // ---- generated data ----
    [Fact]
    public void The_map_and_the_rules_agree_on_where_things_are() {
        // within 1 u: the map's turn is rounded to 0.1 degree, which is 0.4 u at the Priest
        void Same(Vector2 game, Vector2 strip) => Assert.True(Vector2.Distance(RoadData.ToStrip(game), strip) < 1f, $"{RoadData.ToStrip(game)} {strip}");
        Same(Highroad.PRIEST, RoadData.PRIEST);
        Same(Highroad.W3, RoadData.WAYPOINTS.Single(w => w.name == "W3").at);
        for (int i = 0; i < 2; i++) { Same(Highroad.TRIGGER[i], RoadData.TRIG[i]); Same(Highroad.CUTSCENE[i], RoadData.CUT[i]); }
        Assert.Equal(1f, RoadData.ToStripDir(new(0.6f, 0.8f)).Length(), 4);
    }
}
