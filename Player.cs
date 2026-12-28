using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

// "Island": a dark pill that springs open on hover, tinted by the cover art
class Player : Window
{
    readonly Track track = new();
    readonly Canvas stage = new();
    readonly Border pill, halo, art, play, prev, next, close, sound, rail, fill;
    readonly TextBlock title, artist;
    readonly Ellipse hole = new() { Width = 9, Height = 9, Fill = Brushes.Black, IsHitTestVisible = false };
    readonly Rectangle[] bars = new Rectangle[5];
    readonly RotateTransform spin = new();
    readonly TranslateTransform drop = new();
    readonly LinearGradientBrush vivid = new(Colors.Violet, Colors.HotPink, 0);
    readonly Skin skin = new();
    double phase;
    BitmapSource shown;
    DateTime lastPlay = DateTime.MinValue, lastHover, noteUntil, intro = DateTime.Now.AddSeconds(8);
    TimeSpan frame;
    double open, speed, vis, level, angle, time, vol, volGoal;
    bool busy, want = true;
    string note = "";
    Config cfg = Config.Load();
    Settings settings;
    bool editing, iconPlaying = true;
    readonly SolidColorBrush[] inks = { new(), new(), new(), new(), new() };
    readonly Color[] shades = new Color[4];
    Color[] from = Palette.Mono(), to = Palette.Mono();
    double mix = 0;
    bool dirty = true;
    string shownTitle;
    readonly Border gear;
    bool drawing, morphing, sample;
    bool? startupSet;
    string voiceSet;
    double heardPeak;
    public Config Current => cfg;
    readonly Border chip;
    readonly TextBlock chipName;
    readonly Popup popup;
    readonly StackPanel rows = new();
    readonly Border glowSmall, glowBig;
    readonly RectangleGeometry clip = new(new Rect(0, 0, 290, 58), 29, 29);
    readonly RadialGradientBrush aura = new(new GradientStopCollection { new(Colors.Transparent, 0), new(Colors.Transparent, .65), new(Colors.Transparent, 1) });
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromMilliseconds(500) };
    readonly Stopwatch clock = Stopwatch.StartNew();

    static void Log(Exception ex)
    {
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Voice.Data, "error.txt"), ex.ToString()); }
        catch { }
    }

    [STAThread]
    static void Main()
    {
        using var one = new Mutex(true, "MiniPlayerSingle", out bool first);
        // just updated: wait for the old copy to close
        if (!first && Environment.CommandLine.Contains("--updated"))
            try { first = one.WaitOne(20000); } catch (AbandonedMutexException) { first = true; }
        if (!first) { try { EventWaitHandle.OpenExisting("MiniPlayerShowSettings").Set(); } catch { } return; }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Log(e.Exception); MessageBox.Show(e.Exception.Message, "MiniPlayer"); e.Handled = true; };
        try { var p = new Player(); app.Run(); }
        catch (Exception ex) { Log(ex); MessageBox.Show(ex.Message, "MiniPlayer"); }
    }

    // solid vector icons on a 24x24 grid
    const string PlayShape = "M7,4 L20,12 L7,20 Z", PauseShape = "M6,4 H9 V20 H6 Z M15,4 H18 V20 H15 Z",
        NextShape = "M4,5 L14,12 L4,19 Z M17,5 H19 V19 H17 Z", PrevShape = "M20,5 L10,12 L20,19 Z M5,5 H7 V19 H5 Z",
        SoundShape = "M3,9 H7 L13,4 V20 L7,15 H3 Z M17,8 C21,9 21,15 17,16 Z", CloseShape = "M6,6 L18,18 M18,6 L6,18",
        NoteShape = "M9,5 L19,3 V17 A3,3 0 1 1 17,14 V7 L11,8 V19 A3,3 0 1 1 9,16 Z";

    static TextBlock Text(double size) => new() { FontSize = size, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis,
        FontFamily = new("Segoe UI Variable Display, Segoe UI"), IsHitTestVisible = false };

    static Border Icon(string shape, Action click = null, double size = 20)
    {
        var path = new Path { Data = Geometry.Parse(shape), Fill = Brushes.White, Stroke = Brushes.White, StrokeThickness = 2.5,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        var zoom = new ScaleTransform();
        var b = new Border { Padding = new(8), Background = Brushes.Transparent, Tag = path, RenderTransform = zoom, RenderTransformOrigin = new(.5, .5),
            Child = new Viewbox { Width = size, Height = size, Child = canvas } };
        void To(double v)
        {
            var a = new DoubleAnimation(v, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase() };
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty, a); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        if (click != null)
        {
            b.Cursor = Cursors.Hand;
            b.MouseEnter += (_, _) => To(1.2); b.MouseLeave += (_, _) => To(1);
            b.MouseLeftButtonUp += (_, _) => click();
        }
        return b;
    }

    T Add<T>(T e) where T : UIElement { stage.Children.Add(e); return e; }
    static void At(UIElement e, double x, double y) { Canvas.SetLeft(e, x); Canvas.SetTop(e, y); }

    Player()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        Topmost = true; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize;
        Width = 450; Height = 230; Left = (SystemParameters.PrimaryScreenWidth - Width) / 2; Top = 0;

        art = Add(new Border { RenderTransform = spin, RenderTransformOrigin = new(.5, .5) });
        RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.LowQuality);
        Add(hole);
        title = Add(Text(14)); title.FontWeight = FontWeights.SemiBold;
        artist = Add(Text(11.5)); artist.Opacity = .65;
        for (int i = 0; i < 5; i++) bars[i] = Add(new Rectangle { Width = 3.5, RadiusX = 1.75, RadiusY = 1.75, Fill = inks[i] });
        close = Add(Icon(CloseShape, Quit, 12));
        gear = Add(Icon("F0 M10,2 H14 L14.6,5 L16.5,6 L19.5,5 L21.5,8.5 L19,10.5 V13.5 L21.5,15.5 L19.5,19 L16.5,18 L14.6,19 L14,22 H10 L9.4,19 L7.5,18 L4.5,19 L2.5,15.5 L5,13.5 V10.5 L2.5,8.5 L4.5,5 L7.5,6 L9.4,5 Z M12,9 A3,3 0 1 0 12.01,9 Z", () => OpenSettings(), 14));
        prev = Add(Icon(PrevShape, () => track.Do("prev")));
        play = Add(Icon(PauseShape, () => track.Do("toggle"), 24));
        next = Add(Icon(NextShape, () => track.Do("next")));
        sound = Add(Icon(SoundShape, null, 16));

        // app switcher: a small chip aligned with the title, level with the gear and close buttons
        var soft = new SolidColorBrush(Color.FromArgb(32, 255, 255, 255));
        var lit = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        chipName = Text(10.5); chipName.FontWeight = FontWeights.SemiBold; chipName.MaxWidth = 130;
        var line2 = new StackPanel { Orientation = Orientation.Horizontal };
        line2.Children.Add(chipName);
        line2.Children.Add(new Path { Data = Geometry.Parse("M0,0 L3.5,3.5 L7,0"), Stroke = Brushes.White, StrokeThickness = 1.5,
            Margin = new(6, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        chip = Add(new Border { Height = 22, CornerRadius = new(11), Padding = new(10, 3, 9, 3), Background = soft, Cursor = Cursors.Hand, Child = line2 });
        chip.MouseEnter += (_, _) => chip.Background = lit;
        chip.MouseLeave += (_, _) => chip.Background = soft;
        chip.MouseLeftButtonUp += (_, _) => ShowSources();
        popup = new Popup { AllowsTransparency = true, StaysOpen = false, PlacementTarget = chip, Placement = PlacementMode.Bottom,
            VerticalOffset = 6, PopupAnimation = PopupAnimation.Fade,
            Child = new Border { MinWidth = 200, MaxWidth = 250, Padding = new(6), CornerRadius = new(14), Child = rows,
                Background = new SolidColorBrush(Color.FromArgb(246, 20, 18, 28)), BorderBrush = soft, BorderThickness = new(1) } };

        fill = new Border { Height = 8, CornerRadius = new(4), Background = vivid, HorizontalAlignment = HorizontalAlignment.Left };
        var line = new Grid();
        line.Children.Add(new Border { Height = 8, CornerRadius = new(4), Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)) });
        line.Children.Add(fill);
        rail = Add(new Border { Height = 22, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = line });
        void Set(MouseEventArgs e)
        {
            volGoal = Math.Clamp(e.GetPosition(rail).X / rail.Width, 0, 1);
            track.SetVolume((int)Math.Round(volGoal * 100));
        }
        rail.MouseLeftButtonDown += (_, e) => { rail.CaptureMouse(); Set(e); };
        rail.MouseMove += (_, e) => { if (rail.IsMouseCaptured) Set(e); };
        rail.MouseLeftButtonUp += (_, _) => rail.ReleaseMouseCapture();

        halo = new Border { Background = aura, IsHitTestVisible = false };
        // classic glow: blurred once, cached, then only stretched and faded, so opening stays smooth
        Border Host(double w, double h)
        {
            var light = new Border { Width = w, Height = h, CornerRadius = new(29), Background = vivid, Effect = new BlurEffect { Radius = 34 } };
            var host = new Border { Child = light, Padding = new(60), Background = Brushes.Transparent, IsHitTestVisible = false,
                CacheMode = new BitmapCache(.5), RenderTransform = new ScaleTransform { CenterX = w / 2 + 60, CenterY = 60 } };
            At(host, 225 - w / 2 - 60, -50);
            return host;
        }
        glowSmall = Host(290, 58); glowBig = Host(370, 164);
        var lights = new Canvas();
        lights.Children.Add(glowSmall); lights.Children.Add(glowBig); lights.Children.Add(halo);
        pill = new Border { Background = skin.Base, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 10, 0, 0) };
        stage.Clip = clip;
        var layers = new Grid();
        foreach (var layer in skin.Layers) layers.Children.Add(layer);
        layers.Children.Add(stage);
        pill.Child = layers;
        var root = new Grid { RenderTransform = drop, Opacity = 0 };
        root.Children.Add(lights); root.Children.Add(pill);
        Content = root;

        var menu = new ContextMenu();
        var set = new MenuItem { Header = "Settings" };
        set.Click += (_, _) => OpenSettings();
        var exit = new MenuItem { Header = "Exit" };
        exit.Click += (_, _) => Quit();
        menu.Items.Add(set); menu.Items.Add(exit);
        pill.ContextMenu = menu;

        pill.MouseEnter += (_, _) => Wake();
        pill.MouseLeave += (_, _) => Wake();
        pill.PreviewMouseLeftButtonDown += (_, e) => { if (!editing) return; e.Handled = true; DragMove(); settings?.Sync(); };
        pill.MouseWheel += (_, e) =>
        {
            if (!editing) return;
            Place(CenterX, Top, Math.Clamp(Zoom + (e.Delta > 0 ? .05 : -.05), .6, 1.8));
            settings?.Sync();
        };

        title.Text = "MiniPlayer";
        artist.Text = cfg.Lang == "fa" ? "یک آهنگ پخش کنید" : "Play something to start";
        Show();
        poll.Tick += (_, _) => Poll();
        poll.Start();

        // opening the exe a second time shows the settings
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "MiniPlayerShowSettings");
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => Dispatcher.BeginInvoke(() => OpenSettings()), null, -1, false);
        Apply();
        Updater.Start(() => !track.AnyPlaying && settings == null && !popup.IsOpen && !pill.IsMouseOver, () => cfg.Lang, Quit);
        if (!cfg.HelpSeen) Dispatcher.BeginInvoke(() => new Welcome(this, cfg).Show());
    }

    public double CenterX => Left + Width / 2;
    public double Zoom { get; private set; } = 1;
    public bool Editing { get => editing; set { editing = value; if (value) { want = true; Show(); } Wake(); } }

    public void Place() => Place(cfg.X ?? SystemParameters.PrimaryScreenWidth / 2, cfg.Y, cfg.Scale);
    public void Place(double x, double y, double zoom)
    {
        Zoom = zoom;
        ((Grid)Content).LayoutTransform = new ScaleTransform(zoom, zoom);
        Width = 450 * zoom; Height = 230 * zoom; Left = x - Width / 2; Top = y;
    }

    public void Use(Config next) { cfg = next; cfg.Save(); Apply(); }

    void Apply()
    {
        Place();
        title.FontFamily = artist.FontFamily = cfg.Lang == "fa" ? Config.Vazir : new FontFamily("Segoe UI Variable Display, Segoe UI");
        bool soft = cfg.GlowStyle == "soft";
        halo.Visibility = cfg.Glow && soft ? Visibility.Visible : Visibility.Collapsed;
        foreach (var g in new[] { glowSmall, glowBig })
        {
            g.Visibility = cfg.Glow && !soft ? Visibility.Visible : Visibility.Collapsed;
            ((BlurEffect)((Border)g.Child).Effect).Radius = Math.Min(55, 34 * cfg.Power);
        }
        dirty = true;
        if (!cfg.Animations) angle = 0;
        var c = cfg;
        // PowerShell and the speech engine are costly: run them only when their settings change
        if (startupSet != c.Startup) { startupSet = c.Startup; Task.Run(() => RegisterStartup(c.Startup)); }
        var voice = System.Text.Json.JsonSerializer.Serialize(new object[] { c.Listen, c.Enabled, c.Mode, c.KeyCode, c.KeyMods, c.WakeEn, c.WakeFa, c.En, c.Fa });
        bool changed = voice != voiceSet;
        voiceSet = voice;
        if (changed) Task.Run(() => Voice.Start(c, (cmd, n, heard) => Dispatcher.BeginInvoke(() =>
        {
            track.Do(cmd, n);
            lastPlay = DateTime.Now; note = cmd != "listen" ? (cfg.Lang == "fa" ? "شنیدم: " : "Heard: ") + heard
                : n == 1 ? (cfg.Lang == "fa" ? "گوش می‌دهم…" : "Listening…") : (cfg.Lang == "fa" ? "گوش دادن متوقف شد" : "Stopped listening"); noteUntil = DateTime.Now.AddSeconds(2);
            intro = DateTime.Now.AddSeconds(3); artist.Text = note; want = true;
            if (!IsVisible) Show();
            Wake();
        })));
        Wake();
    }

    async void ShowSources()
    {
        var sources = await track.Sources();
        rows.Children.Clear();
        void Row(string id, string name, string song, bool playing)
        {
            var words = new StackPanel();
            var head = Text(12); head.Text = name; head.FontWeight = FontWeights.SemiBold;
            var sub = Text(10.5); sub.Text = song; sub.Opacity = .6;
            words.Children.Add(head); words.Children.Add(sub);
            var dock = new DockPanel();
            var dot = new Ellipse { Width = 6, Height = 6, Margin = new(10, 0, 0, 0), Fill = vivid, Visibility = playing ? Visibility.Visible : Visibility.Hidden };
            DockPanel.SetDock(dot, Dock.Right);
            dock.Children.Add(dot); dock.Children.Add(words);
            var rest = new SolidColorBrush(Color.FromArgb((byte)(track.Pinned == id ? 34 : 0), 255, 255, 255));
            var row = new Border { CornerRadius = new(9), Padding = new(10, 6, 10, 7), Background = rest, Cursor = Cursors.Hand, Child = dock };
            row.MouseEnter += (_, _) => row.Background = new SolidColorBrush(Color.FromArgb(52, 255, 255, 255));
            row.MouseLeave += (_, _) => row.Background = rest;
            row.MouseLeftButtonUp += async (_, _) => { popup.IsOpen = false; await track.Switch(id); Poll(); };
            rows.Children.Add(row);
        }
        bool fa = cfg.Lang == "fa";
        Row(null, fa ? "خودکار" : "Automatic", fa ? "برنامه‌ای که در حال پخش است" : "Follow whatever is playing", false);
        foreach (var s in sources) Row(s.Id, Track.Friendly(s.Id), s.Song, s.Playing);
        ((Border)popup.Child).LayoutTransform = new ScaleTransform(Zoom, Zoom);
        popup.IsOpen = true;
    }

    void OpenSettings()
    {
        if (settings != null) { settings.Activate(); return; }
        settings = new Settings(this, cfg);
        settings.Closed += (_, _) => settings = null;
        settings.Show();
    }

    async void Quit()
    {
        Voice.Stop();
        await track.Reset();
        Application.Current.Shutdown();
    }

    // draw in step with the screen while something moves, and not at all otherwise
    void Wake() { if (IsVisible && !drawing) { drawing = true; CompositionTarget.Rendering += Animate; } }
    void Sleep() { drawing = false; CompositionTarget.Rendering -= Animate; }

    async void Poll()
    {
        if (busy || morphing) return; // no system calls while the box is opening
        if (!cfg.Enabled && !editing) { want = false; Wake(); return; }
        busy = true;
        try
        {
            await track.Refresh();
            if (track.Playing) lastPlay = DateTime.Now;
            bool active = track.Playing || (track.Paused && (track.AnyPlaying || pill.IsMouseOver || (DateTime.Now - lastPlay).TotalSeconds < 10));
            want = active || editing || DateTime.Now < intro;
            if (!active) return;
            title.Text = track.Title;
            chipName.Text = Track.Friendly(track.Source);
            artist.Text = DateTime.Now < noteUntil ? note : track.Artist;
            if (iconPlaying != track.Playing)
                ((Path)play.Tag).Data = Geometry.Parse((iconPlaying = track.Playing) ? PauseShape : PlayShape);
            if (!rail.IsMouseCaptured && track.Volume >= 0) volGoal = track.Volume / 100.0;
            if (track.Art != shown || track.Title != shownTitle)
            {
                shown = track.Art;
                shownTitle = track.Title;
                from = (Color[])shades.Clone();
                to = shown != null ? Palette.FromCover(shown) : Palette.Mono();
                mix = 0;
            }
            if (!IsVisible) Show();
        }
        catch (Exception ex) { Log(ex); if (DateTime.Now < intro) artist.Text = ex.Message; }
        finally { busy = false; poll.Interval = TimeSpan.FromMilliseconds(want ? 500 : 1200); Wake(); }
    }

    static double Mix(double a, double b, double t) => a + (b - a) * t;

    // one loop drives every movement, once per screen frame
    void Animate(object sender, EventArgs args)
    {
        var now = clock.Elapsed;
        double dt = Math.Min(.05, (now - frame).TotalSeconds);
        if (dt < .0095) return;
        frame = now; time += dt;
        double Ease(double rate) => 1 - Math.Exp(-dt * rate);

        // slide in and out
        vis += ((want ? 1 : 0) - vis) * Ease(9);
        ((Grid)Content).Opacity = vis; drop.Y = (vis - 1) * 45;
        if (!want && vis < .01) { morphing = false; Sleep(); Hide(); return; }

        // spring open while hovered
        if (pill.IsMouseOver || rail.IsMouseCaptured || popup.IsOpen) lastHover = DateTime.Now;
        double goal = !editing && (DateTime.Now - lastHover).TotalSeconds < .35 ? 1 : 0;
        speed += (goal - open) * 260 * dt;
        speed *= Math.Exp(-26 * dt);
        open += speed * dt;
        double o = open, k = Math.Clamp(o, 0, 1), late = Math.Clamp((o - .4) / .6, 0, 1);

        double w = Mix(290, 370, o), h = Mix(58, 164, o);
        pill.Width = w; pill.Height = h;
        morphing = Math.Abs(goal - open) > .01 || Math.Abs(speed) > .05;
        pill.CornerRadius = halo.CornerRadius = new(Mix(29, 32, k));
        clip.Rect = new Rect(0, 0, w, h);

        double size = Mix(42, 64, o), x = Mix(8, 18, o), y = Mix(8, 18, o);
        art.Width = art.Height = size; art.CornerRadius = new(Mix(size / 2, 16, k));
        At(art, x, y);
        if (shown == null) art.Background = vivid;
        else if ((art.Background as ImageBrush)?.ImageSource != shown) art.Background = new ImageBrush(shown) { Stretch = Stretch.UniformToFill };
        // spins like a record when small, settles upright when open
        if (track.Playing && cfg.Animations) angle = (angle + dt * 36) % 360;
        spin.Angle = (angle > 180 ? angle - 360 : angle) * (1 - k);
        hole.Opacity = 1 - k; At(hole, x + size / 2 - 4.5, y + size / 2 - 4.5);

        double tx = Mix(60, 96, o), ty = Mix(10, 38, o);
        title.Width = artist.Width = goal > 0 ? 258 : 174; // fixed, so text is not re-laid every frame
        At(title, tx, ty); At(artist, tx, ty + 20);

        double peak = 0;
        // read the sound level every second frame; the smoothing below hides it
        if ((sample = !sample) && (cfg.Glow || cfg.Animations)) try { heardPeak = track.Peak; } catch { }
        if (cfg.Glow || cfg.Animations) peak = heardPeak;
        level += (peak - level) * Ease(peak > level ? 14 : 4);
        for (int i = 0; i < 5; i++)
        {
            double tall = 4 + (cfg.Animations ? level : 0) * 24 * (.65 + .35 * Math.Sin(time * (5 + i * 1.3) + i * 2));
            bars[i].Height = tall; bars[i].Opacity = 1 - k;
            At(bars[i], w - 48 + i * 6, 29 - tall / 2);
        }

        close.Opacity = gear.Opacity = k; At(close, w - 38, 8); At(gear, w - 68, 7);
        At(prev, w / 2 - 74, Mix(70, 90, o)); At(play, w / 2 - 20, Mix(68, 88, o)); At(next, w / 2 + 38, Mix(70, 90, o));
        At(sound, 14, 124); At(rail, 52, 129);
        rail.Width = 294;
        vol += (volGoal - vol) * Ease(16);
        fill.Width = rail.Width * vol;
        foreach (var e in new[] { prev, play, next, sound, rail }) { e.Opacity = late; e.IsHitTestVisible = late > .5; }
        close.IsHitTestVisible = gear.IsHitTestVisible = k > .5;
        At(chip, Mix(60, 96, o), 11); chip.Opacity = late; chip.IsHitTestVisible = late > .5;

        // colours glide from the last song's palette to the new one
        bool gliding = mix < 1;
        if (gliding || dirty)
        {
            dirty = false;
            mix = Math.Min(1, mix + dt * 1.5);
            for (int i = 0; i < 4; i++) shades[i] = Palette.Blend(from[i], to[i], mix);
            vivid.GradientStops[0].Color = shades[0];
            vivid.GradientStops[1].Color = shades[1];
            // each bar gets its own step along the palette, so they never look one colour
            for (int i = 0; i < 5; i++)
                inks[i].Color = i < 3 ? Palette.Blend(shades[0], shades[1], i / 2.0) : Palette.Blend(shades[1], shades[2], (i - 2) / 2.0);
            var c = shades[0];
            skin.Paint(c, shades[1], shades[2], cfg.Flow ? cfg.FlowStyle : null);
            aura.GradientStops[0].Color = aura.GradientStops[1].Color = Color.FromArgb(170, c.R, c.G, c.B);
            aura.GradientStops[2].Color = Color.FromArgb(0, c.R, c.G, c.B);
        }
        double beat = Math.Min(1, level * cfg.Sensitivity);
        if (cfg.Flow) skin.Move(cfg.FlowStyle, phase += dt * (.6 + beat * 1.6), pill.CornerRadius);
        if (cfg.Glow && cfg.GlowStyle == "soft")
        {
            halo.Width = w + 60 * cfg.Power; halo.Height = h + 28 * cfg.Power;
            At(halo, 225 - halo.Width / 2, 10 - 10 * cfg.Power);
            halo.Opacity = Math.Min(1, (.35 + beat * .65) * cfg.Brightness);
        }
        else if (cfg.Glow)
        {
            double shine = Math.Min(1, (.18 + beat * .55) * cfg.Brightness);
            void Fit(Border g, double bw, double bh, double alpha)
            {
                var scale = (ScaleTransform)g.RenderTransform;
                scale.ScaleX = w / bw; scale.ScaleY = h / bh; g.Opacity = alpha;
            }
            Fit(glowSmall, 290, 58, shine * (1 - k));
            Fit(glowBig, 370, 164, shine * k);
        }

        // redraw only while something is really moving
        bool moving = Math.Abs(goal - open) > .002 || Math.Abs(speed) > .02 || Math.Abs((want ? 1 : 0) - vis) > .01 || mix < 1 || Math.Abs(volGoal - vol) > .003;
        bool alive = (track.Playing && (cfg.Animations || cfg.Glow || cfg.Flow)) || level > .01 || (DateTime.Now - lastHover).TotalSeconds < .5;
        if (!moving && !alive) Sleep();
    }

    internal static Color Hsv(double h)
    {
        h = (h + 360) % 360;
        byte F(int n) { double k = (n + h / 60) % 6; return (byte)(255 * (1 - .72 * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }
        return Color.FromRgb(F(5), F(3), F(1));
    }

    static void RegisterStartup(bool on)
    {
        // run from anywhere: the exe installs itself where only admins can change it
        var home = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MiniPlayer", "MiniPlayer.exe");
        try
        {
            if (!string.Equals(Environment.ProcessPath, home, StringComparison.OrdinalIgnoreCase))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(home));
                System.IO.File.Copy(Environment.ProcessPath, home, true);
            }
        }
        catch (Exception ex) { Log(ex); return; }
        if (!on) { PowerShell("Unregister-ScheduledTask -TaskName MiniPlayer -Confirm:$false"); return; }
        var exe = home.Replace("'", "''");
        PowerShell("$u=[Security.Principal.WindowsIdentity]::GetCurrent().Name;" +
            "Register-ScheduledTask -TaskName MiniPlayer -Force " +
            "-Trigger (New-ScheduledTaskTrigger -AtLogOn -User $u) " +
            $"-Action (New-ScheduledTaskAction -Execute '{exe}') " +
            "-Principal (New-ScheduledTaskPrincipal -UserId $u -RunLevel Highest -LogonType Interactive) " +
            "-Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit 0)");
    }

    static void PowerShell(string script)
    {
        var i = new ProcessStartInfo("powershell.exe") { CreateNoWindow = true, UseShellExecute = false };
        i.ArgumentList.Add("-NoProfile"); i.ArgumentList.Add("-Command"); i.ArgumentList.Add(script);
        using var p = Process.Start(i);
        p.WaitForExit();
    }
}
