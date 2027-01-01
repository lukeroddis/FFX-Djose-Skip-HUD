// SPDX-License-Identifier: MIT

using System.Threading.Tasks;

namespace DjoseHud;

/* Saving this session's line to logs/djosehud_sessions.csv while the game runs.  The file itself: logic/session_file.cs. */
public sealed unsafe partial class DjoseHudModule {
    private const int SAVE_EVERY = 10;   // seconds

    private readonly DateTime _started = DateTime.Now;
    private SessionFile? _sessions;
    private DateTime _saved_at = DateTime.MinValue;
    private Task     _saving = Task.CompletedTask;
    private string?  _saved_line;        // without its "updated" time: to see if anything changed
    private bool     _save_failed;       // said so in the log already
    private bool     _save_now;          // a result just came in: save at once, the runner may quit now
    private int      _attempts, _attempt_counted;

    /// <summary>At each talk.  Only attempts with a talk count (loading a save is not one).</summary>
    private void count_attempt() {
        if (_det.Number == _attempt_counted) return;
        _attempt_counted = _det.Number; _attempts++;
    }

    /// <summary>
    ///     Saves this session's line if it changed: at most every 10 seconds, at once after a result, and off the game's
    ///     thread, so it cannot cause a hitch.  If the file is open in Excel it is tried again 10 seconds later.
    /// </summary>
    private void save_session() {
        if (_sessions is not SessionFile file) return;
        if (!hud_shown) return;   // as the log: nothing new on disk while the HUD is not on screen
        DateTime now = DateTime.Now;
        bool due = (now - _saved_at).TotalSeconds >= SAVE_EVERY && _saving.IsCompleted;
        if (!due && !_save_now) return;
        _save_now = false;
        _saved_at = now;

        TurboStats s; int[] results;
        lock (_lock) { s = _turbo_stats; results = [.. _results]; }
        SessionRow row = new(_started, now, VERSION, Language.Current ?? "", _attempts, results, s.Ms, s.Presses, s.SkipPct, s.MissPct, s.One, s.Two, s.Steps, [.. _det.Encounters.Runs], [.. _det.Encounters.Waits]);
        string line = (row with { Updated = default }).ToLine();
        if (row.Empty || line == _saved_line) return;
        _saving = _saving.ContinueWith(_ => {
            try { file.Write(row.ToLine()); _saved_line = line; _save_failed = false; }
            catch (Exception e) {
                if (!_save_failed) _logger.Warning($"sessions file not saved, trying again: {e.GetType().Name} (is it open in another program?)");
                _save_failed = true;
            }
        }, TaskScheduler.Default);
    }
}
