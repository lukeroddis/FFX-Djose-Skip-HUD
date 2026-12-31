namespace DjoseHud.Tests;

/// <summary>Counting the game's steps.</summary>
public class StepClockTests {
    /// <summary>Plays main loop calls (counter, steps left, speed, Tidus's x); gives how many were counted and the extra steps.</summary>
    private static (int counted, long extra) Count(params (uint counter, int left, int speed, float x)[] calls) {
        StepClock<Positions> c = new();
        int n = calls.Count(q => c.Step(q.counter, q.left, q.speed, false, new(new(q.x, 0), default, 0, null, null, null)));
        return (n, c.Extra);
    }

    [Fact]
    public void Steps_at_normal_speed() {
        Assert.Equal((3, 0L), Count((1, 0, 0, 5), (2, 0, 0, 5), (3, 0, 0, 6)));
        Assert.Equal((2, 0L), Count((1, 0, 0, 5), (1, 0, 0, 5), (2, 0, 0, 5)));   // the loop ran, the game did not
        Assert.Equal((3, 1L), Count((1, 0, 0, 5), (2, 1, 0, 6), (2, 0, 0, 7)));   // catching up: two steps in a frame
    }

    [Fact]
    public void Steps_with_the_speed_up_count_even_if_nobody_moves() {
        Assert.Equal((5, 3L), Count((1, 0, 2, 5), (2, 3, 2, 5), (2, 2, 2, 5), (2, 1, 2, 5), (2, 0, 2, 5)));
        Assert.Equal((5, 2L), Count((1, 0, 1, 5), (2, 1, 1, 5), (2, 0, 1, 5), (3, 1, 1, 5), (3, 0, 1, 5)));
        Assert.Equal((5, 3L), Count((1, 0, 2, 5), (2, 3, 2, 5), (2, 2, 0, 5), (2, 1, 0, 5), (2, 0, 0, 5)));   // switched off half way
    }

    [Fact]
    public void Steps_when_the_counter_is_set_back() => Assert.Equal((4, 0L), Count((900, 0, 0, 5), (901, 0, 0, 5), (10, 0, 0, 5), (11, 0, 0, 5)));

    [Fact]
    public void Steps_when_the_counter_goes_up_late_in_a_burst() =>
        Assert.Equal(3L, Count((1, 0, 2, 5), (1, 3, 2, 5), (1, 2, 2, 5), (1, 1, 2, 5), (2, 0, 2, 5)).extra);

    [Fact]
    public void Steps_stand_still_while_paused_with_the_speed_up_on() =>
        Assert.Equal((2, 0L), Count((1, 0, 2, 5), (1, 3, 2, 5), (1, 2, 2, 5), (1, 1, 2, 5), (1, 0, 2, 5), (1, 3, 2, 5), (1, 0, 2, 5), (2, 0, 2, 5)));
}
