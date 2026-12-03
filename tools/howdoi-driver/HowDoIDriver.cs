// INTERNAL TEST TOOL - NOT PART OF THE SAMPLES.
// ThinkGeo uses this file for regression testing the HowDoI gallery. It is not compiled
// into the gallery and you do not need it to use the samples. See tools/howdoi-driver/README.md.
//
// tools/howdoi-driver/ios/build.sh copies it into HowDoISample for one build and deletes
// it afterwards. It only runs when the app is launched with HOWDOI_DRIVER=1.
// Commands are lines in <AppData>/Library/zz_cmd.txt (rewritten by the host script for
// each step); results go to the console and Library/zz_log.txt.
#if IOS
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Foundation;
using ThinkGeo.UI.Maui;
using UIKit;

namespace HowDoISample;

static class HowDoIDriver
{
    static string _lib = "";
    static readonly List<WeakReference<UIView>> _glViews = new();
    static int _lastSeq = -1;

    [ModuleInitializer]
    internal static void Start()
    {
        if (Environment.GetEnvironmentVariable("HOWDOI_DRIVER") != "1") return;
        _lib = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library");
        AppDomain.CurrentDomain.FirstChanceException += (_, e) =>
        {
            var x = e.Exception;
            if (x is ObjectDisposedException or InvalidOperationException)
                Log($"FIRSTCHANCE {x.GetType().Name}: {x.Message.Split('\n')[0]} @ {x.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}");
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log($"UNHANDLED {e.ExceptionObject}");
        // With its stack: it was thrown and caught by the task, so the trace is complete.
        TaskScheduler.UnobservedTaskException += (_, e) => Log($"UNOBSERVED {e.Exception.InnerException}");
        _ = Task.Run(Loop);
    }

    static void Log(string s)
    {
        var line = $"[ZZ] {DateTime.Now:HH:mm:ss.f} {s}";
        Console.WriteLine(line);
        try { lock (_glViews) File.AppendAllText(Path.Combine(_lib, "zz_log.txt"), line + "\n"); } catch { }
    }

    static async Task Loop()
    {
        await Task.Delay(4000);
        Log("driver up");
        var cmdFile = Path.Combine(_lib, "zz_cmd.txt");
        while (true)
        {
            await Task.Delay(500);
            string[] lines;
            try { if (!File.Exists(cmdFile)) continue; lines = File.ReadAllLines(cmdFile); } catch { continue; }
            if (lines.Length == 0 || !int.TryParse(lines[0], out var seq) || seq == _lastSeq) continue;
            _lastSeq = seq;
            foreach (var cmd in lines.Skip(1).Where(l => l.Trim().Length > 0))
            {
                Log($"> {cmd}");
                try { await Run(cmd.Trim()); }
                catch (Exception x) { Log($"CMD FAILED {x.GetType().Name}: {x.Message}"); }
            }
            Log($"done {seq}");
        }
    }

    static Task<T> Main<T>(Func<Task<T>> f) => MainThread.InvokeOnMainThreadAsync(f);
    static Task Main(Func<Task> f) => MainThread.InvokeOnMainThreadAsync(f);

    static NavigationPage Nav => (NavigationPage)Application.Current!.Windows[0].Page!;
    static MapView? CurrentMap() => Nav.CurrentPage.GetVisualTreeDescendants().OfType<MapView>().FirstOrDefault();

    static async Task Run(string cmd)
    {
        var parts = cmd.Split(' ', 2);
        var arg = parts.Length > 1 ? parts[1] : "";
        switch (parts[0])
        {
            case "wait":
                await Task.Delay(TimeSpan.FromSeconds(double.Parse(arg)));
                break;
            case "open":
                await Main(async () =>
                {
                    var entry = SampleCatalog.All.First(e => string.Equals(e.Title, arg, StringComparison.OrdinalIgnoreCase));
                    await Nav.PushAsync(entry.CreateTitledPage());
                });
                break;
            case "back":
                await Main(async () => { await Nav.PopAsync(); });
                break;
            case "cover":
                await Main(async () => { await Nav.PushAsync(new ContentPage { Title = "cover", Content = new Label { Text = "covered", FontSize = 40, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center } }); });
                break;
            case "choose":
                await Main(() =>
                {
                    var strip = Nav.CurrentPage.GetVisualTreeDescendants().First(d => d.GetType().Name == "ChoiceStrip");
                    strip.GetType().GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(strip, new object[] { int.Parse(arg) });
                    return Task.CompletedTask;
                });
                break;
            case "tilt":
                await Main(async () => { var m = CurrentMap()!; m.TiltAngle = double.Parse(arg); await m.RefreshAsync(); });
                break;
            case "pan":
                await Main(async () => { var m = CurrentMap()!; await m.ZoomOutAsync(); });
                break;
            case "unsetbasemap":
                // Takes the basemap off without disposing it, as an app that replaces its
                // basemap may: the work it started (tiles landing) must not crash the app.
                await Main(() => { CurrentMap()!.Basemap = null; return Task.CompletedTask; });
                break;
            case "zoomin":
                await Main(async () => { var m = CurrentMap()!; await m.ZoomInAsync(); });
                break;
            case "rotate":
                await Main(() =>
                {
                    var mask = arg switch
                    {
                        "left" => UIInterfaceOrientationMask.LandscapeLeft,
                        "right" => UIInterfaceOrientationMask.LandscapeRight,
                        _ => UIInterfaceOrientationMask.Portrait,
                    };
                    var scene = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().First();
                    scene.RequestGeometryUpdate(new UIWindowSceneGeometryPreferencesIOS(mask), e => Log($"ROTATE ERROR {e.LocalizedDescription}"));
                    return Task.CompletedTask;
                });
                break;
            case "layout":
                await Main(() =>
                {
                    var m = CurrentMap()!;
                    var w = UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(s => s.Windows).First();
                    var ins = w.SafeAreaInsets;
                    var adorn = m.AdornmentOverlay.Layers.Select(l => { var t = l.GetType(); float X(string n) => (float)(t.GetProperty(n)?.GetValue(l) ?? -1f); return $"{t.Name}(x={X("XOffsetInPixel")},y={X("YOffsetInPixel")})"; });
                    var chip = Nav.CurrentPage.GetVisualTreeDescendants().OfType<Border>().Select(b => b.Frame).FirstOrDefault(f => f.Y < 200 && f.X < 200);
                    Log($"LAYOUT window={w.Bounds.Width}x{w.Bounds.Height} safe=(L{ins.Left},T{ins.Top},R{ins.Right},B{ins.Bottom}) map.Margin=({m.Margin.Left},{m.Margin.Top},{m.Margin.Right},{m.Margin.Bottom}) map={m.Width}x{m.Height} chip={chip} {string.Join(" ", adorn)}");
                    return Task.CompletedTask;
                });
                break;
            case "toggle":
                await Main(() =>
                {
                    var sw = Nav.CurrentPage.GetVisualTreeDescendants().OfType<Microsoft.Maui.Controls.Switch>().First();
                    sw.IsToggled = !sw.IsToggled;
                    return Task.CompletedTask;
                });
                break;
            case "tap":
                await Main(() =>
                {
                    var xy = arg.Split(' ').Select(double.Parse).ToArray();
                    var m = CurrentMap()!;
                    var e = new SingleTapMapViewEventArgs { X = xy[0], Y = xy[1] };
                    var ok = m.TryToWorldCoordinate(xy[0], xy[1], 0, out var w);
                    Log($"TAP at {xy[0]},{xy[1]} tilt={m.TiltAngle:F0} world={(ok ? $"{w.X:F0},{w.Y:F0}" : "none")} markers={m.GetVisualTreeDescendants().OfType<Marker>().Count()}");
                    typeof(MapView).GetMethod("OnSingleTap", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(m, new object[] { e });
                    return Task.CompletedTask;
                });
                break;
            case "markers":
                await Main(() =>
                {
                    var m = CurrentMap()!;
                    foreach (var mk in m.GetVisualTreeDescendants().OfType<Marker>()) Log($"MARKER {mk.Position.X:F0},{mk.Position.Y:F0} frame={mk.Frame}");
                    return Task.CompletedTask;
                });
                break;
            case "anim":
                // anim <seconds> <rotationDelta> <tiltTo>: eases the camera over the time given,
                // turning by rotationDelta degrees and leaning to tiltTo, for screen recordings.
                {
                    var v = arg.Split(' ').Select(double.Parse).ToArray();
                    var (r0, t0) = await Main(() => { var m = CurrentMap()!; return Task.FromResult((m.MapRotation, m.TiltAngle)); });
                    var clock = Stopwatch.StartNew();
                    for (var t = 0d; t < 1d; )
                    {
                        t = Math.Min(1d, clock.Elapsed.TotalSeconds / v[0]);
                        var e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                        await Main(() => { var m = CurrentMap()!; m.MapRotation = r0 + v[1] * e; m.TiltAngle = t0 + (v[2] - t0) * e; return Task.CompletedTask; });
                        await Task.Delay(16);
                    }
                    await Main(async () => await CurrentMap()!.RefreshAsync());
                }
                break;
            case "editdrag":
                // editdrag <feature> <vertex|-1> <dx> <dy> <seconds>: moves one vertex of a shape in the
                // edit overlay (or, with -1, the whole shape) over time, as a finger dragging a handle would,
                // and shows the measurement the sample shows while a vertex moves.
                {
                    var v = arg.Split(' ').Select(double.Parse).ToArray();
                    var (fi, vi, dx, dy, secs) = ((int)v[0], (int)v[1], v[2], v[3], v[4]);
                    var (m, feature, wkt) = await Main(() =>
                    {
                        var mm = CurrentMap()!;
                        var f = mm.EditOverlay.EditShapesLayer.InternalFeatures[fi];
                        return Task.FromResult((mm, f, f.GetWellKnownText()));
                    });
                    var page = await Main(() => Task.FromResult((object)Nav.CurrentPage));
                    var showMeasure = page.GetType().GetMethod("ShowMeasure", BindingFlags.NonPublic | BindingFlags.Instance);
                    var clock = Stopwatch.StartNew();
                    for (var t = 0d; t < 1d; )
                    {
                        t = Math.Min(1d, clock.Elapsed.TotalSeconds / secs);
                        var e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                        await Main(async () =>
                        {
                            var shape = ThinkGeo.Core.BaseShape.CreateShapeFromWellKnownData(wkt);
                            if (vi < 0)
                            {
                                shape = ThinkGeo.Core.BaseShape.TranslateByOffset(shape, dx * e, dy * e, ThinkGeo.Core.GeographyUnit.Meter, ThinkGeo.Core.DistanceUnit.Meter);
                            }
                            else if (shape is ThinkGeo.Core.PolygonShape poly)
                            {
                                var ring = poly.OuterRing.Vertices;
                                ring[vi] = new ThinkGeo.Core.Vertex(ring[vi].X + dx * e, ring[vi].Y + dy * e);
                                if (vi == 0) ring[ring.Count - 1] = ring[0];
                            }
                            else if (shape is ThinkGeo.Core.LineShape line)
                            {
                                line.Vertices[vi] = new ThinkGeo.Core.Vertex(line.Vertices[vi].X + dx * e, line.Vertices[vi].Y + dy * e);
                            }
                            var eo = m.EditOverlay;
                            var shapes = eo.EditShapesLayer.InternalFeatures.ToList();
                            shapes[fi] = new ThinkGeo.Core.Feature(shape.GetWellKnownText(), feature.Id);
                            eo.EditShapesLayer.InternalFeatures.Clear();
                            foreach (var f in shapes) eo.EditShapesLayer.InternalFeatures.Add(f.Id, f);
                            eo.DragControlPointsLayer.InternalFeatures.Clear();
                            eo.RotateControlPointsLayer.InternalFeatures.Clear();
                            eo.ResizeControlPointsLayer.InternalFeatures.Clear();
                            eo.ExistingControlPointsLayer.InternalFeatures.Clear();
                            eo.CalculateAllControlPoints();
                            showMeasure?.Invoke(page, new object[] { shape });
                            await m.RefreshAsync(new ThinkGeo.UI.Maui.Overlay[] { m.EditOverlay });
                        });
                        await Task.Delay(16);
                    }
                }
                break;
            case "slider":
                // slider <value>: sets the page's first slider, as a finger would
                await Main(() => { var sl = Nav.CurrentPage.GetVisualTreeDescendants().OfType<Microsoft.Maui.Controls.Slider>().First(); sl.Value = double.Parse(arg); return Task.CompletedTask; });
                break;
            case "choose2":
                // choose2 <n>: the page's second choice strip
                await Main(() =>
                {
                    var strip = Nav.CurrentPage.GetVisualTreeDescendants().Where(d => d.GetType().Name == "ChoiceStrip").ElementAt(1);
                    strip.GetType().GetMethod("Choose", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(strip, new object[] { int.Parse(arg) });
                    return Task.CompletedTask;
                });
                break;
            case "panto":
                // panto <x> <y> <seconds>: eases the camera centre to a map point
                {
                    var v = arg.Split(' ').Select(double.Parse).ToArray();
                    var (x0, y0) = await Main(() => { var m = CurrentMap()!; return Task.FromResult((m.CenterPoint.X, m.CenterPoint.Y)); });
                    var clock = Stopwatch.StartNew();
                    for (var t = 0d; t < 1d; )
                    {
                        t = Math.Min(1d, clock.Elapsed.TotalSeconds / v[2]);
                        var e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                        await Main(() => { var m = CurrentMap()!; m.CenterPoint = new ThinkGeo.Core.PointShape(x0 + (v[0] - x0) * e, y0 + (v[1] - y0) * e); _ = m.RefreshAsync(); return Task.CompletedTask; });
                        await Task.Delay(16);
                    }
                    await Main(async () => await CurrentMap()!.RefreshAsync());
                }
                break;
            case "zoomanim":
                // zoomanim <factor> <seconds>: eases MapScale to factor times its value (0.5 = zoom in 2x)
                {
                    var v = arg.Split(' ').Select(double.Parse).ToArray();
                    var s0 = await Main(() => Task.FromResult(CurrentMap()!.MapScale));
                    var clock = Stopwatch.StartNew();
                    for (var t = 0d; t < 1d; )
                    {
                        t = Math.Min(1d, clock.Elapsed.TotalSeconds / v[1]);
                        var e = t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
                        await Main(() => { var m = CurrentMap()!; m.MapScale = s0 * Math.Pow(v[0], e); _ = m.RefreshAsync(); return Task.CompletedTask; });
                        await Task.Delay(16);
                    }
                }
                break;
            case "scalemul":
                await Main(async () => { var m = CurrentMap()!; m.MaxScale = double.MaxValue; m.MapScale *= double.Parse(arg); await m.RefreshAsync(); });
                break;
            case "scale":
                await Main(async () => { var m = CurrentMap()!; m.MapScale = double.Parse(arg); await m.RefreshAsync(); });
                break;
            case "center":
                // center <x> <y>: puts the camera's centre on a map point (map units)
                {
                    var v = arg.Split(' ').Select(double.Parse).ToArray();
                    await Main(async () => { var m = CurrentMap()!; m.CenterPoint = new ThinkGeo.Core.PointShape(v[0], v[1]); await m.RefreshAsync(); });
                }
                break;
            case "rotate2":
                await Main(async () => { var m = CurrentMap()!; m.MapRotation = double.Parse(arg); await m.RefreshAsync(); });
                break;
            case "memwarn":
                // What Simulate Memory Warning does: UIKit's private trigger, so the app
                // receives a real didReceiveMemoryWarning.
                await Main(() =>
                {
                    var mv = CurrentMap();
                    if (mv != null) mv.MemoryPressure += (_, _) => Log("MEMORYPRESSURE raised");
                    UIApplication.SharedApplication.PerformSelector(new ObjCRuntime.Selector("_performMemoryWarning"));
                    return Task.CompletedTask;
                });
                break;
            case "labels":
                await Main(() =>
                {
                    foreach (var l in Nav.CurrentPage.GetVisualTreeDescendants().OfType<Microsoft.Maui.Controls.Label>())
                        if (!string.IsNullOrWhiteSpace(l.Text)) Log($"LABEL {l.Text}");
                    var m = CurrentMap();
                    if (m != null) Log($"TILTENABLED {m.IsTiltEnabled} tilt={m.TiltAngle:F0}");
                    return Task.CompletedTask;
                });
                break;
            case "state":
                await Main(() => { State(); return Task.CompletedTask; });
                break;
            case "mem":
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                Log($"MEM footprint={Footprint() / 1048576.0:F1}MB managed={GC.GetTotalMemory(false) / 1048576.0:F1}MB");
                break;
            case "cpu":
                {
                    var t0 = CpuMs(); var w = Stopwatch.StartNew();
                    var fires0 = await Main(() => Task.FromResult(LinkTimestamps()));
                    await Task.Delay(TimeSpan.FromSeconds(double.Parse(arg)));
                    var fires1 = await Main(() => Task.FromResult(LinkTimestamps()));
                    var cpu = (CpuMs() - t0) / w.Elapsed.TotalMilliseconds * 100;
                    var moving = fires0.Zip(fires1, (a, b) => a.ts != b.ts ? $"{a.name}:FIRING" : $"{a.name}:still").ToList();
                    Log($"CPU {cpu:F1}% of one core over {w.Elapsed.TotalSeconds:F0}s; links: {string.Join(", ", moving)}");
                }
                break;
            default:
                Log($"unknown command {cmd}");
                break;
        }
    }

    /// Walks the window for GL views and remembers them, so a view that leaves the
    /// window can still be inspected.
    static void Collect()
    {
        foreach (var w in UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().SelectMany(s => s.Windows))
            Walk(w);
        void Walk(UIView v)
        {
            if (IsGl(v) && !_glViews.Any(r => r.TryGetTarget(out var t) && t == v))
                _glViews.Add(new WeakReference<UIView>(v));
            foreach (var c in v.Subviews) Walk(c);
        }
    }

    static bool IsGl(UIView v)
    {
        for (var t = v.GetType(); t != null; t = t.BaseType)
            if (t.Name == "GpuGlLayerView") return true;
        return false;
    }

    static CoreAnimation.CADisplayLink? Link(UIView v)
    {
        for (var t = v.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField("_displayLink", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f != null) return f.GetValue(v) as CoreAnimation.CADisplayLink;
        }
        return null;
    }

    static List<(string name, double ts)> LinkTimestamps()
    {
        Collect();
        var list = new List<(string, double)>();
        var i = 0;
        foreach (var r in _glViews)
        {
            i++;
            if (!r.TryGetTarget(out var v)) continue;
            if (v.Handle == ObjCRuntime.NativeHandle.Zero) { list.Add(($"gl{i}(disposed)", -3)); continue; }
            double ts;
            try { ts = Link(v)?.Timestamp ?? -1; } catch { ts = -2; }
            list.Add(($"gl{i}({(v.Window != null ? "in" : "out")})", ts));
        }
        return list;
    }

    static void State()
    {
        Collect();
        var m = CurrentMap();
        Log($"STATE page={Nav.CurrentPage.GetType().Name} stack={Nav.Navigation.NavigationStack.Count} tilt={m?.TiltAngle} basemap={m?.Basemap?.GetHashCode()} scale={m?.MapScale:F0}");
        var i = 0;
        foreach (var r in _glViews)
        {
            i++;
            if (!r.TryGetTarget(out var v)) { Log($"  gl{i} collected"); continue; }
            if (v.Handle == ObjCRuntime.NativeHandle.Zero) { Log($"  gl{i} disposed (not yet collected)"); continue; }
            bool? paused = null; try { paused = Link(v)?.Paused; } catch { }
            Log($"  gl{i} {v.GetType().Name} window={(v.Window != null)} paused={paused?.ToString() ?? "no link"} frame={v.Frame.Width:F0}x{v.Frame.Height:F0}");
        }
    }

    [DllImport("/usr/lib/libSystem.dylib")] static extern IntPtr mach_task_self();
    [DllImport("/usr/lib/libSystem.dylib")] static extern int getrusage(int who, IntPtr usage);
    static double CpuMs()
    {
        var buf = Marshal.AllocHGlobal(256);
        try
        {
            getrusage(0, buf);
            long us = Marshal.ReadInt64(buf, 0) * 1000000 + Marshal.ReadInt32(buf, 8)
                    + Marshal.ReadInt64(buf, 16) * 1000000 + Marshal.ReadInt32(buf, 24);
            return us / 1000.0;
        }
        finally { Marshal.FreeHGlobal(buf); }
    }
    [DllImport("/usr/lib/libSystem.dylib")] static extern int task_info(IntPtr task, int flavor, IntPtr info, ref int count);

    /// phys_footprint from TASK_VM_INFO - the number Xcode's memory gauge shows.
    static long Footprint()
    {
        const int TASK_VM_INFO = 22;
        var count = 128; var buf = Marshal.AllocHGlobal(count * 4);
        try
        {
            if (task_info(mach_task_self(), TASK_VM_INFO, buf, ref count) != 0) return -1;
            return Marshal.ReadInt64(buf, 144);
        }
        finally { Marshal.FreeHGlobal(buf); }
    }
}
#endif
