namespace DjoseHud.Tests;

/// <summary>Making sense of what is read from the game: the talk script, the camera, pauses and the speed-up.  All values are made up.</summary>
public class GameReadingTests {
    // ---- the Crusader's talk script ----
    // entry points: his talk script runs from 100 to 200;  jumps: 0 the choice, 1 the end, 2 the 2-line text, 12 the 1-line text
    private static readonly uint[] ENTRIES = [0, 50, 100, 200];
    private static uint[] Jumps(uint choice = 160, uint end = 170, uint two = 120, uint one = 140) => [choice, end, two, 0, 0, 0, 0, 0, 0, 0, 0, 0, one];
    /// <summary>A script with the call that gives Tidus back at 180.</summary>
    private static byte Code(uint at) => at switch { 180 => 0xD8, 181 => 0x5D, 182 => 0x00, _ => 0x11 };

    [Theory]
    [InlineData(119, TalkText.None)] [InlineData(120, TalkText.TwoLine)] [InlineData(139, TalkText.TwoLine)] [InlineData(140, TalkText.OneLine)] [InlineData(159, TalkText.OneLine)]
    [InlineData(160, TalkText.None)] [InlineData(182, TalkText.None)] [InlineData(183, TalkText.Closed)] [InlineData(199, TalkText.Closed)] [InlineData(200, TalkText.None)] [InlineData(-5, TalkText.None)]
    public void Text_by_where_the_script_stands(long place, object text) =>
        Assert.Equal((TalkText)text, TalkScript.Find(ENTRIES, Jumps(), Code)!.Value.At(place));

    [Fact]
    public void A_script_that_looks_different_is_not_trusted() {
        Assert.Null(TalkScript.Find(ENTRIES, Jumps(), _ => 0));                      // the call is not there
        Assert.Null(TalkScript.Find(ENTRIES, Jumps(two: 150), Code));                // out of order
        Assert.Null(TalkScript.Find(ENTRIES, Jumps(end: 250), Code));                // outside his talk script
        Assert.Null(TalkScript.Find([0, 50, 100, 100 + 0x1000], Jumps(), Code));     // much too long
        Assert.False(TalkScript.Fits([0, 1, 2], Jumps()));                           // another map's script
        Assert.False(TalkScript.Fits(ENTRIES, [1, 2, 3]));
        Assert.True(TalkScript.Fits(ENTRIES, Jumps()));
    }

    [Fact]
    public void Only_the_talk_scripts_own_code_is_read() =>
        TalkScript.Find(ENTRIES, Jumps(), at => { Assert.InRange(at, 170u, 199u); return 0xD8; });

    // ---- the camera ----
    /// <summary>Looks along +z from 10 units back, without turning.</summary>
    private static float[] Straight(float scale = 448) {
        float[] m = new float[Camera.VALUES];
        m[0] = m[5] = m[10] = m[15] = 1; m[14] = 10; m[21] = scale;
        return m;
    }

    [Fact]
    public void Camera_puts_places_on_the_screen() {
        Camera c = Camera.From(Straight(), new(1920, 1080))!;
        Assert.Equal(new Vector2(960, 540), c.Project(default));
        Assert.Equal(new Vector2(960 + 108, 540 + 216), c.Project(new(1, 2, 0)));    // y points down in the game too
        Assert.Equal(new Vector2(960 + 54, 540), c.Project(new(1, 0, 10)));          // twice as far: half the size
        Assert.Null(c.Project(new(0, 0, -10)));                                      // behind the camera
    }

    [Fact]
    public void A_path_is_drawn_whole_or_not_at_all() {
        Camera c = Camera.From(Straight(), new(1920, 1080))!;
        Assert.Equal([new(960, 540), new(960 + 54, 540)], c.ProjectPath([new(0, 0), new(1, 10)], 0)!);
        Assert.Null(c.ProjectPath([new(0, 0), new(0, -20)], 0));
    }

    [Fact]
    public void No_camera_without_a_field() {
        Assert.Null(Camera.From(new float[Camera.VALUES], new(1920, 1080)));
        Assert.Null(Camera.From(Straight(float.NaN), new(1920, 1080)));
        float[] m = Straight(); m[14] = float.PositiveInfinity;
        Assert.Null(Camera.From(m, new(1920, 1080)));
    }

    // ---- lines in the log about pauses and the speed-up ----
    [Fact]
    public void One_line_for_each_pause_and_only_the_pause_counts() {
        List<string> o = []; PauseNote n = new(o.Add);
        bool Play(int flags, uint from) {
            Assert.False(n.Step(from, flags, true, 100));
            Assert.False(n.Step(from + 1, flags, false, 101));
            Assert.False(n.Step(from + 2, flags, false, 102));
            bool pause = n.Step(from + 3, 0, true, 102);
            Assert.False(n.Step(from + 4, 0, true, 102));   // said once
            return pause;
        }
        Assert.True(Play(PauseNote.PAUSE, 50));
        Assert.False(Play(1, 60));                          // the triangle menu
        Assert.True(Play(PauseNote.PAUSE | 4, 70));
        Assert.Equal(["f53  paused since f50: 2 frames left out, 1 counted (flags 2)", "f63  paused since f60: 2 frames left out, 1 counted (flags 1)",
                      "f73  paused since f70: 2 frames left out, 1 counted (flags 6)"], o);
    }

    [Fact]
    public void Speed_up_is_noted_when_it_goes_on_and_off() {
        List<string> o = []; SpeedNote n = new(o.Add);
        n.Step(10, 10, 0); n.Step(20, 20, 1); n.Step(21, 22, 1); n.Step(30, 40, 2); n.Step(40, 80, 0);
        Assert.Equal(["f20  speed-up x2 from here", "f30  speed-up x2 until here: 20 steps in 10 frames", "f30  speed-up x4 from here",
                      "f40  speed-up x4 until here: 40 steps in 10 frames"], o);
    }

    // ---- geometry ----
    [Fact]
    public void Bearings_go_clockwise_from_north() =>
        Assert.Equal([0.0, 90.0, 180.0, 270.0], new[] { (0, 1), (1, 0), (0, -1), (-1, 0) }.Select(d => Math.Round(Geometry.Bearing(d.Item1, d.Item2), 6)));

    [Fact]
    public void Crossing_a_line_means_crossing_the_part_between_its_ends() {
        Vector2 a = new(0, 0), b = new(10, 0);
        Assert.True(Geometry.SegmentsCross(new(5, -1), new(5, 1), a, b));
        Assert.False(Geometry.SegmentsCross(new(15, -1), new(15, 1), a, b));   // past its end
        Assert.False(Geometry.SegmentsCross(new(5, -2), new(5, -1), a, b));    // not there yet
    }

    [Fact]
    public void Inside_an_outline_with_a_hollow() {
        Vector2[] u = [new(0, 0), new(9, 0), new(9, 9), new(6, 9), new(6, 3), new(3, 3), new(3, 9), new(0, 9)];
        Assert.True(Geometry.Inside(u, new(1, 8)) && Geometry.Inside(u, new(8, 8)) && Geometry.Inside(u, new(4, 1)));
        Assert.False(Geometry.Inside(u, new(4.5f, 6)) || Geometry.Inside(u, new(20, 1)));
        Assert.Equal(new Vector2(3, 6), Geometry.Nearest(u, new(4, 6)));
    }
}
