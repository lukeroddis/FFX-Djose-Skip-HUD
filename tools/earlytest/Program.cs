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
using System.Reflection;

/* A window whose Present entry is first pointed at a stand-in for the patched Present: it copies the picture (as OBS
 * does), then draws a second ImGui overlay (as Fahrenheit does), then really presents.  EarlyDraw then goes in front.
 * The copy must hold our title and not the second overlay. */
unsafe class Program {
    static IDXGISwapChain* sc; static ID3D11Device* dev; static ID3D11DeviceContext* ctx;
    static delegate* unmanaged[Stdcall]<IDXGISwapChain*, uint, uint, int> real;
    static ImGuiContextPtr fh; static int frame, errors; static string dir = ".";
    [DllImport("kernel32.dll")] static extern int VirtualProtect(void* a, nuint n, uint p, uint* o);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static int patched_present(IDXGISwapChain* s, uint a, uint b) {
        try {
            if (frame is 5 or 12 or 25) save(Path.Combine(dir, $"obs_{frame}.bmp"));
            if (keep_last) last = grab(out _, out _);
            if (ImGui.GetCurrentContext() != fh) { errors++; Console.WriteLine("context not restored"); }
            ID3D11RenderTargetView* bound; ctx->OMGetRenderTargets(1, &bound, null);
            if (bound == null) { errors++; Console.WriteLine("render target not restored"); } else bound->Release();
            ImGuiImplD3D11.NewFrame();
            var io = ImGui.GetIO(); io.DisplaySize = new(W0, H0); io.DeltaTime = 0.016f;
            ImGui.NewFrame();
            ImGui.GetForegroundDrawList().AddRectFilled(new(20, 300), new(300, 400), 0xFF0000FF);
            ImGui.GetForegroundDrawList().AddText(new(30, 340), 0xFFFFFFFF, "old overlay (Fahrenheit)");
            ImGui.Render(); ImGuiImplD3D11.RenderDrawData(ImGui.GetDrawData());
            if (frame is 5 or 12 or 25) save(Path.Combine(dir, $"screen_{frame}.bmp"));
        } catch (Exception e) { errors++; Console.WriteLine(e); }
        return real(s, a, b);
    }

    static void save(string path) {
        byte[] px = grab(out int w, out int h);
        using var f = new BinaryWriter(File.Create(path));
        f.Write((ushort)0x4D42); f.Write(54 + w * h * 4); f.Write(0); f.Write(54); f.Write(40); f.Write(w); f.Write(-h);
        f.Write((ushort)1); f.Write((ushort)32); f.Write(0); f.Write(w * h * 4); f.Write(0); f.Write(0); f.Write(0); f.Write(0);
        for (int i = 0; i < px.Length; i += 4) { f.Write(px[i + 2]); f.Write(px[i + 1]); f.Write(px[i]); f.Write((byte)255); }
    }

    const int W0 = 1920, H0 = 1080;
    const BindingFlags ANY = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>The module's real draw_hud, on a made-up moment of an attempt.  Road markers are off: they read the game's memory.</summary>
    static Action? scene2;
    static Action<string[]> only = _ => { };   // switches everything off but these settings

    // Where each widget is on the 1280 x 720 picture, and the setting that turns it on.  null: always on.
    static readonly (string name, string? setting, int x0, int y0, int x1, int y1)[] WIDGETS = [
        ("title", null, 400, 0, 850, 46), ("session chart", "show_stats", 0, 230, 420, 420), ("turbo", "show_turbo", 0, 230, 420, 470),
        ("frame bars", "show_bars", 0, 370, 580, 720), ("log", "show_log", 860, 500, 1280, 720), ("road strip", "show_strip", 860, 0, 1280, 720)];

    /// <summary>Draws one widget at a time and none at all, and checks what the recorder sees: that widget, the title, nothing else.</summary>
    static void check_widgets(Action present) {
        foreach (var w in WIDGETS) {
            only(w.setting is string set ? [set] : []);
            present();
            byte[] px = last!;
            bool title = false, there = false, elsewhere = false;
            for (int y = 0; y < 720; y++) for (int x = 0; x < 1280; x++) {
                int i = (y * 1280 + x) * 4;
                if (Math.Abs(px[i] - 51) <= 1 && Math.Abs(px[i + 1] - 115) <= 1 && Math.Abs(px[i + 2] - 77) <= 1) continue;   // the background
                bool in_title = x >= 400 && x < 850 && y < 46, in_widget = x >= w.x0 && x < w.x1 && y >= w.y0 && y < w.y1;
                title |= in_title; there |= in_widget; elsewhere |= !in_title && !in_widget;
            }
            bool ok = title && there && !elsewhere;
            if (!ok) errors++;
            Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {(w.setting == null ? "everything off: only the title" : w.name)}{(ok ? "" : $"  title {title}, widget {there}, elsewhere {elsewhere}")}");
        }
    }
    /// <summary>Every text size on four screens, with full widgets: no box may overlap another or leave the screen.</summary>
    static void check_layout(Action<ImDrawListPtr, Vector2> hud) {
        ImGui.SetCurrentContext(fh);
        int tried = 0, bad = 0;
        foreach ((int w, int h) in new[] { (1280, 720), (1600, 1200), (1920, 1080), (2560, 1440) })
        for (int size = 12; size <= 32; size++)
        foreach ((int lines, int width) in new[] { (6, 30), (20, 60), (2, 15) })
        for (int scene = 0; scene < SCENES; scene++) {
            full(scene, size, lines, width);
            ImGuiImplD3D11.NewFrame();
            var io = ImGui.GetIO(); io.DisplaySize = new(w, h); io.DeltaTime = 0.016f;
            ImGui.NewFrame();
            var boxes = DjoseHudModule.Boxes = [];
            hud(ImGui.GetForegroundDrawList(), new(w, h));
            DjoseHudModule.Boxes = null;
            ImGui.Render();
            tried++;
            string? why = boxes.Count < 6 ? $"only {boxes.Count} boxes" : null;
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
    const int SCENES = 3;
    static Action<int, int, int, int> full = (_, _, _, _) => { };   // scene, text size, log lines, log width

    static byte[]? last; static bool keep_last;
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

    static Action<ImDrawListPtr, Vector2> sample_hud() {
        Type tm = typeof(DjoseHudModule);
        object m = RuntimeHelpers.GetUninitializedObject(tm), st = RuntimeHelpers.GetUninitializedObject(typeof(DjoseHudSettings));
        foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
            f.SetValue(st, f.FieldType == typeof(FhSettingToggle) ? new FhSettingToggle(f.Name, f.Name != "show_ground")
                : new FhSettingNumber(f.Name, f.Name == "log_lines" ? 6 : f.Name == "log_width" ? 30 : 18, min: 1, max: 100, step: 1, integers_only: true));
        void Set(string n, object? v) => (tm.GetField(n, ANY) ?? throw new MissingFieldException(n)).SetValue(m, v);
#pragma warning disable CS9216   // only stored through reflection, never locked as an object
        Set("_lock", new System.Threading.Lock());
#pragma warning restore CS9216
        Set("_settings", st); Set("_on_map", true); Set("_attempt", 7); Set("_frame", 5210u);
        Set("_kinds", new[] { 5, 3, 3, 2, 1, 1, 0 });
        Set("_bars", new BarsState(5000, 5200, 26, 26, 136, 188, 0, "X-1", "SUCCESS", true, false, false));
        Set("_log", new List<(long f, string t, EvKind k)> { (5000, "Talk on X-1: 44\u00b0 left, 7.0 u away, 1-line text, Talk 26", EvKind.Talk),
            (5052, "Trigger: Talk 26, Run 26, a deliberately long line to see the wrapping at work", EvKind.Trigger), (5188, "Hold 136: right  (Spin 7, Stay 0)", EvKind.Good) });
        Set("_turbo_stats", new TurboStats(74.35, 21.6, 0.9, [(26, 5), (27, 32), (28, 4)], [(39, 11), (40, 26), (41, 1)], [40, 33, 6]));
        var snaps = new List<Snap>();
        for (int i = 0; i < 40; i++) snaps.Add(new Snap(new Vector2(-90 + i, 20 + 2 * i), new Vector2(-96.6f, -32.1f), 1.2f,
            (Vector2?)new Vector2(-80 + i, 60 + 2 * i), (Vector2?)new Vector2(-70 + i, 90 + 2 * i), (Vector2?)new Vector2(-60, 30)));
        Set("_snaps", snaps);
        Set("_closeups", new Closeup[] { new(Area.Crusader, new(-80, 0), 90f, 1f) });
        only = names => {
            foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
                if (f.FieldType == typeof(FhSettingToggle)) f.SetValue(st, new FhSettingToggle(f.Name, names.Contains(f.Name)));
        };
        full = (scene, size, lines, width) => {
            foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
                f.SetValue(st, f.FieldType == typeof(FhSettingToggle) ? new FhSettingToggle(f.Name, f.Name != "show_ground" && (f.Name != "show_debug" || scene == 1))
                    : new FhSettingNumber(f.Name, f.Name == "log_lines" ? lines : f.Name == "log_width" ? width : size, min: 1, max: 100, step: 1, integers_only: true));
            string result = scene == 0 ? "SUCCESS" : "FAIL, Priest position: on the edge (0.3 u outside the strip, about 1 in 6 work); the pincer was timed right (ended 63 u from the Priest)";
            Set("_bars", new BarsState(5000, 5200, 26, 26, 136, 188, 0, "X-1", result, scene == 0, false, false));
            Set("_kinds", scene == 0 ? new[] { 1, 0, 0, 0, 0, 2, 0 } : new[] { 5, 3, 3, 2, 1, 1, 1 });
            Closeup crus = new(Area.Crusader, new(-80, 0), 90f, 1f), w3 = new(Area.W3, Djose.W3, 70f, 1f), tid = new(Area.Tidus, new(430, 660), 56f, 1f);
            Set("_closeups", scene == 0 ? new[] { crus } : scene == 1 ? new[] { w3, tid } : new[] { crus, w3, tid });
            Set("_log", Enumerable.Range(0, 30).Select(i => ((long)i, "Talk on X-1: 44 left, 7.0 u away, 1-line text, Talk 26", EvKind.Talk)).ToList());
        };
        // a second, busier moment for the later frames: a failed attempt, every close-up, the debug line, no turbo seen yet
        scene2 = () => {
            Set("_kinds", new[] { 0, 0, 1, 0, 0, 0, 0 });
            Set("_bars", new BarsState(5000, 5190, 26, 25, 134, 185, 1, "X", "FAIL: Clasko too fast", false, false, false));
            Set("_turbo_stats", new TurboStats(null, 0, 0, [], [], [0, 0, 0]));
            Set("_closeups", new Closeup[] { new(Area.Crusader, new(-80, 0), 90f, 0.5f), new(Area.W3, Djose.W3, 70f, 1f), new(Area.Tidus, new(430, 660), 56f, 1f) });
        };
        return tm.GetMethod("draw_hud", ANY)!.CreateDelegate<Action<ImDrawListPtr, Vector2>>(m);
    }

    static int Main(string[] args) {
        if (args.Length > 0) dir = args[0];
        HWND hwnd; fixed (char* c = "STATIC", t = "early test")
            hwnd = CreateWindowExW(0, c, t, 0, 0, 0, W0, H0, HWND.NULL, HMENU.NULL, HINSTANCE.NULL, null);
        DXGI_SWAP_CHAIN_DESC sd = default;
        sd.BufferDesc.Width = W0; sd.BufferDesc.Height = H0; sd.BufferDesc.Format = DXGI_FORMAT.DXGI_FORMAT_R8G8B8A8_UNORM;
        sd.SampleDesc.Count = 1; sd.BufferUsage = 0x20; sd.BufferCount = 1; sd.OutputWindow = hwnd; sd.Windowed = 1;
        IDXGISwapChain* s; ID3D11Device* d; ID3D11DeviceContext* x;
        int hr = DirectX.D3D11CreateDeviceAndSwapChain(null, D3D_DRIVER_TYPE.D3D_DRIVER_TYPE_HARDWARE, HMODULE.NULL, 0, null, 0, 7, &sd, &s, &d, null, &x);
        if (hr < 0) { Console.WriteLine($"no device {hr:X}"); return 2; }
        sc = s; dev = d; ctx = x;

        fh = ImGui.CreateContext(); ImGui.SetCurrentContext(fh); var fio = ImGui.GetIO(); fio.IniFilename = null; ImGuiImplD3D11.SetCurrentContext(fh);
        ImGuiImplD3D11.Init(new ID3D11DevicePtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11Device*)d),
                            new ID3D11DeviceContextPtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11DeviceContext*)x));

        void** slot = *(void***)sc + 8; uint old; VirtualProtect(slot, 4, 4, &old);
        real = (delegate* unmanaged[Stdcall]<IDXGISwapChain*, uint, uint, int>)*slot;
        delegate* unmanaged[Stdcall]<IDXGISwapChain*, uint, uint, int> pp = &patched_present; *slot = pp;
        var hud = sample_hud();
        EarlyDraw.Attach(sc, dev, ctx, hud, Console.WriteLine);

        if (EarlyDraw.Shown) { errors++; Console.WriteLine("shown before anything was drawn"); }
        void present() {
            ID3D11Resource* back; sc->GetBuffer(0, __uuidof<ID3D11Texture2D>(), (void**)&back);
            ID3D11RenderTargetView* rtv; dev->CreateRenderTargetView(back, null, &rtv); back->Release();
            float* col = stackalloc float[] { 0.2f, 0.45f, 0.3f, 1f };
            ctx->OMSetRenderTargets(1, &rtv, null); ctx->ClearRenderTargetView(rtv, col);
            sc->Present(0, 0);
            ctx->OMSetRenderTargets(0, null, null); rtv->Release();
        }
        int drawn = 0;
        for (frame = 0; frame < 40; frame++) {
            if (frame == 8) scene2!();
            if (frame == 15) {
                ctx->OMSetRenderTargets(0, null, null);
                int r = sc->ResizeBuffers(1, 1280, 720, DXGI_FORMAT.DXGI_FORMAT_UNKNOWN, 0); Console.WriteLine($"resize {r:X}"); if (r < 0) errors++;
            }
            present();
            if (EarlyDraw.TakeDrawn()) drawn++;
        }
        keep_last = true; check_widgets(present); keep_last = false; check_layout(hud);
        present();
        if (!EarlyDraw.Shown) { errors++; Console.WriteLine("not shown after drawing"); }
        System.Threading.Thread.Sleep(1200);
        if (EarlyDraw.Shown) { errors++; Console.WriteLine("still shown a second after the drawing stopped"); }
        Console.WriteLine($"early title drawn on {drawn} of 40 frames, {errors} errors");
        return errors == 0 && drawn == 40 ? 0 : 1;
    }
}
