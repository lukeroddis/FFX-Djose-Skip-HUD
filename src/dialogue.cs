// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* The turbo and dialogue widget: reading the button and the Crusader's text from the game, and drawing the numbers.
 * The counting itself is in turbo.cs. */
public sealed unsafe partial class DjoseHudModule {
    // The game's pad state (port 0): the buttons held this frame, one bit each.  0x10-0x80 are the four face buttons;
    // each has its own meter, so it does not matter which one talks (Japanese and Western copies differ).
    private const nint PAD_HELD = 0xF30288 + 0x98;
    private const int  TALK_ENTRY = 2, TALK_PRIO = 7, L_END = 1, L_TWO = 2, L_ONE = 0xC, L_SWITCH = 0;   // his talk script

    private readonly TurboMeter[] _turbo = [new(), new(), new(), new()];
    private readonly TalkMeter    _talks = new();
    private TurboStats _turbo_stats = new(null, [], [], [0, 0, 0]);
    private bool?      _reset_seen;
    private bool       _talk_script_warned;

    private void init_turbo() {
        for (int i = 0; i < _turbo.Length; i++) {
            int bit = 0x10 << i;
            _turbo[i].RunDone = (ms, n) => _logger.Info($"turbo: {ms:F2} ms per press over {n} presses (button {bit:X2})");
        }
        _talks.TalkDone = (lines, talk) => _logger.Info($"f{_last_counter}  dialogue: {lines}-line text, Talk {talk}");
        _talks.Closed   = _det.TextClosed;
        _talks.Moved    = d => _logger.Info($"f{_last_counter}  dialogue: first move {d} frames after control came back");
    }

    private void turbo_break() { foreach (TurboMeter t in _turbo) t.Break(); }

    private void turbo_step(long step) {
        bool flip = _settings.reset_turbo.get();
        if (_reset_seen is bool was && was != flip) {
            foreach (TurboMeter t in _turbo) t.Reset();
            _talks.Reset(); _det.ResetSteps();
            _logger.Info("turbo and dialogue numbers cleared");
        }
        _reset_seen = flip;

        if (FhUtil.get_at<byte>(Djose.GAME_SPEED) != 0) turbo_break();
        else {
            ushort held = FhUtil.get_at<ushort>(PAD_HELD);
            for (int i = 0; i < _turbo.Length; i++) _turbo[i].Step(step, (held & (0x10 << i)) != 0);
        }
        TalkText shown = read_talk_text();
        _det.ExactText = !_talk_script_warned;
        _talks.Step(step, shown, _det.TalkStep, _det.FirstMove);

        long f = 0, n = 0;
        foreach (TurboMeter t in _turbo) { (long tf, long tn) = t.Total; f += tf; n += tn; }
        TurboStats s = new(n > 0 ? f * TurboMeter.FRAME_MS / n : null, _talks.Lengths(1), _talks.Lengths(2), _det.Steps);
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

    /// <summary>The widget, its top left corner at <paramref name="at"/>.</summary>
    private static void draw_turbo(ImDrawListPtr dl, Vector2 at, float k, TurboStats s) {
        float t = 16f * k, row = t * 1.4f, w = 374f * k, h = 4f * row + 16f * k, lx = at.X + 12f * k, vx = lx + 72f * k;
        dl.AddRectFilled(at, at + new Vector2(w, h), BOX, 14f * k);
        dl.AddRect      (at, at + new Vector2(w, h), EDGE, 14f * k, 2f);
        float y = at.Y + 8f * k;

        text(dl, new(lx, y), "Turbo", t, WHITE);
        text(dl, new(vx, y), s.Ms is not double ms ? "none seen yet"
            : ms < 67.0 ? "67 ms or faster" : $"{ms:F1} ms   ({1000.0 / ms:F1} presses/s)", t, s.Ms == null ? GREY : TIDUS);
        y += row;
        Lengths("1-line", s.One); y += row;
        Lengths("2-line", s.Two); y += row;

        // stops he walked on between two talks; two or more is the overstep a skipped turbo beat causes
        text(dl, new(lx, y), "Steps", t, WHITE);
        int talks = s.Steps.Sum();
        if (talks == 0) text(dl, new(vx, y), "no talks yet", t, GREY);
        else {
            string[] names = ["0", "1", "2+"];
            for (int i = 0; i < 3; i++)
                text(dl, new(vx + 78f * k * i, y), $"{names[i]}: {100.0 * s.Steps[i] / talks:F0}%", t, i == 2 && s.Steps[2] > 0 ? CHOCO : WHITE);
            string of = $"({talks})";
            text(dl, new(at.X + w - 12f * k - measure(of, t).X, y), of, t, GREY);
        }

        // the three commonest lengths, shortest first, the commonest in Tidus's colour
        void Lengths(string name, (int talk, int n)[] all) {
            text(dl, new(lx, y), name, t, WHITE);
            int total = all.Sum(a => a.n);
            if (total == 0) { text(dl, new(vx, y), "no talks yet", t, GREY); return; }
            (int talk, int n)[] top = [.. all.OrderByDescending(a => a.n).Take(3).OrderBy(a => a.talk)];
            int best = top.Max(a => a.n);
            float x = vx;
            foreach ((int talk, int n) in top) {
                text(dl, new(x, y), $"{talk}: {100.0 * n / total:F0}%", t, n == best ? TIDUS : WHITE);
                x += 78f * k;
            }
            string of = $"({total})";
            text(dl, new(at.X + w - 12f * k - measure(of, t).X, y), of, t, GREY);
        }
    }
}
