// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>What a close-up looks at.</summary>
internal enum Area { Crusader, W3, Tidus }

/// <summary>A close-up to draw: the area (game position, size in game units) and how faded in it is (0-1).</summary>
internal readonly record struct Closeup(Area Area, Vector2 Centre, float Span, float Alpha) {
    public string Title => Area switch { Area.Crusader => "at the Crusader", Area.W3 => "at W3", _ => "following Tidus" };
}

/// <summary>
///     When each close-up is open, faded in and out over 10 frames:
///     at the Crusader (from the attempt's first talk until 45 frames after his release; 260 frames after a talk if the
///     trigger is not crossed), centred between his stop and where Tidus crossed the trigger (the trigger's middle until then);
///     at W3 (from Clasko 45 u from it until the chocobo is 40 frames past it);
///     following Tidus (from Clasko 60 u from the Priest until the next attempt).
/// </summary>
internal sealed class CloseupTimer {
    private int      _attempt = -1;
    private long?    _talk, _first, _w3_in, _w3_out, _w3_closest, _priest_in;
    private Vector2? _centre, _crossed;   // the centre glides when it moves (a new stop, the trigger crossed)
    private Vector2  _stop;
    private float    _w3_min = float.MaxValue;

    private static float Fade(long since, long? until, long now) =>
        Math.Clamp(Math.Min((now - since + 1) / 10f, until is long u ? (u + 10 - now) / 10f : 1f), 0f, 1f);

    /// <param name="snaps">everyone's places, one per step, this step last</param>
    public Closeup[] Step(int attempt, long step, IReadOnlyList<Positions> snaps, BarsState? bars) {
        if (attempt != _attempt) {
            _attempt = attempt;
            _talk = _first = _w3_in = _w3_out = _w3_closest = _priest_in = null; _crossed = _centre = null;
            _w3_min = float.MaxValue;
        }
        if (bars is not BarsState b) return [];
        Positions now = snaps[^1];
        if (b.TalkAt != _talk) { _talk = b.TalkAt; _stop = now.Crusader; _crossed = null; _first ??= b.TalkAt; }
        if (b.Run != null) _crossed ??= now.Tidus;

        List<Closeup> list = [];
        void Add(Area area, Vector2 centre, float span, float alpha) { if (alpha > 0) list.Add(new(area, centre, span, alpha)); }

        // open right through the setup: a new talk does not restart it
        Vector2 trigger = _crossed ?? (Highroad.TRIGGER[0] + Highroad.TRIGGER[1]) / 2f, target = (_stop + trigger) / 2f;
        _centre = _centre is Vector2 c ? Vector2.Lerp(c, target, 0.15f) : target;
        long? end = b.ToRelease is long release ? b.TalkAt + release + 45 : _crossed != null ? null : b.TalkAt + 260;
        Add(Area.Crusader, _centre.Value, Math.Max(60f, 1.5f * Vector2.Distance(_stop, trigger)), Fade(_first ?? b.TalkAt, end, step));
        if (_crossed == null) return [.. list];

        // the chocobo's route (by W2) joins Clasko's at W3, and it catches him up
        if (now.Clasko is Vector2 cl) {
            if (Vector2.Distance(cl, Highroad.W3) < 45f)     _w3_in     ??= step;
            if (Vector2.Distance(cl, Highroad.PRIEST) < 60f) _priest_in ??= step;
        }
        if (_w3_in != null && _w3_out == null && now.Chocobo is Vector2 ch) {
            float d = Vector2.Distance(ch, Highroad.W3);
            if (d < _w3_min) { _w3_min = d; _w3_closest = step; }
            else if (_w3_min < 40f && d > _w3_min + 3f) _w3_out = _w3_closest + 40;
        }
        if (_w3_in is long wi) Add(Area.W3, Highroad.W3, 70f, Fade(wi, _w3_out, step));
        if (_priest_in is long pi) {   // his last 7 places averaged, so the box glides
            Vector2 sum = default; int n = 0;
            for (int i = Math.Max(0, snaps.Count - 7); i < snaps.Count; i++) { sum += snaps[i].Tidus; n++; }
            Add(Area.Tidus, sum / n, 56f, Fade(pi, null, step));
        }
        return [.. list];
    }
}
