// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Reading the turbo's button and the Crusader's text from the game.  The counting itself is in turbo.cs. */
public sealed unsafe partial class DjoseHudModule {
    // The game's pad state (port 0): the buttons held this frame, one bit each.  0x10-0x80 are the four face buttons;
    // each has its own meter, so it does not matter which one talks (Japanese and Western copies differ).
    private const nint PAD_HELD = 0xF30288 + 0x98;
    private const int  TALK_ENTRY = 2, TALK_PRIO = 7, L_END = 1, L_TWO = 2, L_ONE = 0xC, L_SWITCH = 0;   // his talk script

    private readonly TurboMeter[] _turbo = [new(), new(), new(), new()];
    private readonly TalkMeter    _talks = new();
    private TurboStats _turbo_stats = new(null, 0, 0, [], [], [0, 0, 0]);
    private bool?      _reset_seen;
    private bool       _talk_script_warned;

    private void turbo_break() { foreach (TurboMeter t in _turbo) t.Break(); }

    private void turbo_step(long step, int speed) {
        bool flip = _settings.reset_turbo.get();
        if (_reset_seen is bool was && was != flip) {
            session_save(force: true);   // the old numbers keep their line; the new ones get their own
            foreach (TurboMeter t in _turbo) t.Reset();
            _talks.Reset(); _det.ResetSteps();
            session_new();
            _logger.Info("turbo and dialogue numbers cleared");
        }
        _reset_seen = flip;

        if (speed != 0) turbo_break();
        else {
            ushort held = FhUtil.get_at<ushort>(PAD_HELD);
            for (int i = 0; i < _turbo.Length; i++) _turbo[i].Step(step, (held & (0x10 << i)) != 0);
        }
        TalkText shown = read_talk_text();
        _det.ExactText = !_talk_script_warned;
        _talks.Step(step, shown, _det.TalkStep);

        long f = 0, n = 0, skip = 0, miss = 0, gaps = 0;
        foreach (TurboMeter t in _turbo) { var (tf, tn, ts, tm, tg) = t.Total; f += tf; n += tn; skip += ts; miss += tm; gaps += tg; }
        TurboStats s = new(n > 0 ? f * TurboMeter.FRAME_MS / n : null, 100.0 * skip / Math.Max(1, gaps), 100.0 * miss / Math.Max(1, gaps),
                           _talks.Lengths(1), _talks.Lengths(2), _det.Steps);
        _presses_seen = n;
        lock (_lock) _turbo_stats = s;
    }

    /// <summary>
    ///     Which text his talk shows, from where his talk script stands: in the 1-line part, in the 2-line part, or past
    ///     the call that gives Tidus back to the player (0x5D).  The places are looked up in the loaded script itself.
    /// </summary>
    private TalkText read_talk_text() {
        Fahrenheit.Atel.AtelWorkerController* ctrl = Globals.Atel.current_controller;
        if (ctrl == null || Djose.CRUSADER_WORKER >= ctrl->count_0xb58) return TalkText.None;
        Fahrenheit.Atel.AtelBasicWorker* w = ctrl->worker(Djose.CRUSADER_WORKER);
        if (w->current_thread_priority != TALK_PRIO || w->script_header == null || w->script_chunk == null) return TalkText.None;
        ReadOnlySpan<uint> entries = w->table_entry_points, jumps = w->table_jump;
        if (entries.Length <= TALK_ENTRY + 1 || jumps.Length <= L_ONE) return TalkText.None;

        uint start = entries[TALK_ENTRY], stop = entries[TALK_ENTRY + 1];
        uint two = jumps[L_TWO], one = jumps[L_ONE], sw = jumps[L_SWITCH], end = jumps[L_END], control = 0;
        if (start < two && two < one && one < sw && sw < end && end < stop && stop - start < 0x1000)
            for (uint p = end; p + 3 <= stop; p++)
                if (w->code_ptr[p] == 0xD8 && w->code_ptr[p + 1] == 0x5D && w->code_ptr[p + 2] == 0) { control = p + 3; break; }
        if (control == 0) {
            if (!_talk_script_warned) _logger.Info("dialogue: his talk script does not look as expected, no dialogue lengths");
            _talk_script_warned = true;
            return TalkText.None;
        }
        long pc = w->threads[TALK_PRIO].pc - w->code_ptr;
        return pc >= control && pc < stop ? TalkText.Closed
             : pc >= one && pc < sw       ? TalkText.OneLine
             : pc >= two && pc < one      ? TalkText.TwoLine
             : TalkText.None;
    }
}
