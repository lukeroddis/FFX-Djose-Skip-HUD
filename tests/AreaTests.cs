namespace DjoseHud.Tests;

/// <summary>Where the widgets are on screen.</summary>
public class AreaTests {
    private const int ELSEWHERE = 76;
    private readonly AreaRule _rule = new(Highroad.AREA);
    private double _now;

    private bool Stay(int area, double seconds, bool here = false, bool playing = true) {
        for (double end = _now + seconds; _now <= end; _now += 0.25) _rule.Step(area, here, playing, _now);
        return _rule.Shown;
    }

    [Fact]
    public void Hidden_until_the_Highroad() {
        Assert.False(_rule.Shown);
        Assert.False(Stay(AreaRule.NOTHING, 5) || Stay(AreaRule.TITLE_SCREEN, 60) || Stay(ELSEWHERE, 60));
        Assert.True(Stay(Highroad.AREA, 0));   // at once
    }

    [Fact]
    public void Stay_a_little_after_leaving() {
        Stay(Highroad.AREA, 60);
        Assert.True(Stay(ELSEWHERE, 9));
        Assert.False(Stay(ELSEWHERE, 2));
        Assert.True(Stay(Highroad.AREA, 0));
        Assert.True(Stay(ELSEWHERE, 9));       // the time starts again
    }

    [Fact]
    public void Stay_through_a_soft_reset_however_long_the_menu_takes() {
        Stay(Highroad.AREA, 60);
        Assert.True(Stay(AreaRule.TITLE_SCREEN, 600));
        Assert.True(Stay(AreaRule.NOTHING, 600));
        Assert.True(Stay(Highroad.AREA, 1));
    }

    [Fact]
    public void The_wrong_save_hides_them_and_the_menu_does_not_bring_them_back() {
        Stay(Highroad.AREA, 60); Stay(AreaRule.TITLE_SCREEN, 20);
        Assert.True(Stay(ELSEWHERE, 9));
        Assert.False(Stay(ELSEWHERE, 2));
        Assert.False(Stay(AreaRule.TITLE_SCREEN, 20));
        Assert.True(Stay(Highroad.AREA, 0));
    }

    [Fact]
    public void Without_Tidus_nothing_changes_whatever_the_number_is() {   // a battle, a load, a menu with another number
        Stay(Highroad.AREA, 60);
        Assert.True(Stay(ELSEWHERE, 300, playing: false));
        Stay(ELSEWHERE, 20);
        Assert.False(Stay(ELSEWHERE, 300, playing: false));
    }

    [Fact]
    public void The_Crusader_being_there_is_enough() => Assert.True(Stay(ELSEWHERE, 60, here: true));

    // ---- making room for the game's own battles and menus ----
    [Theory]
    [InlineData(false, 0, false)] [InlineData(true, 0, true)] [InlineData(false, 1, true)]
    [InlineData(false, PauseNote.PAUSE, false)]   // the numbers stay up in a pause
    public void What_the_widgets_make_room_for(bool battle, int menus, bool covered) {
        Assert.Equal(covered, CoverRule.ByGame(battle, menus, Highroad.AREA));
        Assert.False(CoverRule.ByGame(battle, menus, AreaRule.TITLE_SCREEN));
    }

    [Fact]
    public void Nothing_shows_between_a_battle_and_its_rewards() {
        CoverRule rule = new();
        bool At(long ms, bool battle, int menus) => rule.Step(battle, menus, Highroad.AREA, ms);
        Assert.False(At(0, false, 0));
        Assert.True(At(100, true, 0));
        Assert.True(At(133, false, 0) && At(500, false, 0));   // over, the rewards are not up yet
        Assert.True(At(533, false, 1));                        // the rewards
        Assert.False(At(566, false, 0));                       // back on the road: at once
    }

    [Fact]
    public void Without_rewards_they_come_back_by_themselves() {
        CoverRule rule = new();
        rule.Step(true, 0, Highroad.AREA, 0);
        Assert.True(rule.Step(false, 0, Highroad.AREA, CoverRule.REWARDS_MS - 1));
        Assert.False(rule.Step(false, 0, Highroad.AREA, CoverRule.REWARDS_MS));
        rule.Step(true, 0, Highroad.AREA, 9000);               // a soft reset in the battle
        Assert.False(rule.Step(false, 0, AreaRule.TITLE_SCREEN, 9033) || rule.Step(false, 0, Highroad.AREA, 9066));
    }

    [Fact]
    public void The_Escape_menu_is_the_game_standing_still_on_the_road() {
        Assert.True(CoverRule.ByEscapeMenu(true, 300));
        Assert.False(CoverRule.ByEscapeMenu(true, 100));      // a slow frame
        Assert.False(CoverRule.ByEscapeMenu(false, 5000));    // a load, the title screen
    }

    // ---- the Priest's road markers ----
    [Fact]
    public void Priest_markers_come_up_on_the_way_from_W3() {
        Vector2 to_priest = Vector2.Normalize(Highroad.PRIEST - Highroad.W3);
        float At(float past_w3) => PriestAreas.MarkersAlpha(Highroad.W3 + to_priest * past_w3);
        Assert.Equal([0f, 0f, 0.5f, 1f, 1f], new[] { -100f, 0f, 15f, 31f, 270f }.Select(d => MathF.Round(At(d), 2)));
        Assert.Equal(0f, PriestAreas.MarkersAlpha(Highroad.X_SPOT));
    }
}
