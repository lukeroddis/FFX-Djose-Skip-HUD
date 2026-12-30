namespace DjoseHud.Tests;

public class TurboTests {
    // ---- counting the game's steps ----
    /// <summary>Plays main loop calls (counter, steps left, speed, Tidus's x); gives how many were counted and the extra steps.</summary>
    private static (int counted, long extra) Count(params (uint counter, int left, int speed, float x)[] calls) {
        StepClock c = new();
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
        Assert.Equal(0, m.Total.presses);
    }

    [Fact]
    public void Breaks_keep_the_count() {
        TurboMeter m = Play(70); long n = m.Total.presses;
        m.Break(); Assert.Equal(n, m.Total.presses);
        m.Step(9000, true); m.Step(9000, false); m.Step(9500, true);   // the same step twice, then steps missing
        Assert.Equal(n, m.Total.presses);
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
}

public sealed class FileTests : IDisposable {
    private readonly string _dir = Directory.CreateTempSubdirectory("djosehud_test_").FullName;
    private string Csv => Path.Join(_dir, "djosehud_sessions.csv");
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly DateTime T1 = new(2026, 12, 26, 11, 0, 0), T2 = T1.AddHours(1);
    private static SessionRow Row(DateTime at, int ok) =>
        new(at, at.AddMinutes(5), "0.3.0", "jp", 9, [ok, 1, 0, 0, 0, 2, 0], 74.02, 640, 21.4, 0.8, [(26, 7), (27, 3)], [(39, 4)], [9, 7, 2]);
    private string[] Lines => File.ReadAllLines(Csv);

    [Fact]
    public void Session_line() {
        Assert.Equal("2026-12-26 11:00:00,2026-12-26 11:05:00,0.3.0,jp,9,8,5,62.5,1,0,0,0,2,0,74.02,640,21.4,0.8,10,26,26x7 27x3,4,39,39x4,9,7,2,11.1", SessionFile.Line(Row(T1, 5)));
        Assert.Equal(SessionFile.Header.Split(',').Length, SessionFile.Line(Row(T1, 5)).Split(',').Length + 1);   // + the notes
        Assert.Contains(",,0,,,0,,,0,,,0,0,0,", SessionFile.Line(Row(T1, 5) with { TurboMs = null, Presses = 0, One = [], Two = [], Steps = [0, 0, 0] }));
    }

    [Fact]
    public void Numbers_do_not_follow_the_computers_language() {
        CultureInfo was = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = new("de-DE");
        try { Assert.Contains(",74.02,", SessionFile.Line(Row(T1, 5))); } finally { CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void Empty_session_is_not_written() {
        new SessionFile(Csv).Write(Row(T1, 0) with { Kinds = new int[7], Attempts = 0, Presses = 0, Steps = [0, 0, 0], One = [], Two = [] });
        Assert.False(File.Exists(Csv));
    }

    [Fact]
    public void Line_is_rewritten_in_place_and_notes_stay() {
        SessionFile f = new(Csv);
        f.Write(Row(T1, 3)); f.Write(Row(T1, 4));
        string[] l = Lines; l[1] += "Steam 72, new pad"; File.WriteAllLines(Csv, l);
        f.Write(Row(T1, 5)); f.Write(Row(T2, 0)); f.Write(Row(T2, 1));
        Assert.Equal(3, Lines.Length);
        Assert.Contains(",9,8,5,62.5,", Lines[1]);
        Assert.EndsWith(",Steam 72, new pad", Lines[1]);
    }

    [Fact]
    public void Open_in_another_program_is_an_error_then_saved_later() {
        SessionFile f = new(Csv); f.Write(Row(T1, 3));
        using (File.Open(Csv, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.ThrowsAny<IOException>(() => f.Write(Row(T1, 4)));
        f.Write(Row(T1, 4));
        Assert.Contains(",9,7,4,", Lines[1]);
    }

    [Fact]
    public void Older_versions_file_is_brought_over() {
        string[] cols = SessionFile.Header.Split(',').Where(c => !c.StartsWith("turbo_skipped") && !c.StartsWith("turbo_missed")).ToArray();
        File.WriteAllLines(Csv, [string.Join(",", cols), string.Join(",", cols.Select(c => c == "notes" ? "my, note" : c + "!"))]);
        new SessionFile(Csv).Write(Row(T2, 1));
        Assert.Equal(SessionFile.Header, Lines[0]);
        Assert.Contains("turbo_ms!,turbo_presses!,,,talk_1line!", Lines[1]);
        Assert.EndsWith(",my, note", Lines[1]);
        Assert.Equal(3, Lines.Length);
    }

    [Fact]
    public void Old_names_for_wrong_Holds_are_brought_over() {
        File.WriteAllLines(Csv, [SessionFile.Header.Replace("hold_too_short,hold_too_long", "chocobo_too_fast,clasko_too_fast"), SessionFile.Line(Row(T1, 5)) + ",mine"]);
        new SessionFile(Csv).Write(Row(T2, 1));
        Assert.Equal([SessionFile.Header, SessionFile.Line(Row(T1, 5)) + ",mine"], Lines.Take(2));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Unknown_file_is_set_aside_not_lost() {
        File.WriteAllLines(Csv, ["started,from_the_future,notes", "a,b,c"]);
        new SessionFile(Csv).Write(Row(T2, 1));
        Assert.Equal(2, Lines.Length);
        Assert.Contains("a,b,c", File.ReadAllLines(Directory.GetFiles(_dir, "*_until_*").Single()));
    }

    [Fact]
    public void Log_goes_quiet_without_the_HUD_and_catches_up() {
        List<string> o = []; LogGate g = new(o.Add);
        g.Add("a", true); g.Add("Hold 1", false); g.Add("Hold 2", false); g.Update(false);
        Assert.Equal(2, o.Count);
        Assert.DoesNotContain(o, l => l.Contains("Hold"));
        g.Update(true); g.Update(true); g.Add("b", true);
        Assert.Equal(["Hold 1", "Hold 2", "b"], o.Skip(3));
    }

    [Fact]
    public void Log_holds_back_only_so_much() {
        List<string> o = []; LogGate g = new(o.Add);
        for (int i = 0; i < 600; i++) g.Add($"{i}", false);
        g.Update(true);
        Assert.Equal((502, "100", "599"), (o.Count, o[2], o[^1]));
    }

    [Fact]
    public void Game_language() {
        string ini = Path.Join(_dir, "GameSetting.ini");
        Assert.Null(Djose.ReadLanguage(ini));
        File.WriteAllLines(ini, ["Volume=3", " Language = JP "]);
        Assert.Equal("jp", Djose.ReadLanguage(ini));
        File.WriteAllLines(ini, ["Language="]);
        Assert.Null(Djose.ReadLanguage(ini));
    }
}
