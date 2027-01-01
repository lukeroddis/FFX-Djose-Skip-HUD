// SPDX-License-Identifier: MIT

namespace DjoseHud;

/// <summary>How good a place by the Priest is.</summary>
/// <param name="Text">"good", or how far off and which way</param>
/// <param name="Edge">just outside an area that works</param>
internal readonly record struct StandVerdict(string Text, bool Works, bool Edge);

/* Where to stand by the Priest.  A place is (along, right) in game units from him: along the route, + is past him; to its
 * right, - is left.  The areas that work are in stand_data.cs. */
internal static class PriestAreas {
    /// <summary>Tidus can talk to the Priest from this far.</summary>
    /// <summary>From here on his road markers fade in: as far from him as W3.  From further away they are only a few odd pixels.</summary>
    public static readonly float SEEN_FROM = Vector2.Distance(Highroad.W3, Highroad.PRIEST);
    private const float FADE = 30f;
    /// <summary>How strongly to draw them, 0 to 1.</summary>
    public static float MarkersAlpha(Vector2 tidus) => Math.Clamp((SEEN_FROM - Vector2.Distance(tidus, Highroad.PRIEST)) / FADE, 0f, 1f);

    public const float TALK_RANGE = 15f;
    public const double ROUTE_BEARING = 55.6;    // the way the route runs past the Priest
    private const double EDGE = 0.3;             // this little outside an area counts as on the edge

    private static readonly float SIN = MathF.Sin((float)(ROUTE_BEARING * Math.PI / 180)), COS = MathF.Cos((float)(ROUTE_BEARING * Math.PI / 180));

    /// <summary>Game units from the Priest to (along, right).</summary>
    public static Vector2 ToStand(Vector2 from_priest) => Turn(from_priest);
    /// <summary>(along, right) to game units from the Priest.</summary>
    public static Vector2 FromStand(Vector2 at) => Turn(at);
    private static Vector2 Turn(Vector2 v) => new(v.X * SIN + v.Y * COS, v.X * COS - v.Y * SIN);   // a mirror: its own inverse

    /// <summary>"9.1 u past the Priest, 9.4 u right".</summary>
    public static string Describe(Vector2 at) => FormattableString.Invariant(
        $"{Math.Abs(at.X):F1} u {(at.X < 0 ? "before" : "past")} the Priest, {Math.Abs(at.Y):F1} u {(at.Y < 0 ? "left" : "right")}");

    /// <param name="before_elma">his text was open before Elma pushed him: she moves him, so other places work</param>
    public static StandVerdict Judge(Vector2 at, bool before_elma) {
        // out of range and not pushed there by Elma: no text was open, so he was still free to move
        if (!before_elma && at.Length() > TALK_RANGE + 0.5) return new("not talking to the Priest, too far away", false, false);

        Vector2[][] areas = before_elma ? StandData.BEFORE : StandData.AFTER;
        if (Geometry.InAny(areas, at)) return new(Geometry.InAny(StandData.ANY, at) ? "good, works whenever you get there" : "good", true, false);

        Vector2 off = at - areas.Select(a => Geometry.Nearest(a, at)).MinBy(p => Vector2.Distance(p, at));   // from the nearest area that works
        (string ahead, string across) = Directions(at, off);
        float x = Math.Abs(off.X), y = Math.Abs(off.Y);
        if (off.Length() <= EDGE) return new("on the edge, a little " + (x > 1.5f * y ? ahead : across), false, true);
        // one way is enough when the other hardly matters; the nearest place is often diagonal, and then both do
        bool one_way = Math.Min(x, y) < 0.45f * Math.Max(x, y);
        return new(one_way ? FormattableString.Invariant($"{off.Length():F1} u {(x > y ? ahead : across)}")
                           : FormattableString.Invariant($"{y:F1} u {across}, {x:F1} u {ahead}"), false, false);
    }

    /// <summary>In words, which way he is off along the route and across it.</summary>
    private static (string ahead, string across) Directions(Vector2 at, Vector2 off) {
        bool both_before = at.X < 0 && at.X - off.X < 0;   // he and the area are both in front of the Priest
        string ahead = both_before ? off.X > 0 ? "too close to the Priest" : "too far before the Priest"
                                   : off.X > 0 ? "too far past the Priest" : "not far enough past the Priest";
        return (ahead, off.Y > 0 ? "too far right" : "too far left");
    }
}

/// <summary>
///     Works out where Tidus stood by the Priest before anyone pushed him.
///
///     Elma comes by first.  If Tidus is already talking to the Priest he cannot step back, so she decides where the
///     pincer finds him, and what counts is where he stood before.  If he runs on afterwards, her push did not matter.
///
///     In the game the Priest's script says when they talk, so that place counts.  Recordings do not have it: then it is
///     worked out from how Tidus moves.
/// </summary>
internal sealed class PriestSpot {
    // Touching distance is both sizes added; a little more, as they are pushed apart within the frame.
    private const float TOUCH_ELMA = 6.5f + 1.5f, TOUCH_CLASKO = 7f + 1.5f, TOUCH_CHOCOBO = 15f + 1.5f;
    private const int   STOOD_STILL = 3;      // steps in a row before a push, or he was still running
    private const int   READ_BEFORE = 6;      // steps before Clasko passes the Priest: where Tidus is then counts
    private const int   HISTORY     = 12;

    /// <summary>(along, right) from the Priest; null until Clasko passes him, and if Tidus was not talking to him.</summary>
    public Vector2? At { get; private set; }
    /// <summary>He was already standing there when Elma pushed him.</summary>
    public bool BeforeElma { get; private set; }
    /// <summary>Clasko and the chocobo have both passed, and he was not talking to the Priest.</summary>
    public bool NotTalking { get; private set; }

    private readonly List<(long field, Vector2 from_priest)> _history = [];
    private Vector2? _pushed_from;   // where he stood when Elma first pushed him, unless he has moved by himself since
    private bool     _pushed_talking; // the Priest's text was open then
    private Vector2? _talked_from;   // where he was when the talk that is open now began
    private Vector2? _caught_from;   // the same for Clasko and the chocobo
    private int      _still;         // steps in a row he has stood still

    /// <summary>Watches for pushes.  Every step, before <see cref="Step"/>.</summary>
    /// <param name="was">Tidus's place last step</param>
    /// <param name="talking">the Priest's text is open; null: not known</param>
    public void WatchPushes(Vector2 was, in Positions now, bool? talking = null) {
        if (At != null || NotTalking) return;
        Vector2 tidus = now.Tidus;
        bool Touches(Vector2? who, float reach) =>
            who is Vector2 w && Math.Min(Vector2.Distance(w, was), Vector2.Distance(w, tidus)) < reach;
        bool moved  = Vector2.Distance(was, tidus) > 0.02f;
        bool elma   = Touches(now.Elma, TOUCH_ELMA);
        // in front of the Priest the pincer reaches him well before Clasko passes the Priest
        bool pincer = Touches(now.Clasko, TOUCH_CLASKO) || Touches(now.Chocobo, TOUCH_CHOCOBO);

        if (moved) {
            bool stood = _still >= STOOD_STILL && Vector2.Distance(was, Highroad.PRIEST) <= PriestAreas.TALK_RANGE + 0.5;
            Vector2 stand = PriestAreas.ToStand(was - Highroad.PRIEST);
            if (_pushed_from == null) { if (stood && elma) { _pushed_from = stand; _pushed_talking = talking != false; } }
            else if (!elma && !pincer) _pushed_from = null;   // he moved by himself
            if (_caught_from == null) { if (stood && pincer) _caught_from = stand; }
            else if (!pincer) _caught_from = null;
        }
        _still = moved ? 0 : _still + 1;
    }

    /// <param name="clasko_at">when Clasko passed the Priest; null: not yet</param>
    /// <param name="chocobo_too">the chocobo has passed him as well: too late to start talking</param>
    /// <param name="talking">the Priest's text is open; null: not known</param>
    /// <returns>True on the step his place is decided.</returns>
    public bool Step(long field, Vector2 from_priest, long? clasko_at, bool chocobo_too = false, bool? talking = null) {
        _history.Add((field, from_priest));
        if (_history.Count > HISTORY) _history.RemoveAt(0);
        if (talking != true) _talked_from = null;
        else _talked_from ??= PriestAreas.ToStand(from_priest);
        if (At != null || NotTalking || clasko_at is not long clasko) return false;

        if (talking == false) return NotTalking = chocobo_too;   // he may still be running in
        BeforeElma = _pushed_from != null && _pushed_talking;
        At = (BeforeElma ? _pushed_from : _talked_from) ?? _pushed_from ?? _caught_from ?? PriestAreas.ToStand(LastOwnPlace(clasko));
        return true;
    }

    /// <summary>Where he was a few steps before Clasko came, or later if he was still walking in: up to when the pincer carries him along.</summary>
    private Vector2 LastOwnPlace(long clasko) {
        static float Along((long, Vector2 from_priest) h) => PriestAreas.ToStand(h.from_priest).X;
        var stand = _history.LastOrDefault(h => h.field <= clasko - READ_BEFORE, _history[0]);
        foreach (var next in _history.Where(h => h.field > stand.field).ToList()) {
            if ((double)Along(next) - Along(stand) > 0.4) break;
            stand = next;
        }
        return stand.from_priest;
    }
}
