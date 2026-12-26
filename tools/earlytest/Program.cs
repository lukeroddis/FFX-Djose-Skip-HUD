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
            if (frame is 5 or 25) save(Path.Combine(dir, $"obs_{frame}.bmp"));
            if (ImGui.GetCurrentContext() != fh) { errors++; Console.WriteLine("context not restored"); }
            ID3D11RenderTargetView* bound; ctx->OMGetRenderTargets(1, &bound, null);
            if (bound == null) { errors++; Console.WriteLine("render target not restored"); } else bound->Release();
            ImGuiImplD3D11.NewFrame();
            var io = ImGui.GetIO(); io.DisplaySize = new(W0, H0); io.DeltaTime = 0.016f;
            ImGui.NewFrame();
            ImGui.GetForegroundDrawList().AddRectFilled(new(20, 300), new(300, 400), 0xFF0000FF);
            ImGui.GetForegroundDrawList().AddText(new(30, 340), 0xFFFFFFFF, "old overlay (Fahrenheit)");
            ImGui.Render(); ImGuiImplD3D11.RenderDrawData(ImGui.GetDrawData());
            if (frame is 5 or 25) save(Path.Combine(dir, $"screen_{frame}.bmp"));
        } catch (Exception e) { errors++; Console.WriteLine(e); }
        return real(s, a, b);
    }

    static void save(string path) {
        ID3D11Texture2D* back, copy; sc->GetBuffer(0, __uuidof<ID3D11Texture2D>(), (void**)&back);
        D3D11_TEXTURE2D_DESC d; back->GetDesc(&d);
        d.Usage = D3D11_USAGE.D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = 0x20000; d.MiscFlags = 0;
        dev->CreateTexture2D(&d, null, &copy); ctx->CopyResource((ID3D11Resource*)copy, (ID3D11Resource*)back);
        D3D11_MAPPED_SUBRESOURCE m; ctx->Map((ID3D11Resource*)copy, 0, D3D11_MAP.D3D11_MAP_READ, 0, &m);
        int w = (int)d.Width, h = (int)d.Height;
        using var f = new BinaryWriter(File.Create(path));
        f.Write((ushort)0x4D42); f.Write(54 + w * h * 4); f.Write(0); f.Write(54); f.Write(40); f.Write(w); f.Write(-h);
        f.Write((ushort)1); f.Write((ushort)32); f.Write(0); f.Write(w * h * 4); f.Write(0); f.Write(0); f.Write(0); f.Write(0);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            byte* p = (byte*)m.pData + y * m.RowPitch + x * 4; f.Write(p[2]); f.Write(p[1]); f.Write(p[0]); f.Write((byte)255); }
        ctx->Unmap((ID3D11Resource*)copy, 0); copy->Release(); back->Release();
    }

    const int W0 = 1920, H0 = 1080;
    const BindingFlags ANY = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    /// <summary>The module's real draw_hud, on a made-up moment of an attempt.  Road markers are off: they read the game's memory.</summary>
    static Action<ImDrawListPtr, Vector2> sample_hud() {
        Type tm = typeof(DjoseHudModule);
        object m = RuntimeHelpers.GetUninitializedObject(tm), st = RuntimeHelpers.GetUninitializedObject(typeof(DjoseHudSettings));
        foreach (FieldInfo f in typeof(DjoseHudSettings).GetFields(ANY))
            f.SetValue(st, f.FieldType == typeof(FhSettingToggle) ? new FhSettingToggle(f.Name, f.Name != "show_ground")
                : new FhSettingNumber(f.Name, f.Name == "log_lines" ? 6 : f.Name == "log_width" ? 30 : 18, min: 1, max: 100, step: 1, integers_only: true));
        void Set(string n, object? v) => (tm.GetField(n, ANY) ?? throw new MissingFieldException(n)).SetValue(m, v);
        Set("_settings", st); Set("_lock", new System.Threading.Lock()); Set("_on_map", true); Set("_attempt", 7); Set("_frame", 5210u);
        Set("_kinds", new[] { 5, 3, 3, 2, 1, 1, 0 });
        Set("_bars", new BarsState(5000, 5200, 26, 26, 136, 188, 0, "X-1", "SUCCESS", true, false, false));
        Set("_log", new List<(long f, string t, EvKind k)> { (5000, "Talk on X-1: 44\u00b0 left, 7.0 u away, 1-line text, Talk 26", EvKind.Talk),
            (5052, "Trigger: Talk 26, Run 26, a deliberately long line to see the wrapping at work", EvKind.Trigger), (5188, "Hold 136: right  (Spin 7, Stay 0)", EvKind.Good) });
        Set("_turbo_stats", new TurboStats(74.35, 21.6, 0.9, [(26, 5), (27, 32), (28, 4)], [(39, 11), (40, 26), (41, 1)], [40, 33, 6]));
        Type ts = tm.GetNestedType("Snap", ANY)!, tc = tm.GetNestedType("Closeup", ANY)!;
        var snaps = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(ts))!;
        for (int i = 0; i < 40; i++) snaps.Add(Activator.CreateInstance(ts, new Vector2(-90 + i, 20 + 2 * i), new Vector2(-96.6f, -32.1f), 1.2f,
            (Vector2?)new Vector2(-80 + i, 60 + 2 * i), (Vector2?)new Vector2(-70 + i, 90 + 2 * i), (Vector2?)new Vector2(-60, 30)));
        Set("_snaps", snaps);
        Array cl = Array.CreateInstance(tc, 1);
        cl.SetValue(Activator.CreateInstance(tc, new Vector2(-80, 0), 90f, "at the Crusader", 1f), 0);
        Set("_closeups", cl);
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

        fh = ImGui.CreateContext(); ImGui.SetCurrentContext(fh); ImGuiImplD3D11.SetCurrentContext(fh);
        ImGuiImplD3D11.Init(new ID3D11DevicePtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11Device*)d),
                            new ID3D11DeviceContextPtr((Hexa.NET.ImGui.Backends.D3D11.ID3D11DeviceContext*)x));

        void** slot = *(void***)sc + 8; uint old; VirtualProtect(slot, 4, 4, &old);
        real = (delegate* unmanaged[Stdcall]<IDXGISwapChain*, uint, uint, int>)*slot;
        delegate* unmanaged[Stdcall]<IDXGISwapChain*, uint, uint, int> pp = &patched_present; *slot = pp;
        EarlyDraw.Attach(sc, dev, ctx, sample_hud(), Console.WriteLine);

        if (EarlyDraw.Shown) { errors++; Console.WriteLine("shown before anything was drawn"); }
        int drawn = 0;
        for (frame = 0; frame < 40; frame++) {
            if (frame == 15) {
                ctx->OMSetRenderTargets(0, null, null);
                int r = sc->ResizeBuffers(1, 1280, 720, DXGI_FORMAT.DXGI_FORMAT_UNKNOWN, 0); Console.WriteLine($"resize {r:X}"); if (r < 0) errors++;
            }
            ID3D11Resource* back; sc->GetBuffer(0, __uuidof<ID3D11Texture2D>(), (void**)&back);
            ID3D11RenderTargetView* rtv; dev->CreateRenderTargetView(back, null, &rtv); back->Release();
            float* col = stackalloc float[] { 0.2f, 0.45f, 0.3f, 1f };
            ctx->OMSetRenderTargets(1, &rtv, null); ctx->ClearRenderTargetView(rtv, col);
            sc->Present(0, 0);
            ctx->OMSetRenderTargets(0, null, null); rtv->Release();
            if (EarlyDraw.TakeDrawn()) drawn++;
        }
        if (!EarlyDraw.Shown) { errors++; Console.WriteLine("not shown after drawing"); }
        System.Threading.Thread.Sleep(1200);
        if (EarlyDraw.Shown) { errors++; Console.WriteLine("still shown a second after the drawing stopped"); }
        Console.WriteLine($"early title drawn on {drawn} of 40 frames, {errors} errors");
        return errors == 0 && drawn == 40 ? 0 : 1;
    }
}
