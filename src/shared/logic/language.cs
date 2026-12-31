// SPDX-License-Identifier: MIT

namespace SkipHud;

/// <summary>The game's text language, which changes how long the dialogue takes.  Codes as in GameSetting.ini: jp, ch, en, ...</summary>
internal static class Language {
    /// <summary>Null: unknown.</summary>
    public static string? Current;

    /// <summary>The code for the language the running game uses (Fahrenheit's FhLangId); null if unknown.</summary>
    public static string? FromId(int id) => id switch {
        0 => "jp", 1 => "en", 2 => "fr", 3 => "es", 4 => "de", 5 => "it", 9 => "kr", 10 => "ch", _ => null
    };

    /// <summary>The code in the game's settings file; null if it cannot be read.  Fahrenheit can switch the game to another language.</summary>
    /// <param name="path">null: where the game keeps it</param>
    public static string? FromSettingsFile(string? path = null) {
        path ??= Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                           "SQUARE ENIX", "FINAL FANTASY X&X-2 HD Remaster", "GameSetting.ini");
        try {
            foreach (string line in File.ReadLines(path)) {
                int eq = line.IndexOf('=');
                if (eq < 0 || !line[..eq].Trim().Equals("language", StringComparison.OrdinalIgnoreCase)) continue;
                string code = line[(eq + 1)..].Trim().ToLowerInvariant();
                return code.Length > 0 ? code : null;
            }
        }
        catch (Exception) { }   // no file, or no access: the log then says "unknown"
        return null;
    }
}
