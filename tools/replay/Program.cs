// usage: dotnet run -- path/to/session.csv [language] [--bars]
using System.Globalization;
using System.Numerics;
using DjoseHud;

var inv = CultureInfo.InvariantCulture;
var turbo = new TurboMeter();   // the log has the talk button only, which reads 0 while a text is up
Language.Current = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null;
Detector? det = null;
long? showAt = null;   // --bars: show the bars 100 frames after each talk
bool bars = args.Contains("--bars");
det = new Detector(line => {
    (long step, string text, _) = line;
    Console.WriteLine($"f{step}  attempt {det?.Number ?? 1}  {text}");
    if (bars && text.StartsWith("Talk on")) showAt = step + 100;
    // --bars: what the frame bars show once the result is in
    if (bars && text.StartsWith("RESULT") && det!.Bars is BarsState b)
        Console.WriteLine($"      bars: talk +{b.Now - b.TalkAt}  Talk {b.Talk}  Run {b.Run}  Hold {b.Hold}  script {b.ToRelease}  Stay {b.Stay}  spot {b.Spot}  result {b.Result}");
});

det.Result = kd => Console.WriteLine($"      kind: {Outcomes.NAMES[(int)kd]}");

var lines = File.ReadLines(args[0]).GetEnumerator();
lines.MoveNext();
var head = lines.Current.Split(',').Select((h, i) => (h, i)).ToDictionary(p => p.h, p => p.i);
int lastBattle = -1;
long? lastFrame = null;
bool enc_on = false;
(Positions at, int priority, int button) last = default;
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
    enc_on = F("enc_on") == "1";
    int battle = F("battle") == "" ? 0 : int.Parse(F("battle"), inv);
    if (battle != lastBattle) {
        if (lastBattle != -1) det!.Battle(battle);
        lastBattle = battle;
    }
    if (battle != 0) { lastFrame = null; continue; }
    if (F("cx") == "" || F("tx") == "" || (F("cx") == "0.0" && F("cz") == "0.0")) { det!.Lost(); lastFrame = null; continue; }
    var tid  = new Vector2(float.Parse(F("tx"), inv), float.Parse(F("tz"), inv));
    var crus = new Vector2(float.Parse(F("cx"), inv), float.Parse(F("cz"), inv));
    float crot = float.Parse(F("crot"), inv);
    int prio = F("w_prio") == "" ? 0 : int.Parse(F("w_prio"), inv);
    Vector2? choco = null, clasko = null, elma = null;   // first of each in 'others' (id:x:z;...), as the logger takes them
    foreach (var item in F("others").Split(';', StringSplitOptions.RemoveEmptyEntries)) {
        var q = item.Split(':'); int id = Convert.ToInt32(q[0], 16);
        var v = new Vector2(float.Parse(q[1], inv), float.Parse(q[2], inv));
        if (id == Characters.CHOCOBO && choco == null) choco = v;
        if (id == Characters.CLASKO && clasko == null) clasko = v;
        if (id == Characters.ELMA && elma == null) elma = v;
    }
    // The log has no row for frames where nothing changed; the game (and the mod) still runs them: replay them as still.
    if (lastFrame is long lf && frame - lf > 1 && frame - lf < 600)
        for (long g = lf + 1; g < frame; g++) Step(g, last.at, last.priority, last.button);
    int btn = F("talk_btn") == "" ? 0 : int.Parse(F("talk_btn"), inv);
    last = (new(tid, crus, crot, choco, clasko, elma), prio, btn);
    Step(frame, last.at, last.priority, last.button);
    lastFrame = frame;
}
det!.Finish("log ended");
Console.WriteLine($"steps {string.Join(" ", det!.Steps)}");
TurboCount t = turbo.Total;
if (t.Presses > 0) Console.WriteLine($"turbo {t.Ms:F2} ms per press, {t.Presses} presses, skipped {t.SkipPct:F1}%, missed {t.MissPct:F1}%");

void Step(long step, Positions at, int priority, int button) {
    det!.Encounters.On = enc_on;
    det.Update(step, at, priority, button);
    Show(step);
    turbo.Step(step, button != 0);
}

void Show(long f) {
    if (showAt != f || det!.Bars is not BarsState b) return;
    showAt = null;
    Console.WriteLine($"      bars at talk +100: Talk {(b.TalkUnknown ? "?" : b.Talk)}  Run {(b.Still ? "(still)" : b.Run?.ToString() ?? "running")}");
}
