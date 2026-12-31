namespace DjoseHud.Tests;

/// <summary>Measuring the turbo and the Talk lengths.</summary>
public class TurboTests {
    /// <summary>A turbo of a known speed, each press off by about 1 ms, looked at once a frame.</summary>
    private static TurboMeter Play(double ms, int frames = 5400, int lose = 0, double jitter = 0.7) {
        Random rnd = new(1); TurboMeter m = new(); double next = 5; bool down = false, lost = false; int beat = 0;
        double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());
        for (long f = 0; f < frames; f++) {
            while (next <= f * TurboMeter.FRAME_MS) { down = !down; if (down && lose > 0) lost = ++beat % lose == 0; next += ms / 2 + Gauss() * jitter; }
            m.Step(f, down && !lost);
        }
        return m;
    }

    [Theory]
    [InlineData(67.0)] [InlineData(68.4)] [InlineData(70.44)] [InlineData(72.1)] [InlineData(75.55)] [InlineData(86.0)] [InlineData(103.0)]
    public void Speed_and_skipped_beats(double ms) {
        var (frames, n, skips, misses, gaps) = Play(ms).Total;
        Assert.Equal(ms, frames * TurboMeter.FRAME_MS / n, 0.5);
        // a steady turbo has to slip a frame this often to keep its speed (up to every 3 frames)
        if (ms > 68) Assert.Equal(Math.Min(100, 100 * (ms / TurboMeter.FRAME_MS - 2)), 100.0 * (skips + misses) / gaps, 3.0);
    }

    [Fact]
    public void Missed_presses() {
        var (frames, n, _, misses, gaps) = Play(70, 9000, lose: 20, jitter: 0).Total;
        Assert.Equal(5.2, 100.0 * misses / gaps, 1.5);
        Assert.Equal(70, frames * TurboMeter.FRAME_MS / n, 1.0);
    }

    [Fact]
    public void Mashing_by_hand_is_not_a_turbo() {
        Random rnd = new(1); TurboMeter m = new();
        for (long f = 0, at = 0; f < 3000; f++) { if (f >= at + 5) at = f + rnd.Next(-1, 2); m.Step(f, f - at is >= 0 and < 2); }
        Assert.Equal(0, m.Total.Presses);
    }

    [Fact]
    public void Breaks_keep_the_count() {
        TurboMeter m = Play(70); long n = m.Total.Presses;
        m.Break(); Assert.Equal(n, m.Total.Presses);
        m.Step(9000, true); m.Step(9000, false); m.Step(9500, true);   // the same step twice, then steps missing
        Assert.Equal(n, m.Total.Presses);
    }

    [Fact]
    public void Talk_lengths_by_text() {
        TalkMeter m = new(); List<(int, long, long)> closed = [];
        m.Closed = (lines, at, talk) => closed.Add((lines, at, talk));
        void Talk(long t0, int close, bool two) {   // control comes back at `close`; Tidus can move 2 frames later
            for (long s = t0 + 1; s < t0 + 180; s++)
                m.Step(s, s < t0 + close ? (two ? TalkText.TwoLine : TalkText.OneLine) : s < t0 + 170 ? TalkText.Closed : TalkText.None, t0);
        }
        Talk(1000, 24, false); Talk(1200, 37, true); Talk(1400, 25, false); Talk(1600, 38, true); Talk(1800, 25, false);
        Talk(2000, 110, true);   // like the item talk: reported, but left out of the lengths
        Assert.Equal([(26, 1), (27, 2)], m.Lengths(1));
        Assert.Equal([(39, 1), (40, 1)], m.Lengths(2));
        Assert.Equal((2, 2000L, 112L), closed[^1]);
        m.Step(3000, TalkText.OneLine, 2990); m.Step(3001, TalkText.None, 2990); m.Step(3002, TalkText.Closed, 2990);   // a reset during the text
        Assert.Equal(6, closed.Count);
    }

    [Fact]
    public void Buttons_are_added_up() {
        TurboCount a = Play(70).Total, sum = a + default(TurboCount) + a;
        Assert.Equal((2 * a.Presses, 2 * a.Gaps, a.Ms, a.SkipPct), (sum.Presses, sum.Gaps, sum.Ms, sum.SkipPct));
        Assert.Equal((null, 0.0, 0.0), (default(TurboCount).Ms, default(TurboCount).SkipPct, default(TurboCount).MissPct));
        TalkMeter talks = new();
        talks.Step(1025, TalkText.OneLine, 1000); talks.Step(1026, TalkText.Closed, 1000);
        TurboStats s = TurboStats.From(a, talks, [1, 2, 3]);
        Assert.Equal((a.Ms, a.Presses, (28, 1)), (s.Ms, s.Presses, Assert.Single(s.One)));
        Assert.Empty(s.Two);
        Assert.Equal([1, 2, 3], s.Steps);
    }
}
