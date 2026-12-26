using DjoseHud;

/// <summary>TurboMeter and TalkMeter against made-up input with known answers.</summary>
static class TurboTest {
    public static void Run() {
        int bad = 0;
        void Check(string what, bool ok) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (!ok) bad++; }
        var rnd = new Random(1);
        double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());

        // a turbo of a known speed, each press off by about 1 ms, looked at once a frame
        foreach (double ms in new[] { 67.0, 68.4, 70.44, 72.1, 75.55, 86.0, 103.0 }) {
            var m = new TurboMeter(); double edge = 5, next = edge; bool down = false;
            for (long f = 0; f < 5400; f++) {
                double t = f * TurboMeter.FRAME_MS;
                while (next <= t) { down = !down; next += ms / 2 + Gauss() * 0.7; }
                m.Step(f, down);
            }
            (long fr, long n) = m.Total; double got = n == 0 ? 0 : fr * TurboMeter.FRAME_MS / n;
            Check($"turbo {ms} ms -> {got:F2} ({n} presses)", Math.Abs(got - ms) < 0.5);
        }
        // (much faster turbos are not tested: the once-a-frame look then catches a changing mix of downs and ups, and the
        // meter may show about 67 ms, something slower, or nothing)
        var h = new TurboMeter();   // a person mashing 7 times a second, and single presses
        for (long f = 0, at = 0; f < 3000; f++) { if (f >= at + 5) at = f + rnd.Next(-1, 2); h.Step(f, f - at is >= 0 and < 2); }
        Check($"mashing not counted ({h.Total.presses} presses)", h.Total.presses == 0);

        // talks: text up from +8, control back at +24, first move at +26 on some talks only
        var tm = new TalkMeter();
        void Talk(long t0, int close, bool two, bool moves) {
            for (long s = t0 + 1; s < t0 + 180; s++) {
                TalkText x = s < t0 + close ? (two ? TalkText.TwoLine : TalkText.OneLine) : s < t0 + 170 ? TalkText.Closed : TalkText.None;
                tm.Step(s, x, t0, moves && s >= t0 + close + 2 ? close + 2 : null);
            }
        }
        Talk(1000, 24, false, false); Talk(1200, 37, true, false); Talk(1400, 25, false, true); Talk(1600, 38, true, false);
        Talk(1800, 25, false, true);  Talk(2000, 110, true, false);   // the last like the item talk: left out
        string S((int, int)[] a) => string.Join(" ", a);
        Check($"1-line {S(tm.Lengths(1))}", S(tm.Lengths(1)) == "(26, 1) (27, 2)");
        Check($"2-line {S(tm.Lengths(2))}", S(tm.Lengths(2)) == "(39, 1) (40, 1)");

        // the live bar: a talk, a press at +16 before the text box opens, the text closing at +24 (Talk 26), Tidus off at +26
        foreach (bool exact in new[] { false, true }) {
            var d = new Detector((_, _, _) => { }) { ExactText = exact };
            var tid = new Vector2(-89.6f, -32.1f); var crus = new Vector2(-96.611f, -32.12f); var back = new Vector2(-0.7f, -1.5f);
            for (long s = 0; s < 5; s++) d.Update(s, tid, crus + back * (4 - s), 1.0f, 1);
            for (long s = 5; s < 10; s++) d.Update(s, tid, crus, 1.0f, 1);
            long t0 = 9, early = -1, open = -1;
            for (long s = 10; s < 50; s++) {
                if (s >= t0 + 26) tid += new Vector2(0.5f, 0.5f);
                d.Update(s, tid, crus, 1.2f, 7, btn: s == t0 + 16 || s >= t0 + 24 ? 1 : 0);
                if (s == t0 + 24) d.TextClosed(t0, 26);
                if (s == t0 + 20) open = d.Bars?.Start ?? -1;
                if (s == t0 + 30) early = d.Bars?.Start ?? -1;
            }
            Check($"bar, {(exact ? "script" : "old guess")}: Talk {open} while the text is up, {early} after", exact ? open == -1 && early == 26 : open == 16);
        }
        Console.WriteLine(bad == 0 ? "all ok" : $"{bad} FAILED");
    }
}
