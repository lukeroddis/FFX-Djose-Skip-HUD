namespace DjoseHud.Tests;

/// <summary>The files the mod writes, and the one of the game it reads.</summary>
public sealed class FileTests : IDisposable {
    private readonly string _dir = Directory.CreateTempSubdirectory("djosehud_test_").FullName;
    private string Csv => Path.Join(_dir, "djosehud_sessions.csv");
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly DateTime T1 = new(2026, 12, 26, 11, 0, 0), T2 = T1.AddHours(1);
    private static SessionRow Row(DateTime at, int ok) =>
        new(at, at.AddMinutes(5), "0.3.0", "jp", 9, [ok, 1, 0, 0, 0, 2, 0], 74.02, 640, 21.4, 0.8, [(26, 7), (27, 3)], [(39, 4)], [9, 7, 2], [98.4, 60, 121.2], [0, 12]);
    private SessionFile NewFile() => new(Csv, SessionRow.Header, SessionRow.Modernise);
    private string[] Lines => File.ReadAllLines(Csv);

    [Fact]
    public void Session_line() {
        Assert.Equal("2026-12-26 11:00:00,2026-12-26 11:05:00,0.3.0,jp,9,8,5,62.5,1,0,0,0,2,0,74.02,640,21.4,0.8,10,26,26x7 27x3,4,39,39x4,9,7,2,11.1,98,6", Row(T1, 5).ToLine());
        Assert.Equal(SessionRow.Header.Split(',').Length, Row(T1, 5).ToLine().Split(',').Length + 1);   // + the notes
        Assert.Contains(",,0,,,0,,,0,,,0,0,0,", (Row(T1, 5) with { TurboMs = null, Presses = 0, One = [], Two = [], Steps = [0, 0, 0] }).ToLine());
    }

    [Fact]
    public void Numbers_do_not_follow_the_computers_language() {
        CultureInfo was = CultureInfo.CurrentCulture; CultureInfo.CurrentCulture = new("de-DE");
        try {
            Assert.Contains(",74.02,", Row(T1, 5).ToLine());
            Assert.Contains(", 7.0 u away", new Sim().WalkTo(-1).Talk().Text);
            Assert.Equal(["74.4 ms   (13.4 presses/s)", "miss 0.9%"], TurboRow.Speed(74.41, 21.6, 0.9).Select(r => r.Cells[^1].text));
        }
        finally { CultureInfo.CurrentCulture = was; }
    }

    [Fact]
    public void A_session_is_empty_until_there_was_a_talk_or_a_result() {
        SessionRow nothing = new(T1, T1, "0.3.0", "jp", 0, new int[7], 74.02, 640, 21.4, 0.8, [], [], [0, 0, 0]);
        Assert.True(nothing.Empty);   // a turbo alone is not worth a line
        Assert.False((nothing with { One = [(26, 1)] }).Empty);
        Assert.False((nothing with { Two = [(39, 1)] }).Empty);
        Assert.False((nothing with { Steps = [0, 1, 0] }).Empty);
        Assert.False((nothing with { Results = [0, 0, 0, 0, 0, 1, 0] }).Empty);
    }

    [Fact]
    public void Line_is_rewritten_in_place_and_notes_stay() {
        SessionFile f = NewFile();
        f.Write(Row(T1, 3).ToLine()); f.Write(Row(T1, 4).ToLine());
        string[] l = Lines; l[1] += "Steam 72, new pad"; File.WriteAllLines(Csv, l);
        f.Write(Row(T1, 5).ToLine()); f.Write(Row(T2, 0).ToLine()); f.Write(Row(T2, 1).ToLine());
        Assert.Equal(3, Lines.Length);
        Assert.Contains(",9,8,5,62.5,", Lines[1]);
        Assert.EndsWith(",Steam 72, new pad", Lines[1]);
    }

    [Fact]
    public void Open_in_another_program_is_an_error_then_saved_later() {
        SessionFile f = NewFile(); f.Write(Row(T1, 3).ToLine());
        using (File.Open(Csv, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) Assert.ThrowsAny<IOException>(() => f.Write(Row(T1, 4).ToLine()));
        f.Write(Row(T1, 4).ToLine());
        Assert.Contains(",9,7,4,", Lines[1]);
    }

    [Fact]
    public void Older_versions_file_is_brought_over() {
        string[] cols = SessionRow.Header.Split(',').Where(c => !c.StartsWith("turbo_skipped") && !c.StartsWith("turbo_missed")).ToArray();
        File.WriteAllLines(Csv, [string.Join(",", cols), string.Join(",", cols.Select(c => c == "notes" ? "my, note" : c + "!"))]);
        NewFile().Write(Row(T2, 1).ToLine());
        Assert.Equal(SessionRow.Header, Lines[0]);
        Assert.Contains("turbo_ms!,turbo_presses!,,,talk_1line!", Lines[1]);
        Assert.EndsWith(",my, note", Lines[1]);
        Assert.Equal(3, Lines.Length);
    }

    [Fact]
    public void Old_names_for_wrong_Holds_are_brought_over() {
        File.WriteAllLines(Csv, [SessionRow.Header.Replace("hold_too_short,hold_too_long", "chocobo_too_fast,clasko_too_fast"), Row(T1, 5).ToLine() + ",mine"]);
        NewFile().Write(Row(T2, 1).ToLine());
        Assert.Equal([SessionRow.Header, Row(T1, 5).ToLine() + ",mine"], Lines.Take(2));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Unknown_file_is_set_aside_not_lost() {
        File.WriteAllLines(Csv, ["started,from_the_future,notes", "a,b,c"]);
        NewFile().Write(Row(T2, 1).ToLine());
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
        Assert.Null(Language.FromSettingsFile(ini));
        File.WriteAllLines(ini, ["Volume=3", " Language = JP "]);
        Assert.Equal("jp", Language.FromSettingsFile(ini));
        File.WriteAllLines(ini, ["Language="]);
        Assert.Null(Language.FromSettingsFile(ini));
    }

    [Theory]
    [InlineData(0, "jp")] [InlineData(1, "en")] [InlineData(9, "kr")] [InlineData(10, "ch")] [InlineData(11, null)] [InlineData(77, null)]
    public void Language_of_the_running_game(int id, string? code) => Assert.Equal(code, Language.FromId(id));
}
