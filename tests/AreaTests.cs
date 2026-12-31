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
}
