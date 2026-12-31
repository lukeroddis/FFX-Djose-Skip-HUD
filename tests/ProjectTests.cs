using System.Text.Json;
using System.Text.RegularExpressions;

namespace DjoseHud.Tests;

/// <summary>Things that are easy to forget when changing the mod.  The files are copied next to the tests by the project file.</summary>
public class ProjectTests {
    private static string Read(string file) => File.ReadAllText(Path.Join(AppContext.BaseDirectory, "project", file));

    [Fact]
    public void Every_setting_has_a_name_and_a_description() {
        string code = Read("settings.cs");
        string[] settings = [.. Regex.Matches(code, "FhSetting(?:Toggle|Number) +(\\w+) *= new\\(\"(\\w+)\"").Select(m => { Assert.Equal(m.Groups[1].Value, m.Groups[2].Value); return m.Groups[1].Value; })];
        Assert.True(settings.Length >= 12, string.Join(" ", settings));
        Dictionary<string, string> text = JsonSerializer.Deserialize<Dictionary<string, string>>(Read("en-US.json"))!;
        string[] needed = ["settings.name", "settings.desc", .. settings.SelectMany(s => new[] { $"settings.{s}.name", $"settings.{s}.desc" })];
        Assert.Equal(needed.Order(), text.Keys.Order());
        Assert.DoesNotContain(text.Values, string.IsNullOrWhiteSpace);
        // and it is on the settings page
        string page = code[code.IndexOf("IEnumerable<FhSetting> get()")..];
        Assert.All(settings, s => Assert.Matches($"\\b{s}\\b", page));
    }

    [Fact]
    public void The_newest_entry_in_the_changelog_is_this_version() {
        string version = Regex.Match(Read("DjoseHud.csproj"), "<Version>(.+)</Version>").Groups[1].Value;
        Assert.Equal(version, Regex.Match(Read("CHANGELOG.md"), "^## (\\S+)", RegexOptions.Multiline).Groups[1].Value);
    }
}
