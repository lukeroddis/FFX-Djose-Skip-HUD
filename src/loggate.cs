// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>
///     Attempt details go to the log file only while the HUD is in the picture.  The file can be read on another screen,
///     so without this it would still tell the runner the Hold when a recording shows no HUD.  Lines from such a moment
///     are kept, and written once the HUD is back; if it never comes back they are not written at all.
///     No game access here: tools/replay tests it.
/// </summary>
internal sealed class LogGate(Action<string> write) {
    private const int KEEP = 500;
    private readonly Queue<string> _held = new();
    private bool _said;

    public void Add(string line, bool shown) {
        Update(shown);
        if (shown) { write(line); return; }
        _held.Enqueue(line);
        if (_held.Count > KEEP) _held.Dequeue();
        if (!_said) { _said = true; write("the HUD is not being drawn: attempt details are held back until it is"); }
    }

    /// <summary>Call every frame: writes the held lines once the HUD is back.</summary>
    public void Update(bool shown) {
        if (!shown || _held.Count == 0) return;
        write($"the HUD is drawn again: {_held.Count} held lines follow");
        while (_held.TryDequeue(out string? l)) write(l);
        _said = false;
    }
}
