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
            var (fr, n, skip, miss, gaps) = m.Total; double got = n == 0 ? 0 : fr * TurboMeter.FRAME_MS / n;
            // a steady turbo has to slip a frame this often to keep its speed (up to every 3 frames)
            double want = Math.Min(100, 100 * (ms / TurboMeter.FRAME_MS - 2)), sk = 100.0 * skip / gaps, mi = 100.0 * miss / gaps;
            Check($"turbo {ms} ms -> {got:F2} ({n} presses), skipped {sk:F1}% (steady: {want:F1}%), missed {mi:F1}%", Math.Abs(got - ms) < 0.5 && (ms < 68 || Math.Abs(sk + mi - want) < 3));
        }
        // (much faster turbos are not tested: the once-a-frame look then catches a changing mix of downs and ups, and the
        // meter may show about 67 ms, something slower, or nothing)
        var h = new TurboMeter();   // a person mashing 7 times a second, and single presses
        for (long f = 0, at = 0; f < 3000; f++) { if (f >= at + 5) at = f + rnd.Next(-1, 2); h.Step(f, f - at is >= 0 and < 2); }
        Check($"mashing not counted ({h.Total.presses} presses)", h.Total.presses == 0);

        // talks: text up from +8, control back at +24, first move at +26 on some talks only
        var tm = new TalkMeter();
        void Talk(long t0, int close, bool two) {
            for (long s = t0 + 1; s < t0 + 180; s++) {
                TalkText x = s < t0 + close ? (two ? TalkText.TwoLine : TalkText.OneLine) : s < t0 + 170 ? TalkText.Closed : TalkText.None;
                tm.Step(s, x, t0);
            }
        }
        Talk(1000, 24, false); Talk(1200, 37, true); Talk(1400, 25, false); Talk(1600, 38, true);
        Talk(1800, 25, false);  Talk(2000, 110, true);   // the last like the item talk: left out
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
                if (s == t0 + 24) d.TextClosed(1, t0, 26);
                if (s == t0 + 20) open = d.Bars?.Start ?? -1;
                if (s == t0 + 30) early = d.Bars?.Start ?? -1;
            }
            Check($"bar, {(exact ? "script" : "old guess")}: Talk {open} while the text is up, {early} after", exact ? open == -1 && early == 26 : open == 16);
        }

        {   // a turbo that loses 1 press in 20 altogether
            var m = new TurboMeter(); int beat = 0; double next = 5; bool down = false, lost = false;
            for (long g = 0; g < 9000; g++) {
                double t = g * TurboMeter.FRAME_MS;
                while (next <= t) { down = !down; if (down) lost = ++beat % 20 == 0; next += 70.0 / 2; }
                m.Step(g, down && !lost);
            }
            var (fr, n, skip, miss, gaps) = m.Total;
            Check($"1 press in 20 lost: {fr * TurboMeter.FRAME_MS / n:F2} ms, missed {100.0 * miss / gaps:F1}%", Math.Abs(100.0 * miss / gaps - 5.2) < 1.5 && Math.Abs(fr * TurboMeter.FRAME_MS / n - 70) < 1);
        }

        {   // the log goes quiet while the HUD is not drawn, and catches up after
            List<string> o = []; var g = new LogGate(o.Add);
            g.Add("a", true); g.Add("Hold 1", false); g.Add("Hold 2", false); g.Update(false);
            Check("log quiet without the HUD", o.Count == 2 && o[0] == "a" && !o.Any(x => x.Contains("Hold")));
            g.Update(true); g.Update(true); g.Add("b", true);
            Check("held lines written once it is back", string.Join("|", o.Skip(3)) == "Hold 1|Hold 2|b");
        }

        // the sessions file: one line per session, rewritten in place, other lines and typed notes left alone
        string csv = Path.Join(Path.GetTempPath(), $"djosehud_test_{Guid.NewGuid():N}.csv");
        try {
            var file = new SessionFile(csv); var t1 = new DateTime(2026, 12, 26, 11, 0, 0); var t2 = t1.AddHours(1);
            SessionRow Row(DateTime at, int ok) => new(at, at.AddMinutes(5), "0.2.0", "jp", 9, [ok, 1, 0, 0, 0, 2, 0], 74.02, 640, 21.4, 0.8, [(26, 7), (27, 3)], [(39, 4)], [9, 7, 2]);
            file.Write(Row(t1, 3) with { Kinds = new int[7], Steps = [0, 0, 0], One = [], Two = [] });
            Check("empty session not written", !File.Exists(csv));
            file.Write(Row(t1, 3)); file.Write(Row(t1, 4));
            var l = File.ReadAllLines(csv); l[1] += "Steam 72, new pad"; File.WriteAllLines(csv, l);
            file.Write(Row(t1, 5)); file.Write(Row(t2, 0)); file.Write(Row(t2, 1));
            l = File.ReadAllLines(csv); foreach (string x in l) Console.WriteLine("     " + x);
            Check("two lines and the header, notes kept", l.Length == 3 && l[1].EndsWith(",Steam 72, new pad") && l[1].Contains(",9,8,5,62.5,"));
            Check("columns match the header", l[2].Split(',').Length == SessionFile.Header.Split(',').Length);
            using (File.Open(csv, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
                bool threw = false; try { file.Write(Row(t2, 2)); } catch (IOException) { threw = true; }
                Check("open in another program: reported, not lost", threw);
            }
            // a file from version 0.2.0, without the two beat columns
            string[] cols = SessionFile.Header.Split(','); var keep = cols.Select((c, i) => (c, i)).Where(x => x.c is not ("turbo_skipped_pct" or "turbo_missed_pct")).Select(x => x.i).ToArray();
            string[] now = File.ReadAllLines(csv);
            File.WriteAllLines(csv, now.Select(x => { var c = x.Split(',', cols.Length); return string.Join(",", keep.Select(i => c[i])); }));
            file.Write(Row(t2, 1)); l = File.ReadAllLines(csv);
            Check("older file brought over, notes kept", l.Length == 3 && l[0] == SessionFile.Header && l[1].Contains(",74.02,640,,,10,") && l[1].EndsWith(",Steam 72, new pad") && l[2].Contains(",74.02,640,21.4,0.8,10,"));
            file.Write(Row(t2, 2)); Check("saved once it is closed", File.ReadAllLines(csv)[2].Contains(",9,5,2,40.0,"));
        }
        finally { File.Delete(csv); File.Delete(csv + ".tmp"); }
        Console.WriteLine(bad == 0 ? "all ok" : $"{bad} FAILED");
    }
}
