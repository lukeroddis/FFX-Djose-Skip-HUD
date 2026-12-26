// usage: dotnet run -- path/to/live_XXXX.csv [language]
using System.Globalization;
using System.Numerics;
using DjoseHud;

var inv = CultureInfo.InvariantCulture;
if (args[0] == "--turbo-test") { TurboTest.Run(); return; }   // made-up turbos and talks with known answers
var turbo = new TurboMeter();   // the log has the talk button only, which reads 0 while a text is up
Djose.Lang = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null;
int attempt = 1;
Detector? det = null;
long? showAt = null;   // --bars: show the bars 100 frames after each talk
bool bars = args.Contains("--bars");
det = new Detector((step, text, kind) => {
    Console.WriteLine($"f{step}  attempt {det?.Number ?? 1}  {text}");
    if (bars && text.StartsWith("Talk on")) showAt = step + 100;
    // --bars: what the frame bars show once the result is in
    if (bars && text.StartsWith("RESULT") && det!.Bars is BarsState b)
        Console.WriteLine($"      bars: talk +{b.Now - b.Talk}  Talk {b.Start}  Run {b.Run}  Hold {b.Hold}  script {b.Script}  Stay {b.Stay}  spot {b.Spot}  result {b.Result}");
});

det.Result = kd => Console.WriteLine($"      kind: {Djose.KINDS[kd]}");

var lines = File.ReadLines(args[0]).GetEnumerator();
lines.MoveNext();
var head = lines.Current.Split(',').Select((h, i) => (h, i)).ToDictionary(p => p.h, p => p.i);
int lastBattle = -1;
long? lastFrame = null;
(Vector2, Vector2, float, int, Vector2?, Vector2?, int) lastArgs = default;
// The logger writes a row whenever anything changes, sometimes several per frame: use the last row of each frame
// (the state at the end of the frame, as the mod sees it after the game's main loop).
IEnumerable<string[]> LastPerFrame() {
    string[]? held = null; int fi = head["frame"];
    while (lines.MoveNext()) {
        var r = lines.Current.Split(',');   // 'others' uses ';' and ':' inside, never commas
        if (held != null && held[fi] != r[fi]) yield return held;
        held = r;
    }
    if (held != null) yield return held;
}
foreach (var c in LastPerFrame()) {
    string F(string k) => head.TryGetValue(k, out int i) && i < c.Length ? c[i] : "";
    if (F("frame") == "") continue;
    long frame = long.Parse(F("frame"), inv);
    int battle = F("battle") == "" ? 0 : int.Parse(F("battle"), inv);
    if (battle != lastBattle) {
        if (lastBattle != -1) det!.Battle(battle, F("formation") == "" ? 0 : int.Parse(F("formation"), inv));
        lastBattle = battle;
    }
    if (battle != 0) { lastFrame = null; continue; }
    if (F("cx") == "" || F("tx") == "" || (F("cx") == "0.0" && F("cz") == "0.0")) { det!.Lost(); lastFrame = null; continue; }
    var tid  = new Vector2(float.Parse(F("tx"), inv), float.Parse(F("tz"), inv));
    var crus = new Vector2(float.Parse(F("cx"), inv), float.Parse(F("cz"), inv));
    float crot = float.Parse(F("crot"), inv);
    int prio = F("w_prio") == "" ? 0 : int.Parse(F("w_prio"), inv);
    if (F("speed") != "") det!.GameSpeed(int.Parse(F("speed"), inv));
    Vector2? choco = null, lead = null;   // first of each in 'others' (id:x:z;...), as the logger takes them
    foreach (var item in F("others").Split(';', StringSplitOptions.RemoveEmptyEntries)) {
        var q = item.Split(':'); int id = Convert.ToInt32(q[0], 16);
        var v = new Vector2(float.Parse(q[1], inv), float.Parse(q[2], inv));
        if (id == Djose.CHOCO && choco == null) choco = v;
        if (id == Djose.LEAD && lead == null) lead = v;
    }
    // The log has no row for frames where nothing changed; the game (and the mod) still runs them: replay them as still.
    if (lastFrame is long lf && frame - lf > 1 && frame - lf < 600 && lastArgs is var (lt, lc, lr, lp, lch, lld, lb))
        for (long g = lf + 1; g < frame; g++) { det!.Update(g, lt, lc, lr, lp, lch, lld, lb); Show(g); turbo.Step(g, lb != 0); }
    int btn = F("talk_btn") == "" ? 0 : int.Parse(F("talk_btn"), inv);
    det!.Update(frame, tid, crus, crot, prio, choco, lead, btn); Show(frame);
    turbo.Step(frame, btn != 0);
    lastFrame = frame; lastArgs = (tid, crus, crot, prio, choco, lead, btn);
    attempt = det!.Number;
}
det!.Finish("log ended");
Console.WriteLine($"steps {string.Join(" ", det!.Steps)}");
var (tf, tn, ts, tm, tg) = turbo.Total;
if (tn > 0) Console.WriteLine($"turbo {tf * TurboMeter.FRAME_MS / tn:F2} ms per press, {tn} presses, skipped {100.0 * ts / tg:F1}%, missed {100.0 * tm / tg:F1}%");

void Show(long f) {
    if (showAt != f || det!.Bars is not BarsState b) return;
    showAt = null;
    Console.WriteLine($"      bars at talk +100: Talk {(b.Unknown ? "?" : b.Start)}  Run {(b.Still ? "(still)" : b.Run?.ToString() ?? "running")}");
}
