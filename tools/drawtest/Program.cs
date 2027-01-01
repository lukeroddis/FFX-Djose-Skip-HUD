// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hexa.NET.ImGui.Backends.D3D11;
using TerraFX.Interop.DirectX;
using TerraFX.Interop.Windows;
using static TerraFX.Interop.Windows.Windows;
using ID3D11Device        = TerraFX.Interop.DirectX.ID3D11Device;
using ID3D11DeviceContext = TerraFX.Interop.DirectX.ID3D11DeviceContext;
using DjoseHud;
using SkipHud;
using System.Reflection;

/* Draws the module's real HUD into a hidden window, as Fahrenheit's drawing step does in the game, and checks the
 * picture: each widget shows where it should, the title is always there, and nothing overlaps at any text size. */
unsafe class Program {
    static IDXGISwapChain* sc; static ID3D11Device* dev; static ID3D11DeviceContext* ctx;
    static int errors; static string dir = ".";

    static void save(string path) {
        byte[] px = grab(out int w, out int h);
        using var f = new BinaryWriter(File.Create(path));
        f.Write((ushort)0x4D42); f.Write(54 + w * h * 4); f.Write(0); f.Write(54); f.Write(40); f.Write(w); f.Write(-h);
        f.Write((ushort)1); f.Write((ushort)32); f.Write(0); f.Write(w * h * 4); f.Write(0); f.Write(0); f.Write(0); f.Write(0);
        for (int i = 0; i < px.Length; i += 4) { f.Write(px[i + 2]); f.Write(px[i + 1]); f.Write(px[i]); f.Write((byte)255); }
    }

    const int W0 = 1920, H0 = 1080;
    const BindingFlags ANY = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static Action? scene2;                     // switches to a second, busier moment
    static Action<string[]> only = _ => { };   // switches everything off but these settings

    // Where each widget is on the 1280 x 720 picture, and the setting that turns it on.  null: always on.
    static readonly (string name, string? setting, int x0, int y0, int x1, int y1)[] WIDGETS = [
        ("title", null, 400, 0, 850, 46), ("session chart", "show_stats", 0, 230, 420, 420), ("turbo", "show_turbo", 0, 230, 420, 470),
        ("encounters", "show_encounters", 0, 180, 420, 490), ("frame bars", "show_bars", 0, 370, 580, 720), ("log", "show_log", 860, 500, 1280, 720), ("road strip", "show_strip", 860, 0, 1280, 720)];

    /// <summary>Draws one widget at a time and none at all, and checks the picture: that widget, the title, nothing else.</summary>
    static void check_widgets(Action draw) {
        foreach (var w in WIDGETS) {
            only(w.setting is string set ? [set] : []);
            check(w.setting == null ? "everything off: only the title" : w.name, w);
        }
        // everything on, but in another area
        only([.. WIDGETS.Where(w => w.setting != null).Select(w => w.setting!)]);
        state = state with { Widgets = false };
        check("another area: only the title", WIDGETS[0]);
        state = state with { Widgets = true, Covered = true };
        only([.. WIDGETS.Where(w => w.setting != null).Select(w => w.setting!), "hide_in_menus"]);
        check("a battle or a menu, with the setting on: only the title", WIDGETS[0]);
        only(["show_stats"]);
        check("a battle or a menu, with the setting off: still there", WIDGETS[1]);
        state = state with { Covered = false };

        void check(string name, (string name, string? setting, int x0, int y0, int x1, int y1) w) {
            draw();
            byte[] px = grab(out _, out _);
            bool title = false, there = false, elsewhere = false;
            for (int y = 0; y < 720; y++) for (int x = 0; x < 1280; x++) {
                int i = (y * 1280 + x) * 4;
                if (Math.Abs(px[i] - 51) <= 1 && Math.Abs(px[i + 1] - 115) <= 1 && Math.Abs(px[i + 2] - 77) <= 1) continue;   // the background
                bool in_title = x >= 400 && x < 850 && y < 46, in_widget = x >= w.x0 && x < w.x1 && y >= w.y0 && y < w.y1;
                title |= in_title; there |= in_widget; elsewhere |= !in_title && !in_widget;
            }
            bool ok = title && there && !elsewhere;
            if (!ok) errors++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}{(ok ? "" : $"  title {title}, widget {there}, elsewhere {elsewhere}")}");
        }
    }
    /// <summary>Every text size on four screens, with full widgets: no box may overlap another or leave the screen.</summary>
    static void check_layout(Action<ImDrawListPtr, Vector2> hud) {
        int tried = 0, bad = 0;
        foreach ((int w, int h) in new[] { (1280, 720), (1600, 1200), (1920, 1080), (2560, 1440) })
        for (int size = 12; size <= 32; size++)
        foreach ((int lines, int width) in new[] { (6, 30), (20, 60), (2, 15) })
        for (int scene = 0; scene < SCENES; scene++) {
            full(scene, size, lines, width);
            ImGuiImplD3D11.NewFrame();
            var io = ImGui.GetIO(); io.DisplaySize = new(w, h); io.DeltaTime = 0.016f;
            ImGui.NewFrame();
            var boxes = Paint.Boxes = [];
            hud(ImGui.GetBackgroundDrawList(), new(w, h));
            Paint.Boxes = null;
            ImGui.Render();
            tried++;
            string? why = boxes.Count < 7 ? $"only {boxes.Count} boxes" : null;
            for (int i = 0; i < boxes.Count; i++) {
                var a = boxes[i];
                if (a.min.X < 0 || a.min.Y < 0 || a.max.X > w || a.max.Y > h || a.max.X - a.min.X < 40 || a.max.Y - a.min.Y < 15) why ??= $"box {i} {a} off the screen or tiny";
                for (int j = 0; j < i; j++) {
                    var b = boxes[j];
                    if (a.min.X < b.max.X && b.min.X < a.max.X && a.min.Y < b.max.Y && b.min.Y < a.max.Y) why ??= $"box {i} {a} over box {j} {b}";
                }
            }
            if (why != null && bad++ < 8) Console.WriteLine($"FAIL {w}x{h} size {size}, log {lines} at {width}%, scene {scene}: {why}");
        }
        errors += bad;
        Console.WriteLine($"{(bad == 0 ? "ok  " : "FAIL")} nothing overlaps: {tried} layouts, {bad} bad");
    }
    static Action<long, int> spin = (_, _) => { };   // the bars at the moment he lets go, after this Spin and Stay

    /// <summary>Every Spin, with and without a Stay: its text must be under the Crusader's bar.</summary>
    static void check_spin(Action draw) {
        string missing = "";
        only(["show_bars"]);
        for (int stay = 0; stay <= 1; stay++)
        for (int n = 1; n <= 30; n++) {
            spin(n, stay);
            var boxes = Paint.Boxes = [];
            draw();
            Paint.Boxes = null;
            var box = boxes.MaxBy(q => q.max.Y - q.min.Y);   // the title is the other one
            byte[] px = grab(out int w, out _);
            float k = (box.max.Y - box.min.Y) / 176f;        // no verdict yet: the box is 176 high
            int lit = 0;
            for (int y = (int)(box.min.Y + 149 * k); y < box.min.Y + 165 * k; y++) for (int x = (int)box.min.X + 4; x < box.max.X - 4; x++) {
                int i = (y * w + x) * 4;
                if (px[i] > 140 && px[i + 1] > 140 && px[i + 2] > 140) lit++;
            }
            if (lit < 30) missing += $" {n}{(stay > 0 ? "+1" : "")}";
            if (n is 1 or 8 or 10 or 14 or 19 or 25) save(Path.Combine(dir, $"spin_{stay}_{n:00}.bmp"));
        }
        if (missing != "") errors++;
        Console.WriteLine(missing == "" ? "ok   Spin is written under the bar at every length" : "FAIL no Spin text under the bar at Spin (+ Stay)" + missing);
    }
    const int SCENES = 3;
    static Action<int, int, int, int> full = (_, _, _, _) => { };   // scene, text size, log lines, log width

    static byte[] grab(out int w, out int h) {
        ID3D11Texture2D* back, copy; sc->GetBuffer(0, __uuidof<ID3D11Texture2D>(), (void**)&back);
        D3D11_TEXTURE2D_DESC d; back->GetDesc(&d);
        d.Usage = D3D11_USAGE.D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = 0x20000; d.MiscFlags = 0;
        dev->CreateTexture2D(&d, null, &copy); ctx->CopyResource((ID3D11Resource*)copy, (ID3D11Resource*)back);
        D3D11_MAPPED_SUBRESOURCE m; ctx->Map((ID3D11Resource*)copy, 0, D3D11_MAP.D3D11_MAP_READ, 0, &m);
        w = (int)d.Width; h = (int)d.Height;
        byte[] px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) new ReadOnlySpan<byte>((byte*)m.pData + y * m.RowPitch, w * 4).CopyTo(px.AsSpan(y * w * 4));
        ctx->Unmap((ID3D11Resource*)copy, 0); copy->Release(); back->Release();
        return px;
    }

    /// <summary>What the HUD is told to draw.  The checks change it between pictures.</summary>
    static HudState state = null!;

    /// <summary>The module's real draw_hud, on a made-up moment of an attempt.  Road markers are off: they read the game's memory.</summary>
    static Action<ImDrawListPtr, Vector2> sample_hud() {
        Type tm = typeof(DjoseHudModule);
        object m = RuntimeHelpers.GetUninitializedObject(tm), st = RuntimeHelpers.GetUninitializedObject(typeof(DjoseHudSettings));
        foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
            f.SetValue(st, f.FieldType == typeof(FhSettingToggle) ? new FhSettingToggle(f.Name, f.Name != "show_ground")
                : new FhSettingNumber(f.Name, f.Name == "log_lines" ? 6 : f.Name == "log_width" ? 30 : 18, min: 1, max: 100, step: 1, integers_only: true));
        void Set(string n, object? v) => (tm.GetField(n, ANY) ?? throw new MissingFieldException(n)).SetValue(m, v);
        Set("_settings", st);
        List<Positions> trail = [];
        for (int i = 0; i < 40; i++) trail.Add(new(new(-90 + i, 20 + 2 * i), new(-96.6f, -32.1f), 1.2f, new(-80 + i, 60 + 2 * i), new(-70 + i, 90 + 2 * i), new(-60, 30)));
        state = new(
            Widgets: true, Covered: false, Area: Highroad.AREA,
            Log: [new(5000, "Talk on X-1: 44\u00b0 left, 7.0 u away, 1-line text, Talk 26", LogKind.Talk),
                  new(5052, "Trigger: Talk 26, Run 26, a deliberately long line to see the wrapping at work", LogKind.Trigger),
                  new(5188, "Hold 136: right  (Spin 7, Stay 0)", LogKind.Good)],
            Bars: new(5000, 5200, 26, 26, 136, 188, 0, "X-1", "SUCCESS", true, false, false),
            Trail: [.. trail], Results: [5, 3, 3, 2, 1, 1, 0],
            Closeups: [new(Area.Crusader, new(-80, 0), 90f, 1f)],
            Turbo: new(74.35, 21.6, 0.9, [(26, 5), (27, 32), (28, 4)], [(39, 11), (40, 26), (41, 1)], [40, 33, 6]),
            Encounters: new(true, 74, 47, null, 0, "X-1"), Frame: 5210, Attempt: 7, OnMap: true, ExtraSteps: 0, CounterJumps: 0);
        only = names => {
            foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
                if (f.FieldType == typeof(FhSettingToggle)) f.SetValue(st, new FhSettingToggle(f.Name, names.Contains(f.Name)));
        };
        full = (scene, size, lines, width) => {
            foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
                f.SetValue(st, f.FieldType == typeof(FhSettingToggle) ? new FhSettingToggle(f.Name, f.Name != "show_ground" && (f.Name != "show_debug" || scene == 1))
                    : new FhSettingNumber(f.Name, f.Name == "log_lines" ? lines : f.Name == "log_width" ? width : size, min: 1, max: 100, step: 1, integers_only: true));
            string result = scene == 0 ? "SUCCESS" : "FAIL, Priest position: 5.9 u not far enough past the Priest (there before Elma); the pincer was timed right (ended 63 u from the Priest)";
                        Closeup crus = new(Area.Crusader, new(-80, 0), 90f, 1f), w3 = new(Area.W3, Highroad.W3, 70f, 1f), tid = new(Area.Tidus, new(430, 660), 56f, 1f);
            state = state with {
                Bars = new(5000, 5200, 26, 26, 136, 188, 0, "X-1", result, scene == 0, false, false),
                Results = scene == 0 ? [1, 0, 0, 0, 0, 2, 0] : [5, 3, 3, 2, 1, 1, 1],
                Closeups = scene == 0 ? [crus] : scene == 1 ? [w3, tid] : [crus, w3, tid],
                Log = [.. Enumerable.Range(0, 30).Select(i => new LogLine(i, "Talk on X-1: 44 left, 7.0 u away, 1-line text, Talk 26", LogKind.Talk))],
            };
        };
        spin = (n, stay) => state = state with { Bars = new(5000, 5000 + Holds.PRAY + n + stay, 26, 26, null, Holds.PRAY + n + stay, stay, "X-1", null, false, false, false) };
        // a second, busier moment for the later frames: a failed attempt, every close-up, the debug line, no turbo seen yet
        scene2 = () => state = state with {
            Results = [0, 0, 1, 0, 0, 0, 0],
            Bars = new(5000, 5190, 26, 25, 134, 186, 1, "X", "FAIL: Hold too long", false, false, false, Pauses: 1),
            Turbo = TurboStats.NONE, Encounters = new(true, 341, 0, 118, 12, "X", 430, [181, 297]),
            Closeups = [new(Area.Crusader, new(-80, 0), 90f, 0.5f), new(Area.W3, Highroad.W3, 70f, 1f), new(Area.Tidus, new(430, 660), 56f, 1f)],
        };
        var draw_hud = tm.GetMethod("draw_hud", ANY)!.CreateDelegate<Action<ImDrawListPtr, Vector2, HudState>>(m);
        return (dl, display) => draw_hud(dl, display, state);
    }

    static int Main(string[] args) {
        if (args.Length > 0) dir = args[0];
        HWND hwnd; fixed (char* c = "STATIC", t = "draw test")
            hwnd = CreateWindowExW(0, c, t, 0, 0, 0, W0, H0, HWND.NULL, HMENU.NULL, HINSTANCE.NULL, null);
        DXGI_SWAP_CHAIN_DESC sd = default;
        sd.BufferDesc.Width = W0; sd.BufferDesc.Height = H0; sd.BufferDesc.Format = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM;
        sd.SampleDesc.Count = 1; sd.BufferUsage = 0x20; sd.BufferCount = 1; sd.OutputWindow = hwnd; sd.Windowed = 1;
        IDXGISwapChain* s; ID3D11Device* d; ID3D11DeviceContext* x;
        int hr = DirectX.D3D11CreateDeviceAndSwapChain(null, D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, HMODULE.NULL, 0, null, 0, 7, &sd, &s, &d, null, &x);
        if (hr < 0) { Console.WriteLine($"no device {hr:X}"); return 2; }
        sc = s; dev = d; ctx = x;

        ImGui.SetCurrentContext(ImGui.CreateContext()); var fio = ImGui.GetIO(); fio.IniFilename = null; ImGuiImplD3D11.SetCurrentContext(ImGui.GetCurrentContext());
        ImGuiImplD3D11.Init(new ID3D11DevicePtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11Device*)d),
                            new ID3D11DeviceContextPtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11DeviceContext*)x));
        var hud = sample_hud();

        void draw() {
            ID3D11Resource* back; sc->GetBuffer(0, __uuidof<ID3D11Texture2D>(), (void**)&back);
            D3D11_TEXTURE2D_DESC size; ((ID3D11Texture2D*)back)->GetDesc(&size);
            ID3D11RenderTargetView* rtv; dev->CreateRenderTargetView(back, null, &rtv); back->Release();
            float* col = stackalloc float[] { 0.2f, 0.45f, 0.3f, 1f };
            ctx->OMSetRenderTargets(1, &rtv, null); ctx->ClearRenderTargetView(rtv, col);
            ImGuiImplD3D11.NewFrame();
            var io = ImGui.GetIO(); io.DisplaySize = new(size.Width, size.Height); io.DeltaTime = 0.016f;
            ImGui.NewFrame();
            hud(ImGui.GetBackgroundDrawList(), io.DisplaySize);
            ImGui.Render(); ImGuiImplD3D11.RenderDrawData(ImGui.GetDrawData());
            ctx->OMSetRenderTargets(0, null, null); rtv->Release();
        }
        for (int i = 0; i < 3; i++) draw();
        save(Path.Combine(dir, "hud_1920.bmp"));
        scene2!(); draw();
        save(Path.Combine(dir, "hud_1920_busy.bmp"));
        int r = sc->ResizeBuffers(1, 1280, 720, DXGI_FORMAT.DXGI_FORMAT_UNKNOWN, 0);
        if (r < 0) { errors++; Console.WriteLine($"resize failed {r:X}"); }
        draw();
        save(Path.Combine(dir, "hud_1280_busy.bmp"));
        check_widgets(draw); check_spin(draw); check_layout(hud);
        Console.WriteLine($"{errors} errors");
        return errors == 0 ? 0 : 1;
    }
}
