// SPDX-License-Identifier: MIT

namespace DjoseHud;

/* Reading the turbo's button and the Crusader's text from the game.  The counting is in turbo_meter.cs and
 * talk_meter.cs, and what the script says in talk_script.cs. */
public sealed unsafe partial class DjoseHudModule {
    private const int TALK_PRIORITY = 7;   // a character's script, while he talks (and the Crusader while he prays)

    private readonly TurboPad  _pad   = new();
    private readonly TalkMeter _talks = new();
    private bool _talk_script_unknown;   // it does not look as expected: no dialogue lengths, and one line in the log

    /// <summary>One game step for the turbo and the dialogue.</summary>
    /// <returns>The turbo widget's numbers.</returns>
    private TurboStats turbo_step(long step, int speed) {
        _pad.Step(step, speed);
        TalkText shown = read_talk_text();
        _det.ExactText = !_talk_script_unknown;
        _talks.Step(step, shown, _det.TalkStep);
        return TurboStats.From(_pad.Total, _talks, _det.Steps);
    }

    /// <summary>Which text the Crusader's talk shows, from where his talk script stands.</summary>
    private TalkText read_talk_text() {
        Fahrenheit.Atel.AtelWorkerController* ctrl = Globals.Atel.current_controller;
        if (ctrl == null || CRUSADER_WORKER >= ctrl->count_0xb58) return TalkText.None;
        Fahrenheit.Atel.AtelBasicWorker* w = ctrl->worker(CRUSADER_WORKER);
        if (w->current_thread_priority != TALK_PRIORITY || w->script_header == null || w->script_chunk == null) return TalkText.None;
        ReadOnlySpan<uint> entries = w->table_entry_points, jumps = w->table_jump;
        if (!TalkScript.Fits(entries, jumps)) return TalkText.None;

        byte* code = w->code_ptr;
        if (TalkScript.Find(entries, jumps, at => code[at]) is TalkScript script) return script.At(w->threads[TALK_PRIORITY].pc - code);
        if (!_talk_script_unknown) _logger.Info("dialogue: his talk script does not look as expected, no dialogue lengths");
        _talk_script_unknown = true;
        return TalkText.None;
    }
}
