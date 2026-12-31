// SPDX-License-Identifier: MIT

using System.IO;
using System.Text;

namespace SkipHud;

/// <summary>
///     The sessions file (a .csv, opens in Excel or Google Sheets): one line per session, from
///     starting the game to closing it.  The current line is written again as it grows, because the game can close
///     without warning.  Every other line is left exactly as it is, so notes typed into the last column stay.
/// </summary>
/// <param name="header">the columns, by name: the first tells the sessions apart (when it started), the last is "notes"</param>
/// <param name="modernise">gives an old file's header today's names for columns that were renamed</param>
internal sealed class SessionFile(string path, string header, Func<string, string>? modernise = null) {
    /// <summary>
    ///     A file from another version of the mod: its lines move to this version's columns by name, blank where that
    ///     version had none.  If it has columns this version does not know (an older mod after a newer one, or a file saved
    ///     differently by a spreadsheet), it is set aside under another name instead, so nothing is lost.
    /// </summary>
    private List<string> Upgrade(List<string> lines) {
        string[] was = (modernise?.Invoke(lines[0]) ?? lines[0]).Split(','), now = header.Split(',');
        if (was[^1] != "notes" || was.Except(now).Any()) {
            string aside = Path.Join(Path.GetDirectoryName(path), $"{Path.GetFileNameWithoutExtension(path)}_until_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            File.Move(path, aside);
            return [];
        }
        List<string> to = [header];
        foreach (string l in lines.Skip(1)) {
            string[] c = l.Split(',', was.Length);
            to.Add(string.Join(",", now.Select(n => Array.IndexOf(was, n) is int i and >= 0 && i < c.Length ? c[i] : "")));
        }
        return to;
    }

    /// <summary>Writes a session's line, in place of its earlier version if it is there.  Throws if the file is open in another program.</summary>
    /// <param name="line">every column but the notes</param>
    public void Write(string line) {
        List<string> lines = File.Exists(path) ? [.. File.ReadAllLines(path)] : [];
        if (lines.Count > 0 && lines[0] != header) lines = Upgrade(lines);
        if (lines.Count == 0) lines.Add(header);
        string key = line[..(line.IndexOf(',') + 1)];
        int i = lines.FindLastIndex(l => l.StartsWith(key));
        if (i < 0) lines.Add(line + ",");
        else {   // keep what was typed in the notes column of this very line
            int columns = header.Split(',').Length;
            string[] old = lines[i].Split(',', columns);
            lines[i] = line + "," + (old.Length == columns ? old[^1] : "");
        }
        // a full new file swapped in, so the game closing halfway cannot leave a broken one
        string tmp = path + ".tmp";
        File.WriteAllLines(tmp, lines, new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}
